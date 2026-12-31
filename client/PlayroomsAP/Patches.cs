using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TwoPixels.Ball;
using TwoPixels.Enemy;
using TwoPixels.Interactables;
using TwoPixels.Room;
using TwoPixels.Services.ProgressionReward;
using TwoPixels.Services.Skill;
using TwoPixels.Services.Statistic;
using TwoPixels.Services.Status;

namespace PlayroomsAP;

static class Once
{
    static readonly System.Collections.Generic.HashSet<string> Seen = new();
    public static void Hit(string name) { if (Seen.Add(name)) Plugin.Crumb("enter " + name); }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.AllInitialized))]
static class HookSkillsInit { static void Postfix(SkillService __instance) { Once.Hit(nameof(HookSkillsInit)); GameBridge.Skills = __instance; GameBridge.FillFromServices(); ApGui.Create(); } }

[HarmonyPatch(typeof(RoomService), nameof(RoomService.AllInitialized))]
static class HookRoomsInit { static void Postfix(RoomService __instance) { Once.Hit(nameof(HookRoomsInit)); GameBridge.Rooms = __instance; GameBridge.FillFromServices(); } }

[HarmonyPatch(typeof(ProgressionRewardService), nameof(ProgressionRewardService.AllInitialized))]
static class HookRewardsInit { static void Postfix(ProgressionRewardService __instance) { Once.Hit(nameof(HookRewardsInit)); GameBridge.Rewards = __instance; } }

[HarmonyPatch(typeof(StatusService), nameof(StatusService.AllInitialized))]
static class HookStatusInit { static void Postfix(StatusService __instance) { Once.Hit(nameof(HookStatusInit)); GameBridge.Status = __instance; } }

[HarmonyPatch(typeof(TwoPixels.DayTime.DayTimeService), nameof(TwoPixels.DayTime.DayTimeService.AllInitialized))]
static class HookDayTimeInit { static void Postfix(TwoPixels.DayTime.DayTimeService __instance) { Once.Hit(nameof(HookDayTimeInit)); GameBridge.DayTime = __instance; } }

[HarmonyPatch(typeof(RoomService), nameof(RoomService.Update))]
static class HookRoomsUpdate
{
    static void Postfix(RoomService __instance)
    {
        Once.Hit(nameof(HookRoomsUpdate));
        GameBridge.Rooms ??= __instance;
        if (GameBridge.Stats == null || GameBridge.Balls == null) GameBridge.FillFromServices();
        try { ApDriver.Tick(); } catch (System.Exception e) { Plugin.Logger.LogError(e); }
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.GetCurrencyBalance))]
static class HookSkillsSeen { static void Postfix(SkillService __instance) { Once.Hit(nameof(HookSkillsSeen)); GameBridge.Skills ??= __instance; } }

[HarmonyPatch(typeof(RoomService), nameof(RoomService.OnLoadGame))]
static class HookLoaded
{
    static void Postfix()
    {
        Once.Hit(nameof(HookLoaded));
        ApClient.RunOnMainThread(() =>
        {
            GameBridge.RebuildMaps();
            GameBridge.EnforceGameMode();
            if (ApClient.Connected) { ItemHandler.ResyncAfterLoad(); ItemHandler.ApplyPending(); }
        });
    }
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.CompletePurchase))]
static class PurchasePatch
{
    static bool Prefix(PurchaseInteractable __instance) => !ShopBuy.Handle(__instance, "CompletePurchase", out _);
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.TryPurchase))]
static class TryPurchasePatch
{
    static bool Prefix(PurchaseInteractable __instance, ref bool __result)
    {
        if (!ShopBuy.Handle(__instance, "TryPurchase", out var bought)) return true;
        __result = bought;
        return false;
    }
}

