using System.Collections.Generic;
using HarmonyLib;
using TwoPixels.Ball;
using TwoPixels.Hotel;
using TwoPixels.Interactables;
using TwoPixels.Room;
using UnityEngine;

namespace PlayroomsAP;

public static class HotelLocks
{
    public static bool Enabled;

    static readonly HashSet<string> _keys = new();
    static float _nextKeys, _nextScan, _nextToast;
    static int _keyCount = -1;
    static string _layout = "";
    static readonly Dictionary<System.IntPtr, HotelRoomSlot> _doors = new();
    static readonly List<Room> _rooms = new();
    static readonly HashSet<System.IntPtr> _lockedSpots = new();
    static int _lockedFor = -2;

    sealed class Room
    {
        public HotelRoomInterior Interior;
        public string Key;
        public int Number;
        public readonly List<BallSpot> Spots = new();
        public bool Visited;
    }

    public static bool Active => Enabled && ApClient.Connected && HotelRooms.Active != null;

    public static bool HotelUnknown => Enabled && ApClient.Connected && (HotelRooms.Active == null || _rooms.Count == 0);

    public static void Reset()
    {
        _keys.Clear();
        _keyCount = -1;
        _layout = "";
        _doors.Clear();
        _rooms.Clear();
        _lockedSpots.Clear();
        _lockedFor = -2;
        _marked.Clear();
    }

    public static bool HasKey(string roomKey)
    {
        RefreshKeys();
        return _keys.Contains(roomKey);
    }

    public static int KeysHeld()
    {
        RefreshKeys();
        return _keys.Count;
    }

    static void RefreshKeys()
    {
        if (Time.unscaledTime < _nextKeys && _keyCount >= 0) return;
        _nextKeys = Time.unscaledTime + 0.5f;
        try
        {
            var all = ApClient.ReceivedItems;
            if (all.Count == _keyCount) return;
            _keyCount = all.Count;
            _keys.Clear();
            foreach (var it in all)
                if (ApClient.Items.TryGetValue(it.ItemId, out var r) && r.StartsWith("hotelkey:")) _keys.Add(r.Substring(9));
        }
        catch { }
    }

    static int Number(HotelRoomInterior it)
    {
        try { return HotelRooms.Active.GetNumber(it); } catch { return -1; }
    }

    public static HashSet<System.IntPtr> LockedSpotsFor(string roomId)
    {
        if (!Active || roomId != "Room_Hotel") return null;
        Rebuild();
        RefreshLocked();
        return _lockedSpots;
    }

    static void RefreshLocked()
    {
        int held = KeysHeld() * 100003 + _rooms.Count;
        if (held == _lockedFor) return;
        _lockedFor = held;
        _lockedSpots.Clear();
        foreach (var r in _rooms)
            if (!HasKey(r.Key))
                foreach (var s in r.Spots) _lockedSpots.Add(s.Pointer);
    }

    public static bool IsLockedSpot(RoomObject room, BallSpot spot)
    {
        if (!Active || room == null || spot == null || room.RoomId != "Room_Hotel") return false;
        RefreshLocked();
        return _lockedSpots.Contains(spot.Pointer);
    }

    static readonly HashSet<string> _marked = new();

    static void MarkClean(Room r)
    {
        if (!_marked.Add(r.Key)) return;
        var hotel = HotelRooms.Active;
        if (hotel.IsDone(r.Interior)) return;
        hotel.SetDone(r.Interior, true);
        Plugin.Logger.LogInfo($"Hotel: room {r.Number} is clean, its number is crossed out");
    }

    static void BallsAreBack(Room r)
    {
        if (!_marked.Remove(r.Key)) return;
        var hotel = HotelRooms.Active;
        if (hotel.IsDone(r.Interior)) hotel.SetDone(r.Interior, false);
    }

    static bool PlayerInHotel()
    {
        var room = GameBridge.Rooms?.PlayerRoom;
        return room != null && room.RoomId == "Room_Hotel";
    }

