using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace PlayroomsAP;

public static class ColorLock
{
    public const string Kind = "color";

    static readonly (string Id, string Name, float From)[] Colors =
    {
        ("red", "Red", 348f), ("orange", "Orange", 5f), ("yellow", "Yellow", 32f),
        ("green", "Green", 75f), ("blue", "Blue", 152f), ("purple", "Purple", 243f),
    };

    const int Steps = 128;
    const float FadeSeconds = 2f;

    static bool _on, _logged;
    static readonly float[] _level = new float[Colors.Length];
    static bool _known;
    static float _next;
    static GameObject _holder;
    static ColorCurves _curves;
    static TextureCurve _curve;

    public static bool InSeed => _on;

    public static void Configure(bool on)
    {
        _on = on;
        _known = false;
        if (on) Plugin.Logger.LogInfo("Randomize Colors: on");
    }

    static bool Has(int i) => SaveState.Current.Get(SaveState.Current.Received, Kind + ":" + Colors[i].Id) > 0;

    public static void Received(string id)
    {
        foreach (var c in Colors) if (c.Id == id) GameBridge.Notify($"{c.Name} is back!");
    }

    public static string Summary()
    {
        var got = Enumerable.Range(0, Colors.Length).Where(Has).Select(i => Colors[i].Name).ToList();
        return $"Colors: {got.Count} / {Colors.Length}" + (got.Count > 0 && got.Count < Colors.Length ? $" ({string.Join(", ", got)})" : "");
    }

    public static void Tick()
    {
        if (!_on || !ApSaves.OnMatchingSave || !GameBridge.InGame || ApSaves.AtMenu) { Show(false); return; }
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.05f;

        bool changed = false, full = true;
        for (int i = 0; i < Colors.Length; i++)
        {
            float want = Has(i) ? 1f : 0f;
            float now = _known ? Mathf.MoveTowards(_level[i], want, 0.05f / FadeSeconds) : want;
            if (now != _level[i]) changed = true;
            _level[i] = now;
            if (now < 1f) full = false;
        }
        changed |= !_known;
        _known = true;
        if (full) { Show(false); return; }
        if (_holder == null) { Create(); changed = true; }
        if (changed) Apply();
        Show(true);
    }

    static void Show(bool on)
    {
        if (_holder != null && _holder.activeSelf != on) _holder.SetActive(on);
    }

    static void Create()
    {
        int layer = 0;
        var cam = Camera.main;
        var data = cam != null ? cam.GetComponent<HDAdditionalCameraData>() : null;
        if (data != null)
        {
            int mask = data.volumeLayerMask.value;
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) { layer = i; break; }
        }
        _holder = new GameObject("AP_ColorLock") { layer = layer, hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(_holder);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.hideFlags = HideFlags.HideAndDontSave;
        _curves = profile.Add(Il2CppInterop.Runtime.Il2CppType.Of<ColorCurves>(), false).Cast<ColorCurves>();
        _curves.hideFlags = HideFlags.HideAndDontSave;
        _curves.active = true;
        var volume = _holder.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10000f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
        Plugin.Logger.LogInfo($"Randomize Colors: picture control made on layer {layer}, camera {(cam != null ? cam.name : "none")}, HDRP camera {data != null}");
    }

    static int ColorAt(float hue)
    {
        for (int i = Colors.Length - 1; i >= 1; i--) if (hue >= Colors[i].From && hue < Colors[0].From) return i;
        return 0;
    }

    static void Apply()
    {
        var keys = new Keyframe[Steps + 1];
        for (int i = 0; i <= Steps; i++)
        {
            float t = (float)i / Steps;
            keys[i] = new Keyframe(t, 0.5f * _level[ColorAt(t * 360f % 360f)], 0f, 0f);
        }
        var bounds = new Vector2(0f, 1f);
        var old = _curve;
        _curve = new TextureCurve(new AnimationCurve(keys), 0.5f, false, ref bounds);
        _curves.hueVsSat.overrideState = true;
        _curves.hueVsSat.value = _curve;
        try { old?.Release(); } catch { }
        if (_logged) return;
        _logged = true;
        Plugin.Logger.LogInfo($"Randomize Colors: {Summary()}, curve set {_curves.hueVsSat.value != null}, in use {_curves.IsActive()}");
    }
}
