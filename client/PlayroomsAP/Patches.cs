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

    [HarmonyPrefix, HarmonyPatch(typeof(SkillService), nameof(SkillService.UnlockSkill))]
    static bool Unlock(string skillId)
    {
        if (ItemHandler.Granting || !ApClient.Connected) return true;
        var st = SaveState.Current;
        int n = st.Get(st.SkillChecks, skillId) + 1;
        if (!SkillCosts.Levels.TryGetValue(skillId, out var costs) || n > costs.Length) return false;
        if (!ApClient.Locations.ContainsKey($"skill:{skillId}:{n}")) return false;
        int price = ApClient.Price(costs[n - 1]), had = GameBridge.Cash();
        if (!GameBridge.SpendCash(price)) { Plugin.Logger.LogInfo($"Can't afford {skillId}:{n} ({price} > {had})"); return false; }
        Plugin.Logger.LogInfo($"Bought {skillId}:{n} for {price} (balance {had} -> {GameBridge.Cash()})");
        st.Inc(st.SkillChecks, skillId);
        ApClient.Check($"skill:{skillId}:{n}");
        GameBridge.Skills?.NotifyIfSkillListChanged(null);
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SkillService), nameof(SkillService.GetSkillLevel))]
    static void Level(string skillId, ref int __result)
    {
        if (ItemHandler.Granting || ShowOwnedLevel || !ApClient.Connected) return;
        var st = SaveState.Current;
        __result = st.Get(st.SkillChecks, skillId);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SkillService), nameof(SkillService.CanAfford))]
    static bool CanAfford(string skillId, ref bool __result)
    {
        if (ItemHandler.Granting) { __result = true; return false; }
        if (!ApClient.Connected) return true;
        var st = SaveState.Current;
        int n = st.Get(st.SkillChecks, skillId) + 1;
        __result = SkillCosts.Levels.TryGetValue(skillId, out var c) && n <= c.Length && GameBridge.Cash() >= ApClient.Price(c[n - 1]);
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SkillService), nameof(SkillService.SpendCurrency))]
    static bool Spend(string currencyId, int amount, CurrencySink sink, ref bool __result)
    {
        if (ItemHandler.Granting) { __result = true; return false; }
        if (ApClient.Connected && sink == CurrencySink.Skill && !GameBridge.OwnSpend)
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
        if (ItemHandler.Granting || !ApClient.Connected || GameBridge.Skills == null) return;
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
        if (key.StartsWith("door_key_") || key.StartsWith("tool_")) return false;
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

    static EnemyService _service;

    static void Postfix(EnemyService __instance)
    {
        _service = __instance;
        if (!ItemHandler.ApplyingDeath) ApClient.SendDeath($"{ApClient.SlotName} got caught in the Playrooms.");
    }

    public static void Kill()
    {
        var m = (MethodInfo)TargetMethod();
        var svc = _service;
        if (m == null || svc == null) { Plugin.Logger.LogWarning("DeathLink: no EnemyService yet"); return; }
        var args = m.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue :
            p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
        ItemHandler.ApplyingDeath = true;
        try { m.Invoke(svc, args); }
        catch (Exception e) { Plugin.Logger.LogWarning("DeathLink kill failed: " + e.Message); }
        finally { ItemHandler.ApplyingDeath = false; }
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
        if (!FixtureCheck.TryBuy("vent:" + __instance.ventId, __instance.priceCents, "Ball Vent", __instance.IsUnlocked)) return true;
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(BallVent), nameof(BallVent.BuildHoverLabel))]
static class VentLabelPatch
{
    static void Postfix(BallVent __instance, ref string __result)
    {
        var l = FixtureCheck.Label("vent:" + __instance.ventId, __instance.priceCents, "Ball Vent");
        if (l != null) __result = l;
    }
}

[HarmonyPatch(typeof(TwoPixels.Display.DayTimeClock), nameof(TwoPixels.Display.DayTimeClock.Interact))]
static class ClockBuyPatch
{
    static bool Prefix(TwoPixels.Display.DayTimeClock __instance, ref bool __result)
    {
        if (!FixtureCheck.TryBuy("clock:" + __instance.clockId, __instance.priceCents, "Day Clock", __instance.IsUnlocked)) return true;
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(TwoPixels.Display.DayTimeClock), nameof(TwoPixels.Display.DayTimeClock.BuildHoverLabel))]
static class ClockLabelPatch
{
    static void Postfix(TwoPixels.Display.DayTimeClock __instance, ref string __result)
    {
        var l = FixtureCheck.Label("clock:" + __instance.clockId, __instance.priceCents, "Day Clock");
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
        if (__result || !ApClient.Connected || ItemHandler.Granting || (ApClient.SkillRoomGates && ApClient.CutGates.Count == 0)) return;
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