    public static void Tick()
    {
        if (Christmas.On || !ApClient.Connected || !ApSaves.OnMatchingSave || HotelRooms.Active == null) return;
        float now = Time.unscaledTime;
        if (now < _nextScan) return;
        _nextScan = now + 2f;
        if (!Enabled && !PlayerInHotel()) return;
        try
        {
            Rebuild();
            var player = PlayerPos();
            foreach (var r in _rooms)
            {
                bool inside = player.HasValue && Inside(r.Interior, player.Value);
                if (inside) r.Visited = true;
                bool unlocked = !Enabled || HasKey(r.Key);
                if (!unlocked)
                {
                    var door = SlotOf(r.Interior)?.Door;
                    if (door != null && door.IsOpen && !inside)
                    {
                        door.SnapShut();
                        Plugin.Logger.LogInfo($"Hotel locks: closed the door of locked room {r.Number}");
                    }
                    continue;
                }
                bool clean = r.Spots.Count > 0 ? r.Spots.TrueForAll(s => s == null || s.IsCollected) : r.Visited;
                if (!clean) { BallsAreBack(r); continue; }
                MarkClean(r);
                var re = "hotelroom:" + r.Key;
                if (!Enabled || ApClient.IsChecked(re)) continue;
                ApClient.Check(re);
                GameBridge.Notify($"Cleaned Hotel room {r.Number}!");
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("Hotel locks: " + e.Message); }
    }

    static HotelRoomSlot SlotOf(HotelRoomInterior it)
    {
        foreach (var s in _doors.Values)
            if (s != null && s.Interior != null && s.Interior.Pointer == it.Pointer) return s;
        return null;
    }

    static float _nextLayoutCheck;

    static void Rebuild()
    {
        if (_rooms.Count > 0 && Time.unscaledTime < _nextLayoutCheck) return;
        _nextLayoutCheck = Time.unscaledTime + 5f;
        var hr = HotelRooms.Active;
        string layout;
        try { layout = hr.AppliedDay.ToString(); } catch { layout = "?"; }
        var interiors = GameBridge.FindAll<HotelRoomInterior>();
        layout += "/" + interiors.Count;
        if (layout == _layout && _rooms.Count > 0) return;

        RoomObject hotel = null;
        var all = GameBridge.Rooms?.Rooms;
        if (all == null) return;
        foreach (var r in all)
            if (r != null && r.RoomId == "Room_Hotel") { hotel = r; break; }
        var spots = hotel?._ballSpots;
        if (spots == null || spots.Length == 0 || interiors.Count == 0) return;

        _layout = layout;
        _lockedFor = -2;
        var visited = new HashSet<string>();
        foreach (var r in _rooms) if (r.Visited) visited.Add(r.Key);
        _rooms.Clear();
        _doors.Clear();
        foreach (var s in GameBridge.FindAll<HotelRoomSlot>())
            if (s.Door != null) _doors[s.Door.Pointer] = s;
        var boxes = new List<Box>();
        foreach (var it in interiors)
        {
            _rooms.Add(new Room { Interior = it, Key = it.RoomKey, Number = Number(it), Visited = visited.Contains(it.RoomKey) });
            boxes.Add(new Box(it));
        }
        foreach (var s in spots)
        {
            if (s == null) continue;
            var w = s.Position;
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i].Contains(w.x, w.y, w.z)) { _rooms[i].Spots.Add(s); break; }
        }
        int inRooms = 0;
        foreach (var r in _rooms) inRooms += r.Spots.Count;
        Plugin.Logger.LogInfo($"Hotel locks: layout {layout}, {_rooms.Count} rooms, {_doors.Count} doors, {inRooms} of {spots.Length} balls in rooms, {KeysHeld()} keys");
    }

    public static int RoomAt(Vector3 p)
    {
        Rebuild();
        foreach (var r in _rooms) if (r.Interior != null && new Box(r.Interior).Contains(p.x, p.y, p.z)) return r.Number;
        return -1;
    }

    static Vector3? PlayerPos()
    {
        var cam = Camera.main;
        return cam != null ? cam.transform.position : null;
    }

    static bool Inside(HotelRoomInterior it, Vector3 p) => new Box(it).Contains(p.x, p.y - 1f, p.z);

    readonly struct Box
    {
        readonly float a00, a01, a02, a03, a10, a11, a12, a13, a20, a21, a22, a23, hw, hd, ceil, cx, cy, cz;
        public Box(HotelRoomInterior it)
        {
            var t = it.transform;
            var m = t.worldToLocalMatrix;
            a00 = m.m00; a01 = m.m01; a02 = m.m02; a03 = m.m03;
            a10 = m.m10; a11 = m.m11; a12 = m.m12; a13 = m.m13;
            a20 = m.m20; a21 = m.m21; a22 = m.m22; a23 = m.m23;
            var fs = it.FloorSize;
            hw = fs.x / 2f; hd = fs.y / 2f;
            ceil = System.Math.Max(it.CeilingHeight, 1f) + 0.5f;
            var c = t.position;
            cx = c.x; cy = c.y; cz = c.z;
        }
        public bool Contains(float x, float y, float z)
        {
            float dx = x - cx, dz = z - cz, dy = y - cy;
            if (dx * dx + dz * dz > 100f || dy * dy > 64f) return false;
            float lx = a00 * x + a01 * y + a02 * z + a03;
            float ly = a10 * x + a11 * y + a12 * z + a13;
            float lz = a20 * x + a21 * y + a22 * z + a23;
            return System.Math.Abs(lx) <= hw && System.Math.Abs(lz) <= hd && System.Math.Abs(ly) <= ceil;
        }
    }

    [HarmonyPatch(typeof(DoorInteractable), nameof(DoorInteractable.Interact))]
    static class LockedDoor
    {
        static bool Prefix(DoorInteractable __instance, ref bool __result)
        {
            try
            {
                if (!Active || !_doors.TryGetValue(__instance.Pointer, out var slot) || slot == null) return true;
                if (__instance.IsOpen) return true;
                var it = slot.Interior;
                if (it == null || HasKey(it.RoomKey)) return true;
                var p = PlayerPos();
                if (p.HasValue && Inside(it, p.Value)) return true;
                int num = Number(it);
                try { __instance.PlayLockedRattle(); } catch { }
                if (Time.unscaledTime >= _nextToast)
                {
                    _nextToast = Time.unscaledTime + 2f;
                    GameBridge.Notify($"Room {num} is locked. It needs the Hotel Room {num} Key.");
                }
                __result = false;
                return false;
            }
            catch (System.Exception e)
            {
                Plugin.LogOnce("Hotel lock door: " + e.Message);
                return true;
            }
        }
    }
}

