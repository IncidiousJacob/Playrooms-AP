using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using TwoPixels.Ball;
using UnityEngine;

namespace PlayroomsAP;

public static class RobotNames
{
    static readonly List<string> New = new();
    static readonly Dictionary<string, string> Swap = new();
    static readonly Dictionary<int, string> Original = new();
    static Regex _find;
    static float _nextLook;
    static System.IntPtr _mutedClip;
    static int _mutedFrame = -1;

    static bool On => New.Count > 0 && ApSaves.OnMatchingSave;

    public static void Configure(IEnumerable<string> names)
    {
        New.Clear();

        if (names != null) New.AddRange(names.Select(n => n.Replace("<", "").Replace(">", "").Trim()));
        Swap.Clear();
        Original.Clear();
        _find = null;
        _nextLook = 0f;
    }

    static string NameFor(RobotVacuum r)
    {
        if (!On || r == null || r._guest) return null;
        int i = r.robotIndex;
        return i >= 0 && i < New.Count && New[i].Length > 0 ? New[i] : null;
    }

    static void Learn()
    {
        if (_find != null || Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 5f;
        foreach (var r in GameBridge.FindAll<RobotVacuum>())
        {
            var to = NameFor(r);
            if (to == null) continue;
            var from = r.ShortName;
            if (string.IsNullOrEmpty(from)) continue;
            Original[r.robotIndex] = from;
            Swap[from] = to;
        }
        if (Swap.Count == 0) return;
        _find = new Regex(@"(?<!\w)(" + string.Join("|", Swap.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + @")(?=s?(?!\w))");
        Plugin.Logger.LogInfo("Robot names: " + string.Join(", ", Original.OrderBy(kv => kv.Key).Select(kv => $"#{kv.Key} {kv.Value} -> {Swap[kv.Value]}")));
    }

    struct Held { public bool Set; public string Name; }

    static Held Take(RobotVacuum r)
    {
        var name = NameFor(r);
        if (name == null) return default;
        Learn();
        var held = new Held { Set = true, Name = r.ownName };
        r.ownName = name;
        return held;
    }

    static void PutBack(RobotVacuum r, Held held)
    {
        if (held.Set) r.ownName = held.Name;
    }

    [HarmonyPatch(typeof(RobotVacuum), nameof(RobotVacuum.Speak))]
    static class SpeakPatch
    {
        static void Prefix(RobotVacuum __instance, ref string text, AudioClip clip, out Held __state)
        {
            __state = default;
            if (!On) return;
            try
            {
                Learn();
                if (_find != null && !string.IsNullOrEmpty(text) && _find.IsMatch(text))
                {
                    text = _find.Replace(text, m => Swap[m.Value]);
                    if (clip != null)
                    {
                        var voice = __instance.voiceSource;
                        if (voice != null && voice.clip != null && voice.clip.Pointer == clip.Pointer) voice.Stop();
                        _mutedClip = clip.Pointer;
                        _mutedFrame = Time.frameCount;
                    }
                }
                __state = Take(__instance);
            }
            catch (System.Exception e) { Plugin.LogOnce("Robot names, speech: " + e.Message); }
        }

        static void Postfix(RobotVacuum __instance, Held __state) => PutBack(__instance, __state);
    }

    [HarmonyPatch(typeof(RobotVacuum), nameof(RobotVacuum.SayClip))]
    static class SayClipPatch
    {
        static bool Prefix(AudioClip clip, ref bool __result)
        {
            if (_mutedFrame != Time.frameCount || clip == null || clip.Pointer != _mutedClip) return true;
            _mutedFrame = -1;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(RobotVacuum), nameof(RobotVacuum.ShowPromptColumn))]
    static class StatusPatch
    {
        static void Prefix(RobotVacuum __instance, out Held __state)
        {
            __state = default;
            try { __state = Take(__instance); }
            catch (System.Exception e) { Plugin.LogOnce("Robot names, display: " + e.Message); }
        }

        static void Postfix(RobotVacuum __instance, Held __state) => PutBack(__instance, __state);
    }
}
