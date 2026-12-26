using HarmonyLib;
using TwoPixels.Player;
using UnityEngine;

namespace PlayroomsAP;

static class Slides
{
    static float _nextToast;

    static bool InPoolroom(Vector3 p) => p.x > -104f && p.x < -18f && p.z > -10f && p.z < 45f && p.y < 20f;

    static Component AsComponent(object track) =>
        (track as Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)?.TryCast<Component>();

    static bool Blocked(object trackObj)
    {
        var track = AsComponent(trackObj);
        if (track == null || !AreaLocks.IsLocked("poollock:centre")) return false;
        var p = track.transform.position;
        if (!InPoolroom(p)) return false;
        if (Time.unscaledTime >= _nextToast)
        {
            _nextToast = Time.unscaledTime + 3f;
            GameBridge.Notify("The slide is closed until the centre pool opens.");
            Plugin.Logger.LogInfo($"Slides: kept you off {track.name} at {p} (centre pool locked)");
        }
        return true;
    }

    [HarmonyPatch(typeof(SlideBehaviour), nameof(SlideBehaviour.TryEnter))]
    static class TryEnterPatch
    {
        static bool Prefix(object track)
        {
            try { return !Blocked(track); }
            catch (System.Exception e) { Plugin.LogOnce("Slides: " + e.Message); return true; }
        }
    }

    [HarmonyPatch(typeof(SlideBehaviour), nameof(SlideBehaviour.Enter))]
    static class EnterPatch
    {
        static bool Prefix(object track)
        {
            try
            {
                if (Blocked(track)) return false;
                var c = AsComponent(track);
                if (c != null) Plugin.Logger.LogInfo($"Slides: on {c.name} at {c.transform.position}");
                return true;
            }
            catch (System.Exception e) { Plugin.LogOnce("Slides: " + e.Message); return true; }
        }
    }
}