public static class SchoolLocks
{
    public static bool Enabled;

    static readonly (string obj, string name)[] Classrooms =
    {
        ("Classroom_1", "Classroom Near Entrance"),
        ("Classroom_3", "Classroom Near Ball Vent"),
        ("Classroom_2", "Projector Classroom"),
    };

    sealed class Room
    {
        public string Obj, Name;
        public DoorInteractable Door;
        public float x0, x1, y0, y1, z0, z1;
        public readonly List<BallSpot> Spots = new();
        public bool Inside(Vector3 p) => p.x >= x0 && p.x <= x1 && p.z >= z0 && p.z <= z1 && p.y >= y0 && p.y <= y1;
    }

    static readonly List<Room> _rooms = new();
    static readonly Dictionary<System.IntPtr, Room> _doors = new();
    static readonly HashSet<System.IntPtr> _lockedSpots = new();
    static readonly HashSet<string> _keys = new();
    static int _keyCount = -1, _lockedFor = -2;
    static float _nextKeys, _nextTry, _nextScan, _nextToast;

    public static bool Active => Enabled && ApClient.Connected && _rooms.Count > 0;

    public static void Reset()
    {
        _rooms.Clear();
        _doors.Clear();
        _lockedSpots.Clear();
        _keys.Clear();
        _keyCount = -1;
        _lockedFor = -2;
        _nextTry = 0;
    }

    public static bool HasKey(string obj)
    {
        if (Time.unscaledTime >= _nextKeys || _keyCount < 0)
        {
            _nextKeys = Time.unscaledTime + 0.5f;
            try
            {
                var all = ApClient.ReceivedItems;
                if (all.Count != _keyCount)
                {
                    _keyCount = all.Count;
                    _keys.Clear();
                    foreach (var it in all)
                        if (ApClient.Items.TryGetValue(it.ItemId, out var r) && r.StartsWith("schoolkey:")) _keys.Add(r.Substring(10));
                }
            }
            catch { }
        }
        return _keys.Contains(obj);
    }

    public static int KeysHeld()
    {
        HasKey("");
        return _keys.Count;
    }

    public static string ClassroomObjAt(Vector3 p)
    {
        foreach (var r in _rooms) if (r.Inside(p)) return r.Obj;
        return null;
    }

    public static bool Known => _rooms.Count > 0;

    public static bool SchoolUnknown => Enabled && ApClient.Connected && _rooms.Count == 0;

    public static HashSet<System.IntPtr> LockedSpotsFor(string roomId)
    {
        if (!Active || roomId != "Room_School") return null;
        int held = KeysHeld();
        if (held != _lockedFor)
        {
            _lockedFor = held;
            _lockedSpots.Clear();
            foreach (var r in _rooms)
                if (!HasKey(r.Obj))
                    foreach (var s in r.Spots) _lockedSpots.Add(s.Pointer);
        }
        return _lockedSpots;
    }

