using System.Collections.Generic;
using TwoPixels.Ball;
using TwoPixels.Room;
using UnityEngine;

namespace PlayroomsAP;

public static class RainbowHunt
{
    public const int GoalId = 4;
    public static int Required = 5;
    public static bool Active => ApClient.Goal == GoalId;

    const float CycleSeconds = 6f;
    static readonly Dictionary<string, string> Names = new()
    {
        ["Playroom"] = "Playroom", ["RoomWaitingArea"] = "Waiting Area", ["Backroom"] = "Backroom",
        ["Poolroom"] = "Poolroom", ["Room_School"] = "School", ["Room_Office"] = "Office", ["Room_Hotel"] = "Hotel",
    };

    static Material _mat;
    static bool _failed, _loggedProps;
    static float _nextScan;
    static System.IntPtr _lastRoom;
    static readonly Dictionary<string, (RoomObject, BallSpot)> _targets = new();

    public static bool IsTarget(BallSpot spot)
    {
        if (!Active || spot == null) return false;
        foreach (var (_, t) in _targets.Values)
            if (t != null && t.Pointer == spot.Pointer && !t.IsCollected) return true;
        return false;
    }

    public static string Ref(string roomId) => "rainbow:" + roomId;
    public static string Name(string roomId) => roomId != null && Names.TryGetValue(roomId, out var n) ? n : roomId;

    public static void Reset()
    {
        _failed = false;
        _lastRoom = System.IntPtr.Zero;
        _targets.Clear();
        RainbowScanner.Reset();
    }

    public static int Found()
    {
        int n = 0;
        foreach (var id in Names.Keys)
            if (SaveState.Current.RainbowFound.Contains(id) || ApClient.IsChecked(Ref(id))) n++;
        return n;
    }

    public static int SpotIndexFor(string roomId) =>
        Active && roomId != null && SaveState.Current.RainbowSpots.TryGetValue(roomId, out var i) ? i : -1;

    public static bool IsRainbowSpot(RoomObject room, BallSpot spot) =>
        Active && room != null && spot != null && SaveState.Current.RainbowSpots.TryGetValue(room.RoomId ?? "", out var i)
        && spot.SpotIndex == i;

    public static void Tick()
    {
        if (!Active || _failed) return;
        var balls = GameBridge.Balls;
        var rooms = GameBridge.Rooms?.Rooms;
        if (balls == null || rooms == null) return;
        if (!EnsureLook(balls)) return;
        Animate();
        Draw(balls);
        RainbowScanner.TickSound();

        float now = Time.unscaledTime;
        if (now < _nextScan) return;
        _nextScan = now + 0.5f;
        foreach (var room in rooms)
            if (room != null) Scan(balls, room);
        RoomEntryToast();
    }

    static bool EnsureLook(BallService b)
    {
        if (_mat != null) return true;
        try
        {
            var plain = b.GetColorMaterial(0);
            _mat = new Material(plain) { name = "AP Rainbow Ball" };
            Plugin.Logger.LogInfo($"Ball Hunt: own material from '{plain.name}' ({plain.shader?.name}), needs {Required} of 7");
            return true;
        }
        catch (System.Exception e)
        {
            _failed = true;
            Plugin.Logger.LogError("Ball Hunt: " + e);
            GameBridge.Notify("Ball Hunt: the Rainbow Balls could not be set up (see the log).");
            return false;
        }
    }

    static void Animate()
    {
        float h = Time.time / CycleSeconds % 1f;
        var c = Color.HSVToRGB(h, 0.75f, 1f);
        var used = _loggedProps ? null : new List<string>();
        foreach (var p in new[] { "_BaseColor", "_Color" })
            if (_mat.HasProperty(p)) { _mat.SetColor(p, c); used?.Add(p); }
        if (_mat.HasProperty("_EmissiveColor")) { _mat.SetColor("_EmissiveColor", c * 2f); used?.Add("_EmissiveColor"); }
        if (used != null)
        {
            _loggedProps = true;
            Plugin.Logger.LogInfo($"Ball Hunt: animating '{_mat.shader?.name}' [{string.Join(",", used)}]");
        }
    }