static class ShopBuy
{
    public static bool Handle(PurchaseInteractable item, string via, out bool bought)
    {
        bought = false;
        if (ItemHandler.Granting || !ApClient.Connected || item == null) return false;
        var stat = item.RewardStatisticName;
        var st = SaveState.Current;
        int n = st.Get(st.PurchaseChecks, stat) + 1;
        if (stat.StartsWith("door_key_") && !ApClient.Locations.ContainsKey("key:" + stat))
        {
            Toasts.Add("Key board", "Rooms open with their Access items from the multiworld");
            return true;
        }
        string gameRef = stat.StartsWith("door_key_") ? "key:" + stat : $"shop:{stat}:{n}";
        if (!ApClient.Locations.ContainsKey(gameRef))
        {
            Plugin.LogOnce($"{via}: {stat} copy {n} is not a check, vanilla purchase");
            return false;
        }
        int price = item.CurrentPrice;
        if (!GameBridge.SpendCash(price)) { Plugin.Logger.LogInfo($"{via}: can't afford {gameRef} ({price})"); return true; }
        st.Inc(st.PurchaseChecks, stat);
        Plugin.Logger.LogInfo($"{via}: bought {gameRef} for {price}");
        ApClient.Check(gameRef);
        try { item.RefreshPurchasedState(); } catch (System.Exception e) { Plugin.LogOnce("RefreshPurchasedState: " + e.Message); }
        bought = true;
        return true;
    }
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.PurchasedCount), MethodType.Getter)]
static class PurchasedCountPatch
{
    static void Postfix(PurchaseInteractable __instance, ref int __result)
    {
        if (!ApClient.Connected) return;
        var st = SaveState.Current;
        var stat = __instance.RewardStatisticName;
        __result = ItemHandler.Granting
            ? Math.Max(0, st.Get(st.Received, "tool:" + stat) - 1)
            : st.Get(st.PurchaseChecks, stat);
    }
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.CurrentPrice), MethodType.Getter)]
static class PricePatch
{
    static void Postfix(ref int __result)
    {
        if (ApClient.Connected && !ItemHandler.Granting) __result = ApClient.Price(__result);
    }
}

[HarmonyPatch]
static class SkillPatches
{
    public static bool ShowOwnedLevel;

    public static bool VanillaBuy;

    [HarmonyPrefix, HarmonyPatch(typeof(SkillService), nameof(SkillService.UnlockSkill))]
    static bool Unlock(string skillId)
    {
        if (ItemHandler.Granting || !ApClient.Connected) return true;
        if (ApClient.IsVanillaSkill(skillId)) { VanillaBuy = true; Plugin.Logger.LogInfo($"Vanilla purchase of {skillId}"); return true; }
        var st = SaveState.Current;
        int n = st.Get(st.SkillChecks, skillId) + 1;
        if (!SkillCosts.Levels.TryGetValue(skillId, out var costs) || n > costs.Length) { GameBridge.RefreshSkillWindows(); return false; }
        if (!ApClient.Locations.ContainsKey($"skill:{skillId}:{n}")) { GameBridge.RefreshSkillWindows(); return false; }
        int price = ApClient.Price(costs[n - 1]), had = GameBridge.Cash();
        if (had < price) { Plugin.Logger.LogInfo($"Can't afford {skillId}:{n} ({price} > {had})"); GameBridge.RefreshSkillWindows(); return false; }
        st.Inc(st.SkillChecks, skillId);
        if (!GameBridge.SpendCash(price))
        {
            st.SkillChecks[skillId] = n - 1; SaveState.Save();
            Plugin.Logger.LogInfo($"Can't afford {skillId}:{n} ({price} > {had})");
            GameBridge.RefreshSkillWindows();
            return false;
        }
        Plugin.Logger.LogInfo($"Bought {skillId}:{n} for {price} (balance {had} -> {GameBridge.Cash()})");
        ApClient.Check($"skill:{skillId}:{n}");
        try { var sk = GameBridge.Skills; if (sk != null && sk.Skills.ContainsKey(skillId)) sk.NotifyIfSkillListChanged(sk.Skills[skillId]); }
        catch (Exception e) { Plugin.LogOnce("NotifyIfSkillListChanged: " + e.Message); }
        GameBridge.RefreshSkillWindows();
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SkillService), nameof(SkillService.UnlockSkill))]
    static void UnlockDone() => VanillaBuy = false;

    [HarmonyPostfix, HarmonyPatch(typeof(SkillService), nameof(SkillService.GetSkillLevel))]
    static void Level(string skillId, ref int __result)
    {
        if (ItemHandler.Granting || ShowOwnedLevel || !ApClient.Connected || ApClient.IsVanillaSkill(skillId)) return;
        var st = SaveState.Current;
        __result = st.Get(st.SkillChecks, skillId);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SkillService), nameof(SkillService.CanAfford))]
    static bool CanAfford(string skillId, ref bool __result)
    {
        if (ItemHandler.Granting) { __result = true; return false; }
        if (!ApClient.Connected || ApClient.IsVanillaSkill(skillId)) return true;
        var st = SaveState.Current;
        int n = st.Get(st.SkillChecks, skillId) + 1;
        __result = SkillCosts.Levels.TryGetValue(skillId, out var c) && n <= c.Length && GameBridge.Cash() >= ApClient.Price(c[n - 1]);
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SkillService), nameof(SkillService.SpendCurrency))]
    static bool Spend(string currencyId, int amount, CurrencySink sink, ref bool __result)
    {
        if (ItemHandler.Granting) { __result = true; return false; }
        if (ApClient.Connected && sink == CurrencySink.Skill && !GameBridge.OwnSpend && !VanillaBuy)
        {
            Plugin.Logger.LogInfo($"Refused the game's own skill charge of {amount}");
            __result = false;
            return false;
        }
        Plugin.Logger.LogInfo($"Spend {amount} ({sink}){(GameBridge.OwnSpend ? " [mod]" : "")}, balance {GameBridge.Cash()}");
        return true;
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.CanUnlock))]
static class CanUnlockUsesChecks
{
    static void Prefix(string skillId, out int __state)
    {
        __state = -1;
        if (ItemHandler.Granting || !ApClient.Connected || GameBridge.Skills == null || ApClient.IsVanillaSkill(skillId)) return;
        try
        {
            var levels = GameBridge.Skills.SaveData.SkillLevels;
            int real = levels.ContainsKey(skillId) ? levels[skillId] : 0;
            int checks = SaveState.Current.Get(SaveState.Current.SkillChecks, skillId);
            if (real == checks) return;
            __state = real;
            levels[skillId] = checks;
        }
        catch { __state = -1; }
    }