    public static void Tick()
    {
        if (!Enabled || !ApClient.Connected) return;
        float now = Time.unscaledTime;
        if (_rooms.Count == 0)
        {
            if (now < _nextTry) return;
            _nextTry = now + 5f;
            Build();
            return;
        }
        if (now < _nextScan) return;
        _nextScan = now + 2f;
        try
        {
            var cam = Camera.main;
            Vector3? player = cam != null ? cam.transform.position : null;
            foreach (var r in _rooms)
            {
                if (r.Door == null) { Reset(); return; }
                bool inside = player.HasValue && r.Inside(player.Value);
                if (!HasKey(r.Obj))
                {
                    if (r.Door.IsOpen && !inside)
                    {
                        r.Door.SnapShut();
                        Plugin.Logger.LogInfo($"School locks: closed the door of the {r.Name}");
                    }
                    continue;
                }
                var re = "schoolroom:" + r.Obj;
                if (ApClient.IsChecked(re)) continue;
                if (r.Spots.Count == 0 || !r.Spots.TrueForAll(s => s == null || s.IsCollected)) continue;
                ApClient.Check(re);
                GameBridge.Notify($"Cleaned the {r.Name}!");
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("School locks: " + e.Message); }
    }

    static void Build()
    {
        RoomObject school = null;
        var all = GameBridge.Rooms?.Rooms;
        if (all == null) return;
        foreach (var r in all)
            if (r != null && r.RoomId == "Room_School") { school = r; break; }
        var spots = school?._ballSpots;
        if (spots == null || spots.Length == 0) return;

        var found = new List<Room>();
        foreach (var d in GameBridge.FindAll<DoorInteractable>())
        {
            var holder = d.transform.parent;
            if (holder == null) continue;
            foreach (var (obj, name) in Classrooms)
            {
                if (holder.name != obj + "_Door") continue;
                var schoolRoot = holder.parent?.parent;
                var floor = schoolRoot?.Find("Building/Hull/" + obj + "_Floor");
                var ceiling = schoolRoot?.Find("Building/Hull/" + obj + "_Ceiling");
                var fr = floor?.GetComponentInChildren<Renderer>(true);
                if (fr == null) continue;
                var b = fr.bounds;
                float top = b.max.y + 4f;
                var cr = ceiling?.GetComponentInChildren<Renderer>(true);
                if (cr != null) top = cr.bounds.max.y + 0.2f;
                found.Add(new Room
                {
                    Obj = obj, Name = name, Door = d,
                    x0 = b.min.x, x1 = b.max.x, z0 = b.min.z, z1 = b.max.z, y0 = b.min.y - 0.3f, y1 = top,
                });
            }
        }
        if (found.Count != Classrooms.Length)
        {
            Plugin.LogOnce($"School locks: found {found.Count} of {Classrooms.Length} classrooms, retrying");
            return;
        }
        foreach (var s in spots)
        {
            if (s == null) continue;
            var p = s.Position;
            foreach (var r in found)
                if (r.Inside(p)) { r.Spots.Add(s); break; }
        }
        _rooms.Clear();
        _rooms.AddRange(found);
        _doors.Clear();
        foreach (var r in _rooms) _doors[r.Door.Pointer] = r;
        _lockedFor = -2;
        Plugin.Logger.LogInfo("School locks: " + string.Join(", ", _rooms.ConvertAll(r => $"{r.Name} {r.Spots.Count} balls")) + $" (of {spots.Length}), {KeysHeld()} keys");
    }

    [HarmonyPatch(typeof(DoorInteractable), nameof(DoorInteractable.Interact))]
    static class LockedClassroomDoor
    {
        static bool Prefix(DoorInteractable __instance, ref bool __result)
        {
            try
            {
                if (!Active || !_doors.TryGetValue(__instance.Pointer, out var r)) return true;
                if (__instance.IsOpen || HasKey(r.Obj)) return true;
                var cam = Camera.main;
                if (cam != null && r.Inside(cam.transform.position)) return true;
                try { __instance.PlayLockedRattle(); } catch { }
                if (Time.unscaledTime >= _nextToast)
                {
                    _nextToast = Time.unscaledTime + 2f;
                    GameBridge.Notify($"The {r.Name} is locked. It needs the {r.Name} Key.");
                }
                __result = false;
                return false;
            }
            catch (System.Exception e)
            {
                Plugin.LogOnce("School lock door: " + e.Message);
                return true;
            }
        }
    }
}

public static class AreaLocks
{
    public static bool Enabled => _enabled.Count > 0;
    static readonly HashSet<string> _enabled = new();

