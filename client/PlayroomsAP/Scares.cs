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

    const float NearbyRange = 30f;

    internal static bool Forcing;

    static bool Try(System.Func<bool> f) { try { return f(); } catch { return false; } }

    public static void Trap()
    {
        var room = GameBridge.Rooms?.PlayerRoom;
        var cam = UnityEngine.Camera.main;
        var here = cam != null ? cam.transform.position : UnityEngine.Vector3.zero;
        var tiers = new List<HorrorCue>[4] { new(), new(), new(), new() };
        int total = 0, inScene = 0, scripted = 0, ready = 0;
        foreach (var c in GameBridge.FindAll<HorrorCue>())
        {
            if (c == null) continue;
            total++;
            if (!c.gameObject.scene.IsValid()) continue;
            inScene++;
            if (Scripted.Contains(c.cueId)) { scripted++; continue; }
            RoomObject cueRoom = null;
            try { cueRoom = c.GetComponentInParent<RoomObject>(true); } catch { }
            bool fired = Try(() => c.HasFired);
            if (Try(() => c.CanFire)) ready++;
            if (room != null && cueRoom != null && cueRoom.Pointer == room.Pointer) tiers[fired ? 1 : 0].Add(c);
            else if (cam != null && (c.transform.position - here).sqrMagnitude <= NearbyRange * NearbyRange) tiers[fired ? 3 : 2].Add(c);
        }
        string roomName = room != null ? room.name : "no room";
        Plugin.Logger.LogInfo($"Scare Trap: in {roomName}, {total} cues found ({inScene} in the scene, {scripted} scripted, {ready} ready), " +
                              $"{tiers[0].Count} unseen / {tiers[1].Count} seen in this room, {tiers[2].Count} unseen / {tiers[3].Count} seen within {NearbyRange:0} m");
        List<HorrorCue> pool = null;
        foreach (var t in tiers) if (t.Count > 0) { pool = t; break; }
        if (pool == null)
        {
            Plugin.Logger.LogInfo($"Scare Trap: no scares in or near {roomName}");
            GameBridge.Notify("Scare Trap: something stirs... but nothing here can scare you.");
            return;
        }
        var readyOnes = pool.FindAll(c => Try(() => c.CanFire));
        var cue = (readyOnes.Count > 0 ? readyOnes : pool)[UnityEngine.Random.Range(0, (readyOnes.Count > 0 ? readyOnes : pool).Count)];
        bool before = Try(() => cue.HasFired);
        int scaresBefore = Try(() => HorrorDirector.Instance != null) ? HorrorDirector.Instance.ScaresToday : -1;
        Plugin.Logger.LogInfo($"Scare Trap: firing {cue.cueId} (can fire {Try(() => cue.CanFire)}, gate open {Try(() => cue.IsGateOpen)}, " +
                              $"suppressed {Try(() => HorrorCue.IsSuppressed)}, already fired {before})");
        Forcing = true;
        try { cue.Fire(true); }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Scare Trap: Fire failed: " + e.Message); }
        finally { Forcing = false; }
        bool after = Try(() => cue.HasFired);
        int scaresAfter = Try(() => HorrorDirector.Instance != null) ? HorrorDirector.Instance.ScaresToday : -1;
        if ((!before && after) || scaresAfter > scaresBefore)
        {
            Plugin.Logger.LogInfo($"Scare Trap: {cue.cueId} fired");
            return;
        }
        Plugin.Logger.LogInfo($"Scare Trap: the game held {cue.cueId} back, playing it directly");
        try
        {
            cue.PlayActions();
            cue.PlaySound();
            if (!before)
            {
                cue.HasFired = true;
                string stat = null;
                try { stat = cue.Statistic; } catch { }
                if (!string.IsNullOrEmpty(stat)) GameBridge.SetStatistic(stat, 1);
            }
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Scare Trap failed: " + e); }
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

[HarmonyPatch(typeof(HorrorCue), nameof(HorrorCue.Fire))]
static class HorrorCueFireLogPatch
{
    static readonly HashSet<string> Logged = new();

    static void Postfix(HorrorCue __instance)
    {
        try
        {
            string id = __instance.cueId;
            if (!Logged.Add(id)) return;
            string room = "no room";
            try { var r = __instance.GetComponentInParent<RoomObject>(true); if (r != null) room = r.RoomId; } catch { }
            string player = GameBridge.Rooms?.PlayerRoom?.RoomId ?? "no room";
            var p = __instance.transform.position;
            Plugin.Logger.LogInfo($"Horror cue {id} fired{(Scares.Forcing ? " by the Scare Trap" : "")}: cue room {room}, player room {player}, at ({p.x:0.0}, {p.y:0.0}, {p.z:0.0}), fired {__instance.HasFired}");
        }
        catch { }
    }
}

[HarmonyPatch(typeof(HorrorCue), nameof(HorrorCue.CanFire), MethodType.Getter)]
static class HorrorCueCanFirePatch
{
    static void Postfix(ref bool __result) { if (Scares.Forcing) __result = true; }
}

[HarmonyPatch(typeof(HorrorCue), nameof(HorrorCue.IsGateOpen), MethodType.Getter)]
static class HorrorCueGatePatch
{
    static void Postfix(ref bool __result) { if (Scares.Forcing) __result = true; }
}

[HarmonyPatch(typeof(HorrorCue), nameof(HorrorCue.GateAllows), MethodType.Getter)]
static class HorrorCueGateAllowsPatch
{
    static void Postfix(ref bool __result) { if (Scares.Forcing) __result = true; }
}

[HarmonyPatch(typeof(HorrorCue), nameof(HorrorCue.IsSuppressed), MethodType.Getter)]
static class HorrorCueSuppressedPatch
{
    static void Postfix(ref bool __result) { if (Scares.Forcing) __result = false; }
}

[HarmonyPatch(typeof(HorrorDirector), nameof(HorrorDirector.MayStage))]
static class HorrorDirectorMayStagePatch
{
    static void Postfix(ref bool __result) { if (Scares.Forcing) __result = true; }
}