    static void Postfix(string skillId, int __state)
    {
        if (__state < 0) return;
        try { GameBridge.Skills.SaveData.SkillLevels[skillId] = __state; } catch { }
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.CanUnlock))]
static class GrantCanUnlock { static bool Prefix(ref bool __result) { if (!ItemHandler.Granting) return true; __result = true; return false; } }

[HarmonyPatch(typeof(SkillService), nameof(SkillService.ArePrerequisitesMet))]
static class GrantPrereqs { static bool Prefix(ref bool __result) { if (!ItemHandler.Granting) return true; __result = true; return false; } }

[HarmonyPatch(typeof(SkillService), nameof(SkillService.IsSkillChainMet))]
static class GrantChain { static bool Prefix(ref bool __result) { if (!ItemHandler.Granting) return true; __result = true; return false; } }

[HarmonyPatch(typeof(SkillService), nameof(SkillService.IsCategoryUnlocked))]
static class GrantCategory { static bool Prefix(ref bool __result) { if (!ItemHandler.Granting) return true; __result = true; return false; } }

[HarmonyPatch(typeof(SkillService), nameof(SkillService.GetLockingRoomGate))]
static class GrantRoomGate { static bool Prefix(ref string __result) { if (!ItemHandler.Granting) return true; __result = null; return false; } }

[HarmonyPatch]
static class StatisticPatches
{
    static IEnumerable<MethodBase> TargetMethods() =>
        typeof(StatisticService).GetMethods()
            .Where(m => (m.Name == "IncreaseStatistic" || m.Name == "SetStatistic") && m.GetParameters()[0].ParameterType == typeof(string));

    static bool Prefix(MethodBase __originalMethod, object[] __args)
    {
        var key = __args[0] as string;
        if (string.IsNullOrEmpty(key)) return true;
        if (StatisticLog.Enabled) Plugin.Logger.LogDebug($"{__originalMethod.Name} {key}");
        if (ItemHandler.Granting || !ApClient.Connected) return true;

        if (GameBridge.StatToLocation.TryGetValue(key, out var loc))
        {
            ApClient.Check(loc);

            return !(loc.StartsWith("vent:") || loc.StartsWith("clock:"));
        }
        if (key.StartsWith("door_key_")) return Christmas.On;
        if (key.StartsWith("tool_")) return false;
        return true;
    }
}

static class StatisticLog { public static bool Enabled = true; }