    public static void Configure(IEnumerable<string> refs)
    {
        _enabled.Clear();
        if (refs != null) foreach (var r in refs) _enabled.Add(r);
    }

    static bool On(Area a) => _enabled.Contains(a.Ref);
    const float LowerFloor = -2.5f, UpperFloor = 1.5f, UpperLevel = 0f, Thickness = 0.4f, EndPad = 0.5f;

    sealed class Area
    {
        public string Ref, Name, Toast, RoomId = "Poolroom", Parent;
        public float Floor = LowerFloor;
        public (Vector2 a, Vector2 b)[] Walls = System.Array.Empty<(Vector2, Vector2)>();

        public string DoorPath;

        public bool Tall;
        public DoorInteractable Door;

        public Vector2? SafeSpot;
        public System.Func<Vector3, bool> Inside;
        public readonly List<GameObject> Built = new();
        public readonly HashSet<System.IntPtr> Spots = new();
        public bool Unlocked, Announced;
    }

    static readonly Area[] Areas =
    {
        new Area
        {
            Ref = "poollock:left", Name = "Left Pool", Toast = "The left pool is open!",
            Walls = new[]
            {
                (new Vector2(-40.03f, 9.87f), new Vector2(-45.94f, 9.89f)),
                (new Vector2(-60.32f, 9.87f), new Vector2(-66.84f, 9.87f)),
            },
            Inside = p => p.z < 9.88f && p.y < UpperLevel,
        },
        new Area
        {
            Ref = "poollock:centre", Name = "Centre Pool", Toast = "The centre pool is open!",
            Tall = true,
            Walls = new[]
            {
                (new Vector2(-71.85f, 19.16f), new Vector2(-39.07f, 19.16f)),
                (new Vector2(-39.07f, 19.16f), new Vector2(-39.07f, 30.08f)),
                (new Vector2(-39.07f, 30.08f), new Vector2(-71.85f, 30.08f)),
                (new Vector2(-71.85f, 30.08f), new Vector2(-71.85f, 19.16f)),
            },
            Inside = p => p.x > -71.85f && p.x < -39.07f && p.z > 19.16f && p.z < 30.08f && p.y < UpperLevel,
        },
        new Area
        {
            Ref = "poollock:upper", Name = "Upper Hallway", Toast = "The Poolroom's upper hallway is open!", Floor = UpperFloor,
            Walls = new[] { (new Vector2(-80.03f, 22.34f), new Vector2(-79.85f, 26.97f)) },
            Inside = p => p.x < -80f && p.y >= UpperLevel,
        },
        new Area
        {
            Ref = "arealock:office_back", Name = "Back Cubicles", Toast = "The Office's back cubicles are open!",
            RoomId = "Room_Office", Floor = 0.5f,
            Walls = new[] { (new Vector2(55.79f, 99.44f), new Vector2(32.60f, 99.44f)) },
            Inside = p => p.z > 99.44f && p.x < 56.2f,
            Parent = "arealock:office_front",
        },
        new Area
        {
            Ref = "arealock:office_elevator", Name = "Elevator Hallway", Toast = "The Office's elevator hallway is open!",
            RoomId = "Room_Office", Floor = 0.5f,
            Walls = new[] { (new Vector2(56.2f, 98.89f), new Vector2(56.2f, 94.69f)) },
            Inside = p => p.x > 56.2f && p.z > 94.69f,
            Parent = "arealock:office_front",
        },
        new Area
        {
            Ref = "arealock:waiting_left", Name = "Left Hallway", Toast = "The Waiting Area's left hallway is open!",
            RoomId = "RoomWaitingArea", Floor = 0.5f,
            Walls = new[] { (new Vector2(31.53f, 46.15f), new Vector2(31.48f, 49.67f)) },
            Inside = p => p.x > 31.5f && p.z > 46.15f,
        },
        new Area
        {
            Ref = "arealock:waiting_centre", Name = "Centre Hallway", Toast = "The Waiting Area's centre hallway is open!",
            RoomId = "RoomWaitingArea", Floor = 0.5f,
            Walls = new[] { (new Vector2(32.21f, 41.67f), new Vector2(32.22f, 38.63f)) },
            Inside = p => p.x > 32.2f && p.z > 38.3f && p.z < 42.0f,
        },
        new Area
        {
            Ref = "arealock:waiting_right", Name = "Right Hallway", Toast = "The Waiting Area's right hallway is open!",
            RoomId = "RoomWaitingArea", Floor = 0.5f,
            Walls = new[] { (new Vector2(32.03f, 33.73f), new Vector2(31.81f, 30.80f)) },
            Inside = p => p.x > 31.9f && p.z > 30.5f && p.z < 34.0f,
        },
        new Area
        {
            Ref = "arealock:office_front", Name = "Front Cubicles", Toast = "The Office's front cubicles are open!",
            RoomId = "Room_Office", Floor = 0.5f,
            Walls = new[] { (new Vector2(41.92f, 60.45f), new Vector2(44.65f, 60.45f)) },
            Inside = p => p.z > 60.45f && !(p.z > 99.44f && p.x < 56.2f) && !(p.x > 56.2f && p.z > 94.69f),
        },
        new Area
        {
            Ref = "arealock:backroom_vent", Name = "Vent Area", Toast = "The Backroom's vent area is open!",
            RoomId = "Backroom", Floor = 0.5f,

            Walls = new[] { (new Vector2(66.7f, 22.1f), new Vector2(66.7f, 27.2f)), (new Vector2(67.2f, 21.75f), new Vector2(67.4f, 21.75f)) },
            Inside = p => p.x > 67.7f && p.z > 19f,
            SafeSpot = new Vector2(65.2f, 24.6f),
        },
        new Area
        {
            Ref = "arealock:backroom_door1", Name = "1st Door", Toast = "The Backroom's 1st door is unlocked!",
            RoomId = "Backroom", DoorPath = "Backroom_Room_Floor/Building/Door_2/Door_Playroom_2/Door",
            Inside = p => p.x > 43.12f && p.z < 17.5f,
        },
        new Area
        {
            Ref = "arealock:backroom_door2", Name = "2nd Door", Toast = "The Backroom's 2nd door is unlocked!",
            RoomId = "Backroom", DoorPath = "Backroom_Room_Side/Building/Door_3/Door_Playroom_2/Door",
            Inside = p => p.x < 43.12f && p.z < 9f,
            Parent = "arealock:backroom_door1",
        },
    };

