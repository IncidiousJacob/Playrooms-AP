using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TwoPixels.Windows95;
using UnityEngine;

namespace PlayroomsAP;

public static class Ballie
{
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
                    if (ApClient.Items.TryGetValue(it.ItemId, out var r) && r == "ballie") { _received = true; break; }
            }
            catch { }
            return _received;
        }
    }

    static bool _received;
    static float _nextCheck;

    public static bool RequiredForGoal = true;

    public static bool InSeed => ApClient.Items != null && ApClient.Items.ContainsValue("ballie");

    public static bool Hidden => InSeed && !Received && ApSaves.OnMatchingSave;

    static readonly HashSet<IntPtr> _hidden = new();
    static float _next;
    static bool _logged;

    static readonly List<GameObject> _helpers = new();
    static float _nextSearch;

    public static void Reset() { _hidden.Clear(); _helpers.Clear(); _received = false; _nextCheck = 0; _logged = false; _next = 0; _nextSearch = 0; }

    public static void Tick()
    {
        if (!InSeed) return;
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.5f;
        try
        {
            bool hide = Hidden;
            if (!hide && _hidden.Count == 0) return;

            if (Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 10f;
                _helpers.Clear();
                foreach (var h in UnityEngine.Object.FindObjectsOfType<Win95Helper>(true)) _helpers.Add(h.gameObject);
                foreach (var h in UnityEngine.Object.FindObjectsOfType<Win95LockHelper>(true)) _helpers.Add(h.gameObject);
            }
            foreach (var go in _helpers) if (go != null) Set(go, hide);
            if (hide && !_logged) { _logged = true; Plugin.Logger.LogInfo("Ballie is hidden until his item arrives"); }
        }
        catch (Exception e) { Plugin.LogOnce("Ballie: " + e.Message); }
    }

    static void Set(GameObject go, bool hide)
    {
        if (hide)
        {
            if (!go.activeSelf) return;
            go.SetActive(false);
            _hidden.Add(go.Pointer);
        }
        else if (_hidden.Remove(go.Pointer))
        {
            go.SetActive(true);
            Plugin.Logger.LogInfo("Ballie is back");
        }
    }
}

[HarmonyPatch]
static class BalliePatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Win95Costumes), nameof(Win95Costumes.LockerAvailable))]
    static void Locker(ref bool __result)
    {
        if (__result && Ballie.Hidden) __result = false;
    }
}
