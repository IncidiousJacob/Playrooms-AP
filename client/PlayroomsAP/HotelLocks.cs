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
            var all = ApClient.Session.Items.AllItemsReceived;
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

    public static void Tick()
    {
        if (!Active) return;
        float now = Time.unscaledTime;
        if (now < _nextScan) return;
        _nextScan = now + 2f;
        try
        {
            Rebuild();
            var player = PlayerPos();
            foreach (var r in _rooms)
            {
                bool inside = player.HasValue && Inside(r.Interior, player.Value);
                if (inside) r.Visited = true;
                bool unlocked = HasKey(r.Key);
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
                var re = "hotelroom:" + r.Key;
                if (ApClient.IsChecked(re)) continue;
                bool clean = r.Spots.Count > 0 ? r.Spots.TrueForAll(s => s == null || s.IsCollected) : r.Visited;
                if (!clean) continue;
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
