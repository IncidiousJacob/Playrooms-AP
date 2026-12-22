using System.Collections.Generic;
using HarmonyLib;
using TwoPixels.Ball;
using TwoPixels.Interactables;
using TwoPixels.Room;
using UnityEngine;

namespace PlayroomsAP;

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
                var all = ApClient.Session.Items.AllItemsReceived;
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
