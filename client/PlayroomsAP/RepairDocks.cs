using System;
using System.Collections.Generic;
using HarmonyLib;
using TwoPixels.BackroomCleaner;
using UnityEngine;

namespace PlayroomsAP;

public static class RepairDocks
{
    public const int Total = 4;
    const string KeyPrefix = "event_advent16_dock_";

    static SeasonalRobotDock _dock;
    static readonly Dictionary<IntPtr, int> _presses = new();
    static readonly HashSet<int> _done = new();

    public static string Key(int number) => KeyPrefix + number;
    public static string Ref(int number) => "dock:" + number;
    public static bool HasKit(int number) => Christmas.Count("repairkit:" + number) > 0;
    public static bool IsRepaired(int number) => GameBridge.GetStatistic(Key(number)) > 0;

    public static bool InSeed => Christmas.Active && ApClient.Locations.ContainsKey(Ref(1));

    public static void Poll()
    {
        if (!InSeed) return;
        if (_dock == null)
        {
            _presses.Clear();
            _done.Clear();
            foreach (var d in GameBridge.FindAll<SeasonalRobotDock>())
                if (d != null && d.gameObject.scene.IsValid()) { _dock = d; break; }
            if (_dock == null) { Plugin.LogOnce("Repairs: the broken stations weren't found"); return; }
            for (int i = 0; i < _dock.presses.Length; i++) if (_dock.presses[i] != null) _presses[_dock.presses[i].Pointer] = _dock.presses[i].Index + 1;
            for (int n = 1; n <= Total; n++) if (IsRepaired(n)) _done.Add(n);
            Plugin.Logger.LogInfo($"Repairs: {_presses.Count} broken stations found, {_done.Count} already repaired");
            return;
        }
        for (int n = 1; n <= Total; n++)
        {
            if (!IsRepaired(n) || !_done.Add(n) || ApClient.Remote) continue;
            try
            {
                var robot = _dock.extraRobots[n - 1];
                if (robot != null && _dock.stations[n - 1] != null) robot.DockAt(_dock.stations[n - 1]);
                Plugin.Logger.LogInfo($"Repairs: station {n} was repaired by another player");
            }
            catch (Exception e) { Plugin.LogOnce("Repairs: " + e.Message); }
        }
    }

    static string Label(int number) => HasKit(number) ? $"Repair station {number}" : $"Station {number}: needs Station Repair Kit {number}";

    [HarmonyPatch(typeof(SeasonalRobotDock), nameof(SeasonalRobotDock.ResetsLeft))]
    static class NoReset
    {
        static void Postfix(ref int __result) { if (InSeed) __result = 0; }
    }

    [HarmonyPatch(typeof(SeasonalRobotDock), nameof(SeasonalRobotDock.Price))]
    static class NoPrice
    {
        static void Postfix(ref int __result) { if (InSeed) __result = 0; }
    }

    [HarmonyPatch(typeof(SeasonalAdventPress), nameof(SeasonalAdventPress.HoverLabel), MethodType.Getter)]
    static class LabelPatch
    {
        static void Postfix(SeasonalAdventPress __instance, ref string __result)
        {
            if (InSeed && _presses.TryGetValue(__instance.Pointer, out int n) && !IsRepaired(n)) __result = Label(n);
        }
    }

    [HarmonyPatch(typeof(SeasonalRobotDock), nameof(SeasonalRobotDock.OnPressed))]
    static class PressPatch
    {
        static float _next;

        static bool Prefix(SeasonalAdventPress pressed)
        {
            if (!InSeed || pressed == null) return true;
            int n = pressed.Index + 1;
            if (IsRepaired(n)) return true;
            if (HasKit(n)) { _done.Add(n); Plugin.Logger.LogInfo($"Repairs: repairing station {n}"); return true; }
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 3f;
                GameBridge.Notify($"This station needs Station Repair Kit {n}.");
            }
            return false;
        }
    }
}