    static int _itemCount = -1;
    static float _nextCheck, _nextBuild;

    public static void Reset()
    {
        foreach (var a in Areas)
        {
            foreach (var w in a.Built) if (w != null) Object.Destroy(w);
            a.Built.Clear();
            a.Spots.Clear();
            a.Unlocked = false;
            a.Door = null;
            a.Announced = false;
        }
        _built.Clear();
        _locked.Clear();
        _lockedFor.Clear();
        _itemCount = -1;
        _nextBuild = 0f;
    }

    public static bool IsLocked(string areaRef)
    {
        if (!Enabled || !ApClient.Connected) return false;
        RefreshItems();
        foreach (var a in Areas) if (a.Ref == areaRef) return On(a) && !a.Unlocked;
        return false;
    }

    public static bool InArea(string areaRef, Vector3 p)
    {
        foreach (var a in Areas) if (a.Ref == areaRef) return a.Inside(p);
        return false;
    }

    public static bool InAnyArea(string roomId, Vector3 p)
    {
        foreach (var a in Areas) if (On(a) && a.RoomId == roomId && a.Inside(p)) return true;
        return false;
    }

    static void RefreshItems()
    {
        if (Time.unscaledTime < _nextCheck && _itemCount >= 0) return;
        _nextCheck = Time.unscaledTime + 0.5f;
        try
        {
            var all = ApClient.ReceivedItems;
            if (all.Count == _itemCount) return;
            _itemCount = all.Count;
            foreach (var it in all)
                if (ApClient.Items.TryGetValue(it.ItemId, out var r))
                    foreach (var a in Areas) if (r == a.Ref) a.Unlocked = true;
        }
        catch { }
    }

    static readonly Dictionary<string, HashSet<System.IntPtr>> _locked = new();
    static readonly Dictionary<string, string> _lockedFor = new();