[HarmonyPatch(typeof(ProgressionRewardService), nameof(ProgressionRewardService.AreConditionsMet))]
static class RewardPatch
{
    static void Postfix(ProgressionRewardTemplate reward, ref bool __result)
    {
        if (!ApClient.Connected || reward == null) return;
        __result = SaveState.Current.Rewards.Contains(reward.name);
    }
}

[HarmonyPatch]
static class DeathPatches
{
    static MethodBase TargetMethod() => AccessTools.Method(typeof(EnemyService), "TriggerDeathFlow");

    static void Postfix(string killer, bool __result)
    {
        if (GameBridge.IsCozy) return;
        try { if (Multiplayer.OnCaught(killer, __result)) return; }
        catch (Exception e) { Plugin.Logger.LogError("Multiplayer death: " + e); }
        ApClient.SendDeath($"{ApClient.SlotName} got caught in the Playrooms.");
    }
}

static class FixtureCheck
{
    public static bool TryBuy(string gameRef, int vanillaPrice, string what, bool unlocked)
    {
        if (!ApClient.Connected || ItemHandler.Granting || !ApClient.Locations.ContainsKey(gameRef)) return false;
        if (ApClient.IsChecked(gameRef))
        {
            if (unlocked) return false;

            Toasts.Add(what, "Check sent. It turns on when you receive its item.");
            return true;
        }
        int price = ApClient.Price(vanillaPrice), had = GameBridge.Cash();
        if (had < price)
        {
            Toasts.Add("Not enough money", $"{what} check costs {Money(price)}");
            return true;
        }
        if (!GameBridge.SpendCash(price)) return true;
        Plugin.Logger.LogInfo($"Bought {gameRef} for {price} (balance {had} -> {GameBridge.Cash()})");
        ApClient.Check(gameRef);
        return true;
    }

    public static string Label(string gameRef, int vanillaPrice, string what) =>
        ApClient.Connected && ApClient.Locations.ContainsKey(gameRef) && !ApClient.IsChecked(gameRef)
            ? $"Buy {what} check ({Money(ApClient.Price(vanillaPrice))})" : null;

    public static string Money(int cents) => (cents / 100.0).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + " €";
}

[HarmonyPatch(typeof(BallVent), nameof(BallVent.Interact))]
static class VentBuyPatch
{
    static bool Prefix(BallVent __instance, ref bool __result)
    {
        if (!FixtureCheck.TryBuy("vent:" + __instance.ventId, Christmas.On ? __instance.Price : __instance.priceCents, "Ball Vent", __instance.IsUnlocked)) return true;
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(BallVent), nameof(BallVent.BuildHoverLabel))]
static class VentLabelPatch
{
    static void Postfix(BallVent __instance, ref string __result)
    {
        var l = FixtureCheck.Label("vent:" + __instance.ventId, Christmas.On ? __instance.Price : __instance.priceCents, "Ball Vent");
        if (l != null) __result = l;
    }
}

[HarmonyPatch(typeof(TwoPixels.Display.DayTimeClock), nameof(TwoPixels.Display.DayTimeClock.Interact))]
static class ClockBuyPatch
{
    static bool Prefix(TwoPixels.Display.DayTimeClock __instance, ref bool __result)
    {
        if (!FixtureCheck.TryBuy("clock:" + __instance.clockId, Christmas.On ? __instance.Price : __instance.priceCents, "Day Clock", __instance.IsUnlocked)) return true;
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(TwoPixels.Display.DayTimeClock), nameof(TwoPixels.Display.DayTimeClock.BuildHoverLabel))]
static class ClockLabelPatch
{
    static void Postfix(TwoPixels.Display.DayTimeClock __instance, ref string __result)
    {
        var l = FixtureCheck.Label("clock:" + __instance.clockId, Christmas.On ? __instance.Price : __instance.priceCents, "Day Clock");
        if (l != null) __result = l;
    }
}

static class CutGate
{
    public static bool Active(string gate) => !Bypass && ApClient.Connected && !string.IsNullOrEmpty(gate) && ApClient.CutGates.Contains(gate);
    [ThreadStatic] public static bool SkillGateLifted;

    public static bool SkillGateOff(string gate) => !Bypass && ApClient.Connected && !string.IsNullOrEmpty(gate)
        && (!ApClient.SkillRoomGates || ApClient.CutGates.Contains(gate));
    [ThreadStatic] public static bool Bypass;