    static void Scan(BallService b, RoomObject room)
    {
        var spots = room._ballSpots;
        string id = room.RoomId;
        if (spots == null || spots.Length == 0 || id == null || !Names.ContainsKey(id)) return;
        var st = SaveState.Current;

        if (!st.RainbowSpots.TryGetValue(id, out int idx) || Find(spots, idx) == null)
        {
            if (st.RainbowFound.Contains(id)) return;
            idx = Choose(b, id, spots);
            if (idx < 0) return;
            st.RainbowSpots[id] = idx;
            SaveState.Save();
            Plugin.Logger.LogInfo($"Ball Hunt: {id} Rainbow Ball is spot {idx} of {spots.Length}");
        }
        var spot = Find(spots, idx);
        if (spot == null) return;

        if (spot.IsCollected)
        {
            _targets.Remove(id);
            if (st.RainbowFound.Add(id))
            {
                SaveState.Save();
                Plugin.Logger.LogInfo($"Ball Hunt: picked up the {id} Rainbow Ball");
                GameBridge.Notify($"Rainbow Ball found in the {Name(id)}! ({Found()}/{Required})");
            }
            ApClient.Check(Ref(id));
            return;
        }
        Paint(b, spot, id, room);
    }

    static BallSpot Find(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<BallSpot> spots, int idx)
    {
        if (idx >= 0 && idx < spots.Length && spots[idx] != null && spots[idx].SpotIndex == idx) return spots[idx];
        foreach (var s in spots) if (s != null && s.SpotIndex == idx) return s;
        return null;
    }

    static int Choose(BallService b, string roomId, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<BallSpot> spots)
    {
        uint h = 2166136261;
        foreach (char ch in (ApClient.Session?.RoomState.Seed ?? "") + ":" + ApClient.SlotName + ":" + roomId)
        {
            h ^= ch;
            h *= 16777619;
        }
        int n = spots.Length, start = (int)(h % (uint)n), fallback = -1;
        for (int k = 0; k < n && k < 4000; k++)
        {
            var s = spots[(start + k) % n];
            if (s == null || s.IsCollected) continue;
            if (fallback < 0) fallback = s.SpotIndex;
            bool buried;
            try { buried = b.IsBuried(s.Position); } catch { buried = false; }
            if (!buried) return s.SpotIndex;
        }
        return fallback;
    }

    static void Paint(BallService b, BallSpot spot, string id, RoomObject room)
    {
        _targets[id] = (room, spot);
        Plugin.CrumbOnce($"Ball Hunt: tracking {id} spot {spot.SpotIndex}");
    }

    static void Draw(BallService b)
    {
        if (_targets.Count == 0) return;
        Mesh mesh;
        Vector3 scale;
        try { mesh = b.BallMesh; scale = b.BallScale * 1.04f; } catch { return; }
        if (mesh == null) return;
        foreach (var (room, spot) in _targets.Values)
        {
            try
            {
                if (spot == null || spot.IsCollected || room == null || room.IsHidden) continue;
                var ball = spot.Instance;
                Vector3 pos;
                Quaternion rot;
                if (ball != null) { var t = ball.transform; pos = t.position; rot = t.rotation; }
                else { pos = spot.Position; rot = Quaternion.identity; }
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(pos, rot, scale), _mat, 0);
            }
            catch (System.Exception e) { Plugin.LogOnce("Ball Hunt draw: " + e.Message); }
        }
    }

    static void RoomEntryToast()
    {
        var room = GameBridge.Rooms?.PlayerRoom;
        var ptr = room?.Pointer ?? System.IntPtr.Zero;
        if (ptr == _lastRoom) return;
        _lastRoom = ptr;
        var id = room?.RoomId;
        if (id == null || !Names.ContainsKey(id) || SaveState.Current.RainbowFound.Contains(id) || ApClient.IsChecked(Ref(id))) return;
        GameBridge.Notify($"A Rainbow Ball is hiding somewhere in the {Name(id)}.");
    }
}

[HarmonyLib.HarmonyPatch]
static class RainbowScanner
{
    static Material _gold;
    static bool _inGold;
    static AudioClip _clip;
    static float _soundAt = -1f;
    static TwoPixels.Player.ScannerBehaviour _soundScanner;
    static readonly List<(int, BallSpot)> _pulled = new();
    static bool _received;
    static float _nextCheck;

    public static bool Received
    {
        get
        {
            if (_received || !ApClient.Connected) return _received;
            if (Time.unscaledTime < _nextCheck) return false;
            _nextCheck = Time.unscaledTime + 0.5f;
            try
            {
                foreach (var it in ApClient.Session.Items.AllItemsReceived)
                    if (ApClient.Items.TryGetValue(it.ItemId, out var r) && r == "rainbowscanner") { _received = true; break; }
            }
            catch { }
            return _received;
        }
    }

    public static void Reset() { _received = false; _nextCheck = 0f; _soundAt = -1f; _soundScanner = null; }

    static bool On => RainbowHunt.Active && Received;