    public static HashSet<System.IntPtr> LockedSpotsFor(string roomId)
    {
        if (!Enabled || !ApClient.Connected) return null;
        bool any = false;
        foreach (var a in Areas) if (On(a) && a.RoomId == roomId) any = true;
        if (!any) return null;
        RefreshItems();
        if (!_built.Contains(roomId)) BuildSpots(roomId);
        if (!_built.Contains(roomId)) return null;
        string key = "";
        foreach (var a in Areas) if (On(a) && a.RoomId == roomId) key += a.Unlocked ? "1" : "0";
        if (!_locked.TryGetValue(roomId, out var set)) _locked[roomId] = set = new HashSet<System.IntPtr>();
        if (!_lockedFor.TryGetValue(roomId, out var was) || was != key)
        {
            _lockedFor[roomId] = key;
            set.Clear();
            foreach (var a in Areas)
                if (On(a) && a.RoomId == roomId && (!a.Unlocked || ParentLocked(a))) set.UnionWith(a.Spots);
        }
        return set.Count > 0 ? set : null;
    }

    static bool ParentLocked(Area a)
    {
        if (a.Parent == null) return false;
        foreach (var b in Areas) if (b.Ref == a.Parent) return On(b) && !b.Unlocked;
        return false;
    }

    static readonly HashSet<string> _built = new();

    static RoomObject Room(string roomId)
    {
        var all = GameBridge.Rooms?.Rooms;
        if (all == null) return null;
        foreach (var r in all) if (r != null && r.RoomId == roomId) return r;
        return null;
    }

    static void BuildSpots(string roomId)
    {
        var spots = Room(roomId)?._ballSpots;
        if (spots == null || spots.Length == 0) return;
        foreach (var a in Areas) if (a.RoomId == roomId) a.Spots.Clear();
        foreach (var s in spots)
        {
            if (s == null) continue;
            var p = s.Position;
            foreach (var a in Areas) if (On(a) && a.RoomId == roomId && a.Inside(p)) { a.Spots.Add(s.Pointer); break; }
        }
        _built.Add(roomId);
        _lockedFor.Remove(roomId);
        foreach (var a in Areas)
        {
            if (a.RoomId != roomId) continue;
            int n = 0;
            foreach (var s in spots) if (s != null && a.Inside(s.Position)) n++;
            Plugin.Logger.LogInfo($"Area locks: {a.Name} holds {n} of {spots.Length} {roomId} balls{(On(a) ? "" : " (not walled in this seed)")}");
        }
    }

    public static void Tick()
    {
        if (!Enabled || !ApClient.Connected || !GameBridge.InGame) return;
        RefreshItems();
        foreach (var a in Areas) if (!_built.Contains(a.RoomId)) BuildSpots(a.RoomId);
        bool rebuild = Time.unscaledTime >= _nextBuild;
        foreach (var a in Areas)
        {
            if (!On(a)) continue;
            if (a.DoorPath != null) { TickDoor(a); continue; }
            if (a.Unlocked)
            {
                if (a.Built.Count == 0) continue;
                foreach (var w in a.Built) if (w != null) Object.Destroy(w);
                a.Built.Clear();
                Plugin.Logger.LogInfo($"Area locks: {a.Name} Unlock received, walls removed");
                GameBridge.Notify(a.Toast);
                continue;
            }
            if (a.SafeSpot.HasValue) PutBack(a);
            bool missing = a.Built.Count == 0;
            foreach (var w in a.Built) if (w == null) missing = true;
            if (!missing || !rebuild) continue;
            foreach (var w in a.Built) if (w != null) Object.Destroy(w);
            a.Built.Clear();
            int i = 0;
            foreach (var (from, to) in a.Walls) a.Built.Add(MakeWall($"{a.Name} {++i}", from, to, a.Floor, a.Tall));
        }
        if (rebuild) _nextBuild = Time.unscaledTime + 5f;
    }

    static void PutBack(Area a)
    {
        if (Time.unscaledTime < _nextPutBack) return;
        try
        {
            if (GameBridge.Rooms?.PlayerRoom == null || GameBridge.Rooms.PlayerRoom.RoomId != a.RoomId) return;
            var body = Multiplayer.Body();
            if (body == null) return;
            var at = body.transform.position;
            if (!a.Inside(at) || at.y < a.Floor - 1f || at.y > a.Floor + 4f) return;
            _nextPutBack = Time.unscaledTime + 0.5f;
            var to = new Vector3(a.SafeSpot.Value.x, a.Floor + (at.y - a.Floor > 0.3f ? at.y - a.Floor : 0.05f), a.SafeSpot.Value.y);
            TwoPixels.Helper.PlayerTeleport.Warp(body, TwoPixels.Player.PersistentPlayer.Instance.CameraInteractTransform,
                Matrix4x4.TRS(to - at, Quaternion.identity, Vector3.one));
            Plugin.Logger.LogInfo($"Area locks: the player got into the locked {a.Name} at ({at.x:0.00}, {at.y:0.00}, {at.z:0.00}), put back; walls standing {a.Built.FindAll(w => w != null).Count} of {a.Walls.Length}");
            GameBridge.Notify($"This area is locked. It needs the {a.RoomId}: {a.Name} Unlock.");
        }
        catch (System.Exception e) { Plugin.LogOnce("Area locks, putting back: " + e.Message); }
    }

