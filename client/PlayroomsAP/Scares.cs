using System.Collections.Generic;
using HarmonyLib;
using TwoPixels.EasterEgg;
using TwoPixels.Room;
using TwoPixels.Enemy;

namespace PlayroomsAP;

static class Scares
{
    static readonly HashSet<string> Scripted = new()
    {
        "painting_look_away", "backroom_rolling_ball", "playroom_front_door_rattle", "waitingarea_door_close",
        "waitingarea_chair_barricade", "roaming_lamp_flicker",
    };

    public static void Trap()
    {
        var room = GameBridge.Rooms?.PlayerRoom;
        var unseen = new List<HorrorCue>();
        var seen = new List<HorrorCue>();
        foreach (var c in GameBridge.FindAll<HorrorCue>())
        {
            if (c == null || Scripted.Contains(c.cueId)) continue;
            RoomObject cueRoom = null;
            try { cueRoom = c.GetComponentInParent<RoomObject>(true); } catch { }
            if (room == null || cueRoom == null || cueRoom.Pointer != room.Pointer) continue;
            (c.HasFired ? seen : unseen).Add(c);
        }
        var pool = unseen.Count > 0 ? unseen : seen;
        string roomName = room != null ? room.name : "no room";
        if (pool.Count == 0)
        {
            Plugin.Logger.LogInfo($"Scare Trap: no scares in {roomName}");
            GameBridge.Notify("Scare Trap: something stirs... but nothing here can scare you.");
            return;
        }
        var cue = pool[UnityEngine.Random.Range(0, pool.Count)];
        Plugin.Logger.LogInfo($"Scare Trap: firing {cue.cueId} in {roomName} ({unseen.Count} unseen, {seen.Count} seen here)");
        try { cue.Fire(true); }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Scare Trap failed: " + e.Message); }
    }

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