    public static readonly System.Collections.Generic.Dictionary<IntPtr, string> Original = new();

    public static bool Lifted(PurchaseInteractable pi)
    {
        if (pi == null || !ApClient.Connected) return false;
        if (Original.TryGetValue(pi.Pointer, out var g)) return Active(g);
        try { return Active(pi.Unlock?.fromRoomGate); } catch { return false; }
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.GetLockingRoomGate))]
static class SkillCutGatePatch
{
    static void Postfix(ref string __result)
    {
        if (CutGate.SkillGateOff(__result)) { __result = null; CutGate.SkillGateLifted = true; }
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.GetRoomGate))]
static class SkillRoomGatePatch
{
    static void Postfix(ref string __result)
    {
        if (CutGate.SkillGateOff(__result)) { __result = null; CutGate.SkillGateLifted = true; }
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.CanUnlock))]
static class CanUnlockCutGateFallback
{
    [HarmonyPriority(Priority.First)]
    static void Prefix() => CutGate.SkillGateLifted = false;

    [HarmonyPriority(Priority.Last)]
    static void Postfix(SkillService __instance, string skillId, ref bool __result)
    {
        if (__result || !ApClient.Connected || ItemHandler.Granting || ApClient.IsVanillaSkill(skillId) || (ApClient.SkillRoomGates && ApClient.CutGates.Count == 0)) return;
        try
        {
            if (!__instance.Skills.ContainsKey(skillId)) return;
            var def = __instance.Skills[skillId];
            var st = SaveState.Current;
            int checks = st.Get(st.SkillChecks, skillId);
            if (checks >= def.MaxLevel) return;
            string gate;
            bool was = CutGate.Bypass; CutGate.Bypass = true;
            try { gate = SkillService.GetRoomGate(def, checks); } finally { CutGate.Bypass = was; }
            bool cut = !string.IsNullOrEmpty(gate) && (!ApClient.SkillRoomGates || ApClient.CutGates.Contains(gate));
            bool prereq = __instance.ArePrerequisitesMet(def), chain = __instance.IsSkillChainMet(def);
            bool cat = def.Category == null || __instance.IsCategoryUnlocked(def.Category);
            if ((!cut && !CutGate.SkillGateLifted) || !prereq || !chain || !cat)
            {
                Plugin.LogOnce($"{skillId}: buy button locked (check {checks + 1}/{def.MaxLevel}, room '{gate}' lifted={cut || CutGate.SkillGateLifted}, " +
                               $"prerequisites={prereq}, chain={chain}, tool/category unlocked={cat}, owned level={GameBridge.OwnedSkillLevel(skillId)})");
                return;
            }
            __result = true;
            Plugin.LogOnce($"{skillId}: buyable without room {gate}");
        }
        catch (Exception e) { Plugin.LogOnce("CanUnlock fallback: " + e.Message); }
    }
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.CurrentRoomGate), MethodType.Getter)]
static class ShopCutGatePatch
{
    static void Postfix(ref string __result)
    {
        if (CutGate.Active(__result)) __result = null;
    }
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.IsWaitingForRoom), MethodType.Getter)]
static class ShopCutWaitingPatch
{
    static void Postfix(PurchaseInteractable __instance, ref bool __result)
    {
        if (__result && CutGate.Lifted(__instance)) __result = false;
    }
}

[HarmonyPatch(typeof(PurchaseInteractable), nameof(PurchaseInteractable.IsAvailable), MethodType.Getter)]
static class ShopCutAvailablePatch
{
    static void Postfix(PurchaseInteractable __instance, ref bool __result)
    {
        if (__result || !CutGate.Lifted(__instance)) return;
        var stat = __instance.RewardStatisticName;
        var st = SaveState.Current;
        var gameRef = $"shop:{stat}:{st.Get(st.PurchaseChecks, stat) + 1}";
        if (ApClient.Locations.ContainsKey(gameRef) && !ApClient.IsChecked(gameRef)) __result = true;
    }
}

