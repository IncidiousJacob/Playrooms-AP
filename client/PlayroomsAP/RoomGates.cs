using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TwoPixels.Interactables;

namespace PlayroomsAP;

public static class RoomGates
{
    static readonly Dictionary<string, string> _map = new();
    static readonly Dictionary<IntPtr, (string stat, string[] was, string[] now)> _changed = new();

    public static void Configure(Dictionary<string, string> map)
    {
        _map.Clear();
        if (map != null) foreach (var kv in map) _map[kv.Key] = kv.Value;
    }

    static bool On => _map.Count > 0 && ApClient.Connected;

    public static void Apply()
    {
        if (!On && _changed.Count == 0) return;
        foreach (var pi in GameBridge.FindAll<PurchaseInteractable>())
        {
            try
            {
                var rule = pi.Unlock;
                if (rule == null) continue;
                string stat = pi.RewardStatisticName;
                var more = pi.repeatRoomGates;
                var current = new List<string> { rule.fromRoomGate ?? "" };
                for (int i = 0; more != null && i < more.Count; i++) current.Add(more[i] ?? "");

                var was = current.ToArray();
                if (_changed.TryGetValue(pi.Pointer, out var old) && old.stat == stat && old.now.Length == was.Length)
                    for (int i = 0; i < was.Length; i++) if (was[i] == old.now[i]) was[i] = old.was[i];
                var now = was.Select(g => On && _map.TryGetValue(g, out var to) ? to : g).ToArray();
                if (now.SequenceEqual(was)) _changed.Remove(pi.Pointer); else _changed[pi.Pointer] = (stat, was, now);
                if (now.SequenceEqual(current)) continue;

                if (now[0] != current[0]) { rule.fromRoomGate = now[0]; rule.Invalidate(); }
                for (int i = 1; i < now.Length; i++) more[i - 1] = now[i];
                pi.RefreshPurchasedState();
                Plugin.Logger.LogInfo($"Shop: {stat} waits for {string.Join(", ", now)} (was {string.Join(", ", was)})");
            }
            catch (Exception e) { Plugin.LogOnce("Shop, room gates: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(TwoPixels.Balancing.UnlockHint), nameof(TwoPixels.Balancing.UnlockHint.Describe), new[] { typeof(string), typeof(bool) })]
    static class HintPatch
    {
        static void Prefix(ref string __0)
        {
            if (!On || string.IsNullOrEmpty(__0)) return;
            foreach (var kv in _map) if (kv.Value == __0) { __0 = kv.Key; return; }
        }
    }
}