    [HarmonyLib.HarmonyPostfix, HarmonyLib.HarmonyPatch(typeof(TwoPixels.Player.ScannerBehaviour), nameof(TwoPixels.Player.ScannerBehaviour.CollectSpots))]
    static void Collected(TwoPixels.Player.ScannerBehaviour __instance)
    {
        try
        {
            if (!On) return;
            var spots = __instance._spots;
            if (spots == null) return;
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                if (!RainbowHunt.IsTarget(s)) continue;
                float speed = 0f;
                try { speed = __instance.ScannerBehaviourData.WaveSpeed; } catch { }
                float d = Vector3.Distance(__instance._origin, s.Position);
                _soundAt = Time.time + (speed > 0.01f ? d / speed : 0f);
                _soundScanner = __instance;
                Plugin.Logger.LogInfo($"Ball Hunt: scanner found a Rainbow Ball {d:0.0}m away");
                return;
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("Ball Hunt scan: " + e.Message); }
    }

    [HarmonyLib.HarmonyPrefix, HarmonyLib.HarmonyPatch(typeof(TwoPixels.Player.ScannerBehaviour), nameof(TwoPixels.Player.ScannerBehaviour.DrawReveal))]
    static void BeforeReveal(TwoPixels.Player.ScannerBehaviour __instance)
    {
        _pulled.Clear();
        if (_inGold || !On) return;
        try
        {
            var spots = __instance._spots;
            if (spots == null) return;
            for (int i = spots.Count - 1; i >= 0; i--)
                if (RainbowHunt.IsTarget(spots[i])) { _pulled.Add((i, spots[i])); spots.RemoveAt(i); }
        }
        catch (System.Exception e) { Plugin.LogOnce("Ball Hunt reveal: " + e.Message); }
    }

    [HarmonyLib.HarmonyPostfix, HarmonyLib.HarmonyPatch(typeof(TwoPixels.Player.ScannerBehaviour), nameof(TwoPixels.Player.ScannerBehaviour.DrawReveal))]
    static void AfterReveal(TwoPixels.Player.ScannerBehaviour __instance, float elapsed, float speed)
    {
        if (_inGold || _pulled.Count == 0) return;
        var pulled = new List<(int, BallSpot)>(_pulled);
        _pulled.Clear();
        var spots = __instance._spots;
        var normal = __instance._revealMaterial;
        var gold = Gold(normal);
        if (gold != null)
        {
            var only = new Il2CppSystem.Collections.Generic.List<BallSpot>();
            foreach (var (_, s) in pulled) only.Add(s);
            _inGold = true;
            try
            {
                __instance._spots = only;
                __instance._revealMaterial = gold;
                __instance.DrawReveal(elapsed, speed);
            }
            catch (System.Exception e) { Plugin.LogOnce("Ball Hunt gold marker: " + e.Message); }
            finally
            {
                __instance._revealMaterial = normal;
                __instance._spots = spots;
                _inGold = false;
            }
        }
        try
        {
            for (int k = pulled.Count - 1; k >= 0; k--)
            {
                var (i, s) = pulled[k];
                spots.Insert(System.Math.Min(i, spots.Count), s);
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("Ball Hunt reveal restore: " + e.Message); }
    }

    static Material Gold(Material normal)
    {
        if (_gold != null) return _gold;
        if (normal == null) return null;
        _gold = new Material(normal) { name = "AP Rainbow Marker" };
        var gold = new Color(1f, 0.76f, 0.12f);
        var sh = _gold.shader;
        var names = new List<string>();
        for (int i = 0; i < sh.GetPropertyCount(); i++)
        {
            if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
            string n = sh.GetPropertyName(i);
            var c = _gold.GetColor(n);
            float lum = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (lum <= 0f) continue;
            _gold.SetColor(n, new Color(gold.r * lum, gold.g * lum, gold.b * lum, c.a));
            names.Add($"{n}={c}");
        }
        Plugin.Logger.LogInfo($"Ball Hunt: golden scanner marker from '{normal.name}' ({sh.name}), tinted [{string.Join(", ", names)}]");
        return _gold;
    }

    public static void TickSound()
    {
        if (_soundAt < 0f || Time.time < _soundAt) return;
        _soundAt = -1f;
        try
        {
            var clip = PurchaseClip();
            if (clip == null) { Plugin.LogOnce("Ball Hunt: no purchase sound found"); return; }
            if (_soundScanner != null) _soundScanner.PlayClip(clip, 1f);
            else AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        }
        catch (System.Exception e) { Plugin.LogOnce("Ball Hunt sound: " + e.Message); }
    }

    static AudioClip PurchaseClip()
    {
        if (_clip != null) return _clip;
        foreach (var p in GameBridge.FindAll<TwoPixels.Interactables.PurchaseInteractable>())
        {
            if (p == null || p.purchaseSound == null) continue;
            _clip = p.purchaseSound;
            Plugin.Logger.LogInfo($"Ball Hunt: purchase sound '{_clip.name}' from {p.name}");
            break;
        }
        return _clip;
    }
}