static class SkillButton
{
    public static bool? CanBuyCheck(TwoPixels.Windows95.Windows95SkillsWindow w, out string skillId, out int price)
    {
        skillId = null; price = 0;
        if (!ApClient.Connected || ItemHandler.Granting || GameBridge.Skills == null) return null;
        var def = w._selectedSkill;
        if (def == null || !w._canPurchase) return null;
        skillId = def.SkillId;
        if (ApClient.IsVanillaSkill(skillId) || !SkillCosts.Levels.TryGetValue(skillId, out var costs)) return null;
        var st = SaveState.Current;
        int n = st.Get(st.SkillChecks, skillId) + 1;
        if (n > costs.Length || !ApClient.Locations.ContainsKey($"skill:{skillId}:{n}")) return false;
        price = ApClient.Price(costs[n - 1]);
        bool unlocked;
        try { unlocked = GameBridge.Skills.CanUnlock(skillId); } catch { unlocked = true; }
        return unlocked && GameBridge.Cash() >= price;
    }
}

[HarmonyPatch(typeof(TwoPixels.Windows95.Windows95SkillsWindow), nameof(TwoPixels.Windows95.Windows95SkillsWindow.SetUpgrade))]
static class SkillButtonState
{
    static void Prefix(TwoPixels.Windows95.Windows95SkillsWindow __instance, ref bool enabled)
    {
        try
        {
            var want = SkillButton.CanBuyCheck(__instance, out var id, out _);
            if (want == null || want.Value == enabled) return;
            Plugin.LogOnce($"skills.exe: {id} button {(enabled ? "on" : "off")} by the game, {(want.Value ? "on" : "off")} by the mod " +
                           $"(checks {SaveState.Current.Get(SaveState.Current.SkillChecks, id)}, owned level {GameBridge.OwnedSkillLevel(id)})");
            enabled = want.Value;
        }
        catch (Exception e) { Plugin.LogOnce("SetUpgrade: " + e.Message); }
    }
}

[HarmonyPatch(typeof(TwoPixels.Windows95.Windows95SkillsWindow), nameof(TwoPixels.Windows95.Windows95SkillsWindow.OnUpgradeClicked))]
static class SkillButtonClick
{
    static bool Prefix(TwoPixels.Windows95.Windows95SkillsWindow __instance)
    {
        try
        {
            var can = SkillButton.CanBuyCheck(__instance, out var id, out _);
            if (can == null) return true;
            if (can.Value) GameBridge.Skills.UnlockSkill(id);
            GameBridge.RefreshSkillWindows();
            return false;
        }
        catch (Exception e) { Plugin.LogOnce("OnUpgradeClicked: " + e.Message); return true; }
    }
}

[HarmonyPatch(typeof(TwoPixels.Windows95.Windows95SkillsWindow), nameof(TwoPixels.Windows95.Windows95SkillsWindow.OnSkillChanged))]
static class SkillWindowShowsChecks
{
    static void Prefix(TwoPixels.Services.Skill.SkillDefinition skill, ref int level)
    {
        try
        {
            if (!ApClient.Connected) return;
            var id = skill?.SkillId;
            if (id == null || ApClient.IsVanillaSkill(id) || !SkillCosts.Levels.ContainsKey(id)) return;
            level = SaveState.Current.Get(SaveState.Current.SkillChecks, id);
        }
        catch (Exception e) { Plugin.LogOnce("Skill window: " + e.Message); }
    }
}

[HarmonyPatch]
static class CozyDeathPatches
{
    const float ComputerGrace = 5f, SlamWindow = 30f;
    static int _sentForDay = int.MinValue;
    static float _teleportAt = -1f, _slamAt = -100f, _computerAt = -100f;
    static bool _pending;

    static IEnumerable<MethodBase> TargetMethods()
    {
        var t = typeof(TwoPixels.Helper.PlayerTeleport);
        foreach (var name in new[] { "Move", "MoveTo" })
        {
            var m = AccessTools.Method(t, name);
            if (m != null) yield return m;
        }
    }

    static void Postfix(MethodBase __originalMethod)
    {
        try
        {
            if (!GameBridge.IsCozy || ApClient.DeathLink == null || !ApSaves.OnMatchingSave) return;
            var d = GameBridge.DayTime;
            if (d == null) return;
            var phase = d.CurrentDayTime;
            Plugin.Logger.LogInfo($"Cozy teleport ({__originalMethod.Name}) during {phase}{(d.IsTransitioning ? " (transitioning)" : "")}, day {d.CurrentDay}, " +
                                  $"slam {UnityEngine.Time.unscaledTime - _slamAt:0.0}s ago, computer {UnityEngine.Time.unscaledTime - _computerAt:0.0}s ago");
            if (phase != TwoPixels.DayTime.DayTimeType.Night || _sentForDay == d.CurrentDay) return;
            _pending = true;
            _teleportAt = UnityEngine.Time.unscaledTime;
        }
        catch (Exception e) { Plugin.LogOnce("Cozy DeathLink: " + e.Message); }
    }

