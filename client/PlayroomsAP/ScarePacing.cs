using System.Collections.Generic;
using HarmonyLib;
using TwoPixels.EasterEgg;
using UnityEngine;

namespace PlayroomsAP;

public static class ScarePacing
{
    sealed class Pace
    {
        public int Min, Max;
        public float MinutesPerScare, Cooldown, Rest, Dusk, Dwell, FirstDwell, Retry, StandDown, WatcherChance;
    }

    static readonly Pace More = new()
    {
        Min = 3, Max = 7, MinutesPerScare = 1.2f, Cooldown = 45f, Rest = 40f, Dusk = 45f, Dwell = 20f, FirstDwell = 30f,
        Retry = 60f, StandDown = 30f, WatcherChance = 0.75f,
    };
    static readonly Pace Many = new()
    {
        Min = 20, Max = 40, MinutesPerScare = 0.3f, Cooldown = 20f, Rest = 15f, Dusk = 30f, Dwell = 8f, FirstDwell = 12f,
        Retry = 30f, StandDown = 15f, WatcherChance = 1f,
    };

    public static int Frequency;

    const float PushGap = 30f;
    const double AlmostClean = 95;

    static readonly Dictionary<string, string> NeedsBalls = new()
    {
        ["playroom_ball_wake"] = "Playroom", ["waitingarea_ball_rain"] = "RoomWaitingArea",
    };

    static readonly HashSet<string> NeedsPit = new() { "playroom_pit_deposit", "playroom_pit_hand_catch" };

    static System.IntPtr _director;
    static float _next;

    public static void Configure(int frequency)
    {
        Frequency = Mathf.Clamp(frequency, 0, 2);
        _director = System.IntPtr.Zero;
    }

    static bool On => ApClient.Connected && !Christmas.On && ApSaves.OnMatchingSave && GameBridge.InGame && !GameBridge.IsCozy;

    static bool Pressing(string cueId) =>
        (NeedsBalls.ContainsKey(cueId) || NeedsPit.Contains(cueId)) && Open("scare:" + cueId);

    static bool Open(string gameRef) => ApClient.Locations.ContainsKey(gameRef) && !ApClient.IsChecked(gameRef);

    public static void Tick()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 2f;
        if (!On) return;
        var h = HorrorDirector.Instance;
        if (h != null && h.Pointer != _director)
        {
            _director = h.Pointer;
            if (Frequency > 0) Apply(h, Frequency == 1 ? More : Many);
        }
    }

    static void Apply(HorrorDirector h, Pace p)
    {
        h.minScaresPerDay = p.Min;
        h.maxScaresPerDay = p.Max;
        h.dayMinutesPerScare = p.MinutesPerScare;
        h.cooldownAfterScare = p.Cooldown;
        h.restPhase = p.Rest;
        h.quietBeforeDusk = p.Dusk;
        h.roomDwell = p.Dwell;
        h.firstVisitDwell = p.FirstDwell;
        h.retryPause = p.Retry;
        h.pauseAfterStandDown = p.StandDown;
        int watchers = 0;
        foreach (var w in GameBridge.FindAll<HorrorPitWatcherCue>())
        {
            if (w == null || !w.gameObject.scene.IsValid()) continue;
            w.chance = Mathf.Max(w.chance, p.WatcherChance);
            watchers++;
        }
        Plugin.Logger.LogInfo($"Scare Frequency {(Frequency == 1 ? "more" : "many")}: {h.ScaresBudget} scares today, {watchers} pit watchers");
    }

    public static void SendImpossible()
    {
        if (!On) return;
        foreach (var kv in NeedsBalls)
        {
            if (!Open("scare:" + kv.Key)) continue;
            foreach (var (room, got, total) in GameBridge.RoomProgress())
                if (room == kv.Value && total > 0 && 100.0 * got / total >= AlmostClean) Give(kv.Key, "the room has almost no balls left");
        }
        if (LocationTracker.FullPits >= 8)
            foreach (var id in NeedsPit)
                if (Open("scare:" + id)) Give(id, "every pit is full");
    }

    static void Give(string cueId, string why)
    {
        Plugin.Logger.LogInfo($"Scares: {cueId} can't happen any more ({why}), sending its check");
        ApClient.Check("scare:" + cueId);
    }

    [HarmonyPatch(typeof(HorrorDirector), nameof(HorrorDirector.MayStage))]
    static class PushPatch
    {
        static void Postfix(HorrorCue cue, ref bool __result)
        {
            if (__result || cue == null) return;
            try
            {
                if (!On || !Pressing(cue.cueId) || HorrorCue.IsSuppressed) return;
                var d = GameBridge.DayTime;
                var h = HorrorDirector.Instance;
                if (d == null || h == null || d.IsPrologue || d.IsTransitioning || d.CurrentDayTime != TwoPixels.DayTime.DayTimeType.Day) return;
                if (d.RemainingTime < PushGap || Time.time - h._lastScareAt < PushGap) return;
                __result = true;
            }
            catch (System.Exception e) { Plugin.LogOnce("Scares, push: " + e.Message); }
        }
    }
}
