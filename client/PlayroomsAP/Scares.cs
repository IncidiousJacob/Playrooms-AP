using HarmonyLib;
using TwoPixels.Enemy;

namespace PlayroomsAP;

static class Scares
{
    public static void Jump(string id)
    {
        Plugin.CrumbOnce("jumpscare " + id);
        ApClient.Check("jump:" + id);
    }
}

[HarmonyPatch(typeof(EnemyJumpscare), nameof(EnemyJumpscare.PickVariant))]
static class JumpscareVariantPatch
{
    static void Postfix(JumpscareVariant __result)
    {
        if (__result == null) return;
        string type;
        try { type = __result.GetIl2CppType().Name; } catch { return; }
        switch (type)
        {
            case "NightGripScare": Scares.Jump("night_grip"); break;
            case "NightFallScare": Scares.Jump("night_fall"); break;
            case "NightBehindScare": Scares.Jump("night_behind"); break;
            default: Plugin.LogOnce("Unknown jumpscare variant " + type); break;
        }
    }
}

[HarmonyPatch(typeof(EnemyJumpscare), nameof(EnemyJumpscare.Play))]
static class JumpscarePlayPatch
{
    static void Prefix(EnemyJumpscare __instance)
    {
        string name;
        try { name = __instance.gameObject.name; } catch { return; }
        Plugin.Logger.LogInfo("Jumpscare played by " + name);
        if (name.StartsWith("WeepingPuppet")) Scares.Jump("weeping_puppet");
        else if (name.StartsWith("Susanne_HallMonitor")) Scares.Jump("susanne_hall_monitor");
        else if (name.StartsWith("Susanne_Office")) Scares.Jump("susanne_office");
    }
}