    public static void Slammed(string by)
    {
        _slamAt = UnityEngine.Time.unscaledTime;
        Plugin.Logger.LogInfo($"Cozy DeathLink: office door slammed ({by})");
    }

    public static void ComputerUsed()
    {
        _computerAt = UnityEngine.Time.unscaledTime;
    }

    public static void Tick()
    {
        if (!_pending || UnityEngine.Time.unscaledTime - _teleportAt < ComputerGrace) return;
        _pending = false;
        try
        {
            bool computer = _computerAt >= _teleportAt - 1f || TwoPixels.Windows95.Windows95Terminal.AnyOpen;
            bool slam = _slamAt >= _teleportAt - SlamWindow;
            var d = GameBridge.DayTime;
            if (computer || !slam || d == null || _sentForDay == d.CurrentDay)
            {
                Plugin.Logger.LogInfo($"Cozy DeathLink: not sent (computer {computer}, slam {slam})");
                return;
            }
            _sentForDay = d.CurrentDay;
            ApClient.SendDeath($"{ApClient.SlotName} got locked out of the office.");
            Plugin.Logger.LogInfo("DeathLink sent: locked out in cozy mode");
        }
        catch (Exception e) { Plugin.LogOnce("Cozy DeathLink: " + e.Message); }
    }

    [HarmonyPatch(typeof(TwoPixels.Enemy.SusanneHallMonitor), "SlamOfficeDoor")]
    static class HallMonitorSlam
    {
        static void Postfix() { if (GameBridge.IsCozy) Slammed("hall monitor"); }
    }

    [HarmonyPatch(typeof(TwoPixels.Enemy.SusanneOffice), "SlamFromCorridor")]
    static class OfficeSlam
    {
        static void Postfix(bool __result) { if (__result && GameBridge.IsCozy) Slammed("office"); }
    }

    [HarmonyPatch(typeof(TwoPixels.Windows95.Windows95Terminal), "Open")]
    static class TerminalOpen
    {
        static void Prefix() => ComputerUsed();
    }
}

[HarmonyPatch(typeof(TwoPixels.Room.RoomService), "OnAutoSave")]
static class AutoSavePatch
{
    static void Postfix()
    {
        try { ItemHandler.OnGameSaved(); }
        catch (Exception e) { Plugin.LogOnce("Autosave hook: " + e.Message); }
    }
}

[HarmonyPatch(typeof(EnemyService), "OnGameOverDismissed")]
static class GameOverDismissedPatch
{
    static void Prefix()
    {
        try { Multiplayer.BeforeRestore(); }
        catch (Exception e) { Plugin.Logger.LogError("Multiplayer, before going back to the save: " + e); }
    }

    static void Postfix()
    {
        Retry = -1f;
        _tries = 0;
        try { ItemHandler.OnDeathReload(); }
        catch (Exception e) { Plugin.LogOnce("Game over hook: " + e.Message); }
    }

    internal static float Retry = -1f;
    static int _tries;
    static EnemyService _who;

    static Exception Finalizer(EnemyService __instance, Exception __exception)
    {
        if (__exception == null) return null;
        if (++_tries > 8)
        {
            _tries = 0;
            Plugin.Logger.LogError("Going back to the last save failed for good: " + __exception);
            GameBridge.Notify("Your save couldn't be loaded. Go to the menu and open it again.");
            return null;
        }
        Plugin.Logger.LogWarning($"Going back to the last save failed, trying again ({_tries}): {__exception.Message.Split('\n')[0]}");
        _who = __instance;
        Retry = UnityEngine.Time.unscaledTime + 0.5f;
        return null;
    }

    internal static void Tick()
    {
        if (Retry < 0f || UnityEngine.Time.unscaledTime < Retry) return;
        Retry = -1f;
        if (_who != null) _who.OnGameOverDismissed();
    }
}
