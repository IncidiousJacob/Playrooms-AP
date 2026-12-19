using System.Collections.Generic;
using TwoPixels.Collectables;
using TwoPixels.Interactables;
using UnityEngine;

namespace PlayroomsAP;

static class Glow
{
    class Entry
    {
        public CollectableInteractable Obj;
        public string GameRef;
        public List<(Material mat, Color old, float exposure, Mode mode)> Mats;
    }

    static readonly List<Entry> Tracked = new();
    static readonly Dictionary<System.IntPtr, Entry> Lit = new();
    static float _nextScan;
    static readonly Color Tint = new(1f, 0.85f, 0.3f);

    public static void Update()
    {
        if (!Plugin.GlowEnabled.Value || !ApClient.Connected || !GameBridge.InGame) { ClearAll(); return; }
        float now = Time.unscaledTime;
        if (now >= _nextScan) { _nextScan = now + 15f; Rescan(); }

        var cam = Camera.main;
        if (cam == null) return;
        var eye = cam.transform.position;
        float range = Plugin.GlowRange.Value, pulse = 0.55f + 0.45f * Mathf.Sin(now * 3f);

        foreach (var e in Tracked)
        {
            bool alive = e.Obj != null && e.Obj.gameObject.activeInHierarchy;
            bool near = alive && Vector3.Distance(eye, e.Obj.transform.position) <= range
                        && !ApClient.IsChecked(e.GameRef);
            var key = e.Obj != null ? e.Obj.Pointer : System.IntPtr.Zero;
            if (near)
            {
                if (!Lit.ContainsKey(key)) Light(e);
                SetIntensity(e, pulse);
            }
            else if (Lit.ContainsKey(key)) Restore(e);
        }
    }

    static void Rescan()
    {
        var seen = new HashSet<System.IntPtr>();
        foreach (var e in Tracked) if (e.Obj != null) seen.Add(e.Obj.Pointer);
        foreach (var o in GameBridge.FindAll<CollectableInteractable>())
        {
            if (o == null || seen.Contains(o.Pointer)) continue;
            var def = o.Definition;
            if (def == null || string.IsNullOrEmpty(def.CollectableId)) continue;
            var gameRef = "find:" + def.CollectableId;
            if (!ApClient.Locations.ContainsKey(gameRef)) { Plugin.CrumbOnce($"glow skip {gameRef}: not a check in this seed"); continue; }
            Tracked.Add(new Entry { Obj = o, GameRef = gameRef });
            Plugin.CrumbOnce($"glow track {gameRef} (checked={ApClient.IsChecked(gameRef)})");
        }
        Tracked.RemoveAll(e => e.Obj == null);
        var dead = new List<System.IntPtr>();
        foreach (var kv in Lit) if (kv.Value.Obj == null) dead.Add(kv.Key);
        foreach (var k in dead) Lit.Remove(k);
    }

    static List<Renderer> Renderers(CollectableInteractable o)
    {
        var list = new List<Renderer>();
        Transform t = o.transform;
        for (int up = 0; up < 3 && t != null; up++, t = t.parent)
        {
            var rs = t.GetComponentsInChildren<Renderer>(false);
            if (rs.Length == 0) continue;
            if (rs.Length > 24) break;
            foreach (var r in rs) if (r != null) list.Add(r);
            if (list.Count > 0) break;
        }
        return list;
    }

    static void Light(Entry e)
    {
        e.Mats = new();
        var rs = Renderers(e.Obj);
        var shaders = new HashSet<string>();
        foreach (var r in rs)
        {
            foreach (var m in r.materials)
            {
                if (m == null) continue;
                shaders.Add(m.shader != null ? m.shader.name : "?");
                var mode = m.HasProperty("_EmissiveColor") ? Mode.Hdrp : m.HasProperty("_EmissionColor") ? Mode.Std
                         : m.HasProperty("_BaseColor") ? Mode.Base : m.HasProperty("_Color") ? Mode.Color : Mode.None;
                if (mode == Mode.None) continue;
                var old = m.GetColor(Prop(mode));
                float exp = m.HasProperty("_EmissiveExposureWeight") ? m.GetFloat("_EmissiveExposureWeight") : 1f;
                e.Mats.Add((m, old, exp, mode));
                if (mode == Mode.Hdrp && m.HasProperty("_EmissiveExposureWeight")) m.SetFloat("_EmissiveExposureWeight", 0f);
                if (mode == Mode.Std) m.EnableKeyword("_EMISSION");
            }
        }
        Plugin.LogOnce($"Glow {e.GameRef}: {rs.Count} renderers, {e.Mats.Count} materials, shaders [{string.Join(",", shaders)}]");
        Lit[e.Obj.Pointer] = e;
    }

    enum Mode { None, Hdrp, Std, Base, Color }
    static string Prop(Mode m) => m switch { Mode.Hdrp => "_EmissiveColor", Mode.Std => "_EmissionColor", Mode.Base => "_BaseColor", _ => "_Color" };

    static void SetIntensity(Entry e, float k)
    {
        var glow = Tint * (Plugin.GlowStrength.Value * k);
        foreach (var (m, old, _, mode) in e.Mats)
        {
            if (m == null) continue;
            if (mode == Mode.Hdrp || mode == Mode.Std) m.SetColor(Prop(mode), glow);
            else m.SetColor(Prop(mode), Color.Lerp(old, Tint, 0.35f + 0.4f * k));
        }
    }

    static void Restore(Entry e)
    {
        if (e.Mats != null)
            foreach (var (m, old, exp, mode) in e.Mats)
            {
                if (m == null) continue;
                m.SetColor(Prop(mode), old);
                if (mode == Mode.Hdrp && m.HasProperty("_EmissiveExposureWeight")) m.SetFloat("_EmissiveExposureWeight", exp);
            }
        e.Mats = null;
        Lit.Remove(e.Obj != null ? e.Obj.Pointer : System.IntPtr.Zero);
    }

    static void ClearAll()
    {
        foreach (var e in new List<Entry>(Lit.Values)) Restore(e);
    }
}
