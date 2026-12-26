using HarmonyLib;
using TwoPixels.EasterEgg;
using UnityEngine;

namespace PlayroomsAP;

public static class Lexi
{
    public const string FindRef = "lexi:find", PetRef = "lexi:pet", FeedRef = "lexi:feed";
    const float FindDistance = 4f;

    static LexiCat _cat;
    static float _nextLook, _nextSearch;

    public static void Reset()
    {
        _cat = null;
        _nextSearch = 0f;
    }

    public static void Tick()
    {
        if (!ApClient.Connected || !GameBridge.InGame || Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.5f;
        if (!ApClient.Locations.ContainsKey(FindRef))
        {
            Plugin.LogOnce("Lexi: this seed has no Lexi locations (generated with an older apworld)");
            return;
        }
        if (ApClient.IsChecked(FindRef)) return;
        if (_cat == null || !_cat.isActiveAndEnabled)
        {
            if (Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + 10f;
            _cat = null;
            foreach (var c in GameBridge.FindAll<LexiCat>()) if (c != null && c.isActiveAndEnabled) { _cat = c; break; }
            if (_cat == null) return;
        }
        var cam = Camera.main;
        if (cam == null) return;
        if ((cam.transform.position - _cat.transform.position).sqrMagnitude > FindDistance * FindDistance) return;
        Plugin.Logger.LogInfo($"Lexi: found at {_cat.transform.position}");
        ApClient.Check(FindRef);
        GameBridge.Notify("You found Lexi the cat!");
    }

    [HarmonyPatch(typeof(LexiCat), nameof(LexiCat.Pet))]
    static class PetPatch
    {
        static void Postfix(bool __result)
        {
            try
            {
                if (!__result || !ApClient.Connected) return;
                Plugin.Logger.LogInfo("Lexi: petted");
                if (ApClient.Locations.ContainsKey(FindRef)) ApClient.Check(FindRef);
                if (ApClient.Locations.ContainsKey(PetRef) && !ApClient.IsChecked(PetRef))
                {
                    ApClient.Check(PetRef);
                    GameBridge.Notify("You petted Lexi the cat!");
                }
            }
            catch (System.Exception e) { Plugin.LogOnce("Lexi pet: " + e.Message); }
        }
    }
}