    static float _nextDoor, _nextToast, _nextPutBack;

    static void TickDoor(Area a)
    {
        if (a.Door == null)
        {
            if (Time.unscaledTime < _nextDoor) return;
            foreach (var d in GameBridge.FindAll<DoorInteractable>())
            {
                if (d == null || !d.gameObject.scene.IsValid()) continue;
                string path = d.name;
                var t = d.transform.parent;
                for (int i = 0; i < 4 && t != null; i++, t = t.parent) path = t.name + "/" + path;
                foreach (var b in Areas) if (b.DoorPath == path) b.Door = d;
            }
            _nextDoor = Time.unscaledTime + 5f;
            if (a.Door == null) return;
            Plugin.Logger.LogInfo($"Area locks: found the {a.RoomId}'s {a.Name}{(a.Unlocked ? " (unlocked)" : "")}");
            foreach (var b in Areas) if (b.Door != null && b.Unlocked) b.Announced = true;
        }
        if (a.Unlocked)
        {
            if (a.Announced) return;
            a.Announced = true;
            GameBridge.Notify(a.Toast);
            return;
        }
        if (!a.Door.IsOpen || PlayerIn(a)) return;
        a.Door.SnapShut();
        Plugin.Logger.LogInfo($"Area locks: shut the {a.RoomId}'s locked {a.Name}");
    }

    static bool PlayerIn(Area a)
    {
        var cam = Camera.main;
        if (cam == null || GameBridge.Rooms?.PlayerRoom == null || GameBridge.Rooms.PlayerRoom.RoomId != a.RoomId) return false;
        return a.Inside(cam.transform.position);
    }

    static bool Shut(DoorInteractable door, out Area area)
    {
        area = null;
        if (!Enabled || !ApClient.Connected || door == null) return false;
        foreach (var a in Areas) if (a.Door != null && a.Door.Pointer == door.Pointer) area = a;
        if (area == null || !On(area)) return false;
        RefreshItems();
        return !area.Unlocked && !PlayerIn(area);
    }

    [HarmonyPatch(typeof(DoorInteractable), nameof(DoorInteractable.Interact))]
    static class LockedAreaDoor
    {
        static bool Prefix(DoorInteractable __instance, ref bool __result)
        {
            try
            {
                if (!Shut(__instance, out var a) || __instance.IsOpen) return true;
                try { __instance.PlayLockedRattle(); } catch { }
                if (Time.unscaledTime >= _nextToast)
                {
                    _nextToast = Time.unscaledTime + 2f;
                    GameBridge.Notify($"This door is locked. It needs the {a.RoomId}: {a.Name} Unlock.");
                }
                __result = false;
                return false;
            }
            catch (System.Exception e) { Plugin.LogOnce("Area lock door: " + e.Message); return true; }
        }
    }

    [HarmonyPatch(typeof(DoorInteractable), nameof(DoorInteractable.OpenForNavigation))]
    static class LockedAreaDoorRobots
    {
        static bool Prefix(DoorInteractable __instance, ref bool __result)
        {
            try
            {
                if (!Shut(__instance, out _)) return true;
                __result = false;
                return false;
            }
            catch { return true; }
        }
    }

    static GameObject MakeWall(string n, Vector2 a, Vector2 b, float Floor, bool tall)
    {
        var mid = (a + b) / 2f;
        var dir = (b - a).normalized;
        float len = (b - a).magnitude + EndPad * 2f;
        float top = Floor + 15f;
        var from = new Vector3(mid.x, Floor + 1f, mid.y);
        if (!tall && Physics.Raycast(from, Vector3.up, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) top = hit.point.y;
        float height = top - Floor + 1.5f;
        var go = new GameObject("PlayroomsAP_Wall " + n);
        Object.DontDestroyOnLoad(go);
        go.layer = 0;
        go.transform.position = new Vector3(mid.x, Floor - 1.5f + height / 2f, mid.y);
        go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);
        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(Thickness, height, len);
        Plugin.Logger.LogInfo($"Area locks: wall {n} at ({mid.x:0.0}, {mid.y:0.0}) length {len:0.0} height {height:0.0}");
        return go;
    }
}
