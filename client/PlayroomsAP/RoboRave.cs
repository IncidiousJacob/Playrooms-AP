using HarmonyLib;
using TwoPixels.Ball;

namespace PlayroomsAP;

public static class RoboRave
{
    public const string Ref = "event:robo_rave";
    const int RaveStage = 2;

    static bool Photosensitive;

    static bool Blocked => ApSaves.OnMatchingSave ? Photosensitive : ApSaves.OnApSlot;

    public static void Configure(bool on)
    {
        Photosensitive = on;
        if (on) Plugin.Logger.LogInfo("Photosensitive Mode: the robot party is off");
    }

    public static void Poll()
    {
        if (!ApClient.Locations.ContainsKey(Ref) || ApClient.IsChecked(Ref)) return;
        if (GameBridge.GetStatistic(RobotParty.StageStatistic) >= RaveStage) ApClient.Check(Ref);
    }

    [HarmonyPatch(typeof(RobotParty), nameof(RobotParty.Gather))]
    static class GatherPatch
    {
        static bool Prefix(ref bool __result)
        {
            if (!Blocked) return true;
            __result = false;
            return false;
        }

        static void Postfix(bool __result)
        {
            if (__result) Plugin.Logger.LogInfo($"Robo Rave: the robots have gathered (stage {GameBridge.GetStatistic(RobotParty.StageStatistic)})");
        }
    }

    [HarmonyPatch(typeof(RobotDisco), nameof(RobotDisco.Begin))]
    static class BeginPatch
    {
        static void Postfix()
        {
            try
            {
                Plugin.Logger.LogInfo("Robo Rave: the disco has started");
                if (ApClient.Locations.ContainsKey(Ref)) ApClient.Check(Ref);
            }
            catch (System.Exception e) { Plugin.LogOnce("Robo Rave: " + e.Message); }
        }
    }
}
