using System.Collections.Generic;
using TwoPixels.Ball;
using TwoPixels.Room;
using UnityEngine;

namespace PlayroomsAP;

public static class PoolLocks
{
    public static bool Enabled;
    const float LowerFloor = -2.5f, UpperFloor = 1.5f, UpperLevel = 0f, Thickness = 0.4f, EndPad = 0.5f;

    sealed class Area
    {
        public string Ref, Name, Toast;
        public float Floor = LowerFloor;
        public (Vector2 a, Vector2 b)[] Walls;
        public System.Func<Vector3, bool> Inside;
        public readonly List<GameObject> Built = new();
        public readonly HashSet<System.IntPtr> Spots = new();
        public bool Unlocked;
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
    };

    static bool _spotsBuilt;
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
        }
        _spotsBuilt = false;
        _itemCount = -1;
        _nextBuild = 0f;
    }

    public static bool InAnyArea(Vector3 p)
    {
        foreach (var a in Areas) if (a.Inside(p)) return true;
        return false;
    }

    static void RefreshItems()
    {
        if (Time.unscaledTime < _nextCheck && _itemCount >= 0) return;
        _nextCheck = Time.unscaledTime + 0.5f;
        try
        {
            var all = ApClient.Session.Items.AllItemsReceived;
            if (all.Count == _itemCount) return;
            _itemCount = all.Count;
            foreach (var it in all)
                if (ApClient.Items.TryGetValue(it.ItemId, out var r))
                    foreach (var a in Areas) if (r == a.Ref) a.Unlocked = true;
        }
        catch { }
    }

    static readonly HashSet<System.IntPtr> _locked = new();
    static string _lockedFor = "";

    public static HashSet<System.IntPtr> LockedSpotsFor(string roomId)
    {
        if (!Enabled || !ApClient.Connected || roomId != "Poolroom") return null;
        RefreshItems();
        if (!_spotsBuilt) BuildSpots();
        if (!_spotsBuilt) return null;
        string key = "";
        foreach (var a in Areas) key += a.Unlocked ? "1" : "0";
        if (key != _lockedFor)
        {
            _lockedFor = key;
            _locked.Clear();
            foreach (var a in Areas) if (!a.Unlocked) _locked.UnionWith(a.Spots);
        }
        return _locked.Count > 0 ? _locked : null;
    }

    static RoomObject Poolroom()
    {
        var all = GameBridge.Rooms?.Rooms;
        if (all == null) return null;
        foreach (var r in all) if (r != null && r.RoomId == "Poolroom") return r;
        return null;
    }

    static void BuildSpots()
    {
        var spots = Poolroom()?._ballSpots;
        if (spots == null || spots.Length == 0) return;
        foreach (var a in Areas) a.Spots.Clear();
        foreach (var s in spots)
        {
            if (s == null) continue;
            var p = s.Position;
            foreach (var a in Areas) if (a.Inside(p)) { a.Spots.Add(s.Pointer); break; }
        }
        _spotsBuilt = true;
        _lockedFor = "";
        foreach (var a in Areas)
            Plugin.Logger.LogInfo($"Pool locks: {a.Name} holds {a.Spots.Count} of {spots.Length} Poolroom balls");
    }

    public static void Tick()
    {
        if (!Enabled || !ApClient.Connected || !GameBridge.InGame) return;
        RefreshItems();
        if (!_spotsBuilt) BuildSpots();
        bool rebuild = Time.unscaledTime >= _nextBuild;
        foreach (var a in Areas)
        {
            if (a.Unlocked)
            {
                if (a.Built.Count == 0) continue;
                foreach (var w in a.Built) if (w != null) Object.Destroy(w);
                a.Built.Clear();
                Plugin.Logger.LogInfo($"Pool locks: {a.Name} Unlock received, walls removed");
                GameBridge.Notify(a.Toast);
                continue;
            }
            bool missing = a.Built.Count == 0;
            foreach (var w in a.Built) if (w == null) missing = true;
            if (!missing || !rebuild) continue;
            foreach (var w in a.Built) if (w != null) Object.Destroy(w);
            a.Built.Clear();
            int i = 0;
            foreach (var (from, to) in a.Walls) a.Built.Add(MakeWall($"{a.Name} {++i}", from, to, a.Floor));
        }
        if (rebuild) _nextBuild = Time.unscaledTime + 5f;
    }

    static GameObject MakeWall(string n, Vector2 a, Vector2 b, float Floor)
    {
        var mid = (a + b) / 2f;
        var dir = (b - a).normalized;
        float len = (b - a).magnitude + EndPad * 2f;
        float top = Floor + 15f;
        var from = new Vector3(mid.x, Floor + 1f, mid.y);
        if (Physics.Raycast(from, Vector3.up, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) top = hit.point.y;
        float height = top - Floor + 1.5f;
        var go = new GameObject("PlayroomsAP_PoolWall " + n);
        Object.DontDestroyOnLoad(go);
        go.layer = 0;
        go.transform.position = new Vector3(mid.x, Floor - 1.5f + height / 2f, mid.y);
        go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);
        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(Thickness, height, len);
        Plugin.Logger.LogInfo($"Pool locks: wall {n} at ({mid.x:0.0}, {mid.y:0.0}) length {len:0.0} height {height:0.0}");
        return go;
    }
}
