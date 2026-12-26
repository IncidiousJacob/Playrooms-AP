using System;
using System.Collections.Generic;
using System.Linq;
using TwoPixels.Ball;
using TwoPixels.Player;
using UnityEngine;

namespace PlayroomsAP;

public static class Equipment
{
    public static List<string> Colors = new();

    const int RobotBase = 0, StationBase = 10, DeviceBase = 20, HandBase = 30;

    static readonly Dictionary<IntPtr, Color> _done = new();
    static readonly HashSet<string> _surveyed = new();
    static float _next;
    static string _key, _lastCounts;

    public static void Reset() { _done.Clear(); _orig.Clear(); _next = 0; _hand = null; _nextHandSearch = 0; _lastCounts = null; }

    public static void Tick()
    {
        if (Colors.Count == 0 || !ApSaves.OnMatchingSave) return;
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 10f;
        var key = string.Join(",", Colors);
        if (key != _key) { _key = key; _done.Clear(); }
        try
        {
            var robots = UnityEngine.Object.FindObjectsOfType<RobotVacuum>(true);
            var stations = UnityEngine.Object.FindObjectsOfType<RobotStation>(true);
            var devices = UnityEngine.Object.FindObjectsOfType<VacuumDevice>(true);
            string counts = $"{robots.Length} robots, {stations.Length} stations, {devices.Length} ball vacuums, hand {(FindHand() != null ? "found" : "not found")}";
            if (counts != _lastCounts) { _lastCounts = counts; Plugin.Logger.LogInfo("Equipment in scene: " + counts); }
            foreach (var r in robots) Paint(r.gameObject, "robot", RobotBase + r.FleetIndex);
            foreach (var s in stations) Paint(s.gameObject, "station", StationBase + s.FleetIndex);
            foreach (var d in devices) Paint(d.gameObject, "device", DeviceBase + d.DeviceIndex);
            var hand = FindHand();
            if (hand != null) Paint(hand, "hand", HandBase);
        }
        catch (Exception e) { Plugin.LogOnce("Equipment colours: " + e); }
    }

    static GameObject _hand;
    static float _nextHandSearch;

    static bool HasHandVacuum()
    {
        try
        {
            foreach (var it in ApClient.Session.Items.AllItemsReceived)
                if (ApClient.Items.TryGetValue(it.ItemId, out var r) && r == "tool:tool_handvac") return true;

            return !ApClient.Items.ContainsValue("tool:tool_handvac");
        }
        catch { return true; }
    }

    static GameObject FindHand()
    {
        if (_hand != null) return _hand;
        if (Time.unscaledTime < _nextHandSearch) return null;
        _nextHandSearch = Time.unscaledTime + 60f;
        if (!HasHandVacuum()) return null;
        Transform best = null;
        foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
        {
            var raw = t.name;
            if (raw.IndexOf("hand", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var n = raw.Replace(" ", "").Replace("_", "");
            if (n.IndexOf("handvac", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (t.GetComponentInParent<RobotVacuum>(true) != null || t.GetComponentInParent<VacuumDevice>(true) != null) continue;
            if (t.GetComponentsInChildren<MeshRenderer>(true).Length == 0 && t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 0) continue;
            var top = t;
            for (var p = t.parent; p != null; p = p.parent)
                if (p.name.Replace(" ", "").Replace("_", "").IndexOf("handvac", StringComparison.OrdinalIgnoreCase) >= 0) top = p;
            if (best == null || Depth(top) < Depth(best)) best = top;
        }
        if (best == null) return null;
        Plugin.Crumb($"equipment hand root: {Path(best)}");
        _hand = best.gameObject;
        return _hand;
    }

    static int Depth(Transform t) { int d = 0; for (var p = t.parent; p != null; p = p.parent) d++; return d; }

    static string Path(Transform t) { var s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }

    static Color ColorFor(int slot) => GameBridge.Hex(Colors[((slot % Colors.Count) + Colors.Count) % Colors.Count]);

    static void Paint(GameObject go, string kind, int slot)
    {
        var tint = ColorFor(slot);
        if (_done.TryGetValue(go.Pointer, out var had) && had == tint) return;
        int mats = 0, tinted = 0;
        foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
        {
            if (rend == null || rend is ParticleSystemRenderer || rend is LineRenderer || rend is TrailRenderer) continue;
            var list = rend.materials;
            foreach (var m in list)
            {
                if (m == null) continue;
                mats++;
                Survey(kind, m);
                if (Tint(m, tint)) tinted++;
            }
        }
        _done[go.Pointer] = tint;
        Plugin.Logger.LogInfo($"Equipment colour: {kind} #{slot % 10} -> #{ColorUtility.ToHtmlStringRGB(tint)} ({tinted}/{mats} materials)");
    }

    static readonly string[] Props = { "_BaseColor", "_Color", "_BaseColorTint", "_Tint", "_MainColor", "_Albedo" };

    static bool Tint(Material m, Color tint)
    {
        bool any = false;
        foreach (var p in Props)
        {
            if (!m.HasProperty(p)) continue;
            var orig = OriginalOf(m, p);
            m.SetColor(p, new Color(orig.r * tint.r, orig.g * tint.g, orig.b * tint.b, orig.a));
            any = true;
        }
        return any;
    }

    static readonly Dictionary<IntPtr, Dictionary<string, Color>> _orig = new();

    static Color OriginalOf(Material m, string prop)
    {
        if (!_orig.TryGetValue(m.Pointer, out var d)) _orig[m.Pointer] = d = new();
        if (!d.TryGetValue(prop, out var c)) d[prop] = c = m.GetColor(prop);
        return c;
    }

    static void Survey(string kind, Material m)
    {
        var sh = m.shader;
        var name = sh != null ? sh.name : "?";
        if (!_surveyed.Add(kind + "|" + name)) return;
        var cols = new List<string>();
        try
        {
            int n = sh.GetPropertyCount();
            for (int i = 0; i < n; i++)
                if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color) cols.Add(sh.GetPropertyName(i));
        }
        catch (Exception e) { cols.Add("(" + e.Message + ")"); }
        Plugin.Crumb($"equipment {kind}: material '{m.name}' shader '{name}' colours [{string.Join(",", cols)}]");
    }
}
