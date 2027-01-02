using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using TwoPixels.Ball;
using TwoPixels.BackroomCleaner;
using TwoPixels.Collectables;
using TwoPixels.Display;
using TwoPixels.Interactables;
using TwoPixels.Room;
using TwoPixels.Services.ProgressionReward;
using TwoPixels.Services.Skill;
using TwoPixels.Services.Statistic;
using TwoPixels.Services.Status;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlayroomsAP;

public static class GameBridge
{
    public const string Currency = "balls";

    public static StatisticService Stats;
    public static SkillService Skills;
    public static RoomService Rooms;
    public static ProgressionRewardService Rewards;
    public static StatusService Status;
    public static TwoPixels.DayTime.DayTimeService DayTime;
    public static BallService Balls;

    public static void FillFromServices()
    {
        try
        {
            if (Stats == null && Skills != null) Stats = Skills._statisticService;
            if (Balls == null && Rooms != null) Balls = Rooms._ballService;
            if (Stats != null) Plugin.CrumbOnce("stats service found");
            if (Balls != null) Plugin.CrumbOnce("ball service found");
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("FillFromServices: " + e.Message); }
    }

    public static bool InGame => Stats != null && Skills != null && Rooms != null;

    public static readonly Dictionary<string, string> StatToLocation = new();

    public static readonly Dictionary<string, string> UnlockStatById = new();

    static int _lastMapped = -1;
    public static void RebuildMaps()
    {
        foreach (var o in FindAll<BallPit>())
            if (!string.IsNullOrEmpty(o.CompletionStatistic))
                StatToLocation[o.CompletionStatistic] = "pit:" + o.BallPitId;
        foreach (var o in FindAll<BallVent>())
        {
            var stat = o.UnlockStatistic;
            if (string.IsNullOrEmpty(stat)) continue;
            StatToLocation[stat] = "vent:" + o.ventId;
            UnlockStatById[o.ventId] = stat;
        }
        foreach (var o in FindAll<DayTimeClock>())
        {
            var stat = o.UnlockStatistic;
            if (string.IsNullOrEmpty(stat)) continue;
            StatToLocation[stat] = "clock:" + o.clockId;
            UnlockStatById[o.clockId] = stat;
        }
        RoomGates.Apply();
        if (ApClient.Connected) LiftCutGates();
        foreach (var o in FindAll<CollectableInteractable>())
        {
            var def = o.Definition;
            if (def != null && !string.IsNullOrEmpty(def.Statistic))
            {
                StatToLocation[def.Statistic] = "find:" + def.CollectableId;
                Plugin.CrumbOnce($"find {def.CollectableId} <- stat {def.Statistic}");
            }
        }
        if (StatToLocation.Count != _lastMapped) { _lastMapped = StatToLocation.Count; Plugin.Logger.LogInfo($"Mapped {StatToLocation.Count} location statistics"); }
    }

    static void LiftCutGates()
    {
        if (ApClient.CutGates.Count == 0) return;
        foreach (var pi in FindAll<PurchaseInteractable>())
        {
            try
            {
                var rule = pi.Unlock;
                if (rule == null || !ApClient.CutGates.Contains(rule.fromRoomGate ?? "")) continue;
                CutGate.Original[pi.Pointer] = rule.fromRoomGate;
                Plugin.Logger.LogInfo($"{pi.RewardStatisticName} no longer waits for cut room {rule.fromRoomGate}");
                rule.fromRoomGate = "";
                rule.Invalidate();
                pi.RefreshPurchasedState();
            }
            catch (System.Exception e) { Plugin.CrumbOnce("cut gates: " + e.Message); }
        }
    }

    public static void RefreshDoors()
    {
        if (Stats == null) return;
        foreach (var d in FindAll<TwoPixels.Interactables.DoorInteractable>())
        {
            try
            {
                var stat = d.UnlockStatisticName;
                if (string.IsNullOrEmpty(stat)) continue;
                d.OnStatisticUpdated(stat, GetStatistic(stat));
                d.RefreshLockedObstacle();
            }
            catch (System.Exception e) { Plugin.CrumbOnce("door refresh: " + e.Message); }
        }
    }

    public static List<T> FindAll<T>() where T : Object
    {
        var list = new List<T>();
        foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<T>()))
        {
            var t = o.TryCast<T>();
            if (t != null && t.hideFlags == HideFlags.None) list.Add(t);
        }
        return list;
    }

    public static int GetStatistic(string name)
    {
        var d = Stats?.Statistics;
        return d != null && d.ContainsKey(name) ? d[name] : 0;
    }

    public static void SetStatistic(string name, int value)
    {
        if (Stats == null) return;
        if (GetStatistic(name) != value) Stats.SetStatistic(name, value);
    }

    public static int Cash() => Skills?.GetCurrencyBalance(Currency) ?? 0;
    public static bool OwnSpend;
    public static bool SpendCash(int amount)
    {
        bool ok;
        OwnSpend = true;
        try { ok = Skills != null && Skills.SpendCurrency(Currency, amount, CurrencySink.Skill); }
        finally { OwnSpend = false; }
        if (ok) RefreshCashHud();
        return ok;
    }

    public static void GrantCash(int amount)
    {
        if (Skills == null) return;
        Skills.GrantCurrency(Currency, amount, CurrencySource.Other);
        RefreshCashHud();
    }

    public static void RefreshCashHud()
    {
        try
        {
            int bal = Cash();
            foreach (var hud in FindAll<TwoPixels.UserInterfaces.HUD.CashHUD>())
            {
                hud._pendingCents = 0;
                hud._displayedCents = hud._eventCurrency ? hud.EventBalance() : bal;
                hud.RefreshBalance();
            }
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Cash HUD refresh failed: " + e.Message); }
    }

    public static void GrantPurchase(string rewardStatistic, int copies)
    {
        foreach (var pi in FindAll<PurchaseInteractable>())
        {
            if (pi.RewardStatisticName != rewardStatistic) continue;
            try
            {
                pi.CompletePurchase();
                pi.RefreshPurchasedState();
                return;
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"CompletePurchase failed for {rewardStatistic}: {e.Message}"); }
        }
        SetStatistic(rewardStatistic, copies);
    }

    public static void EnsurePurchase(string rewardStatistic, int copies)
    {
        int have = GetStatistic(rewardStatistic);
        for (int i = have; i < copies; i++)
        {
            GrantPurchase(rewardStatistic, i + 1);
            if (GetStatistic(rewardStatistic) <= i) { SetStatistic(rewardStatistic, copies); break; }
        }
        foreach (var pi in FindAll<PurchaseInteractable>())
            if (pi.RewardStatisticName == rewardStatistic) { try { pi.RefreshPurchasedState(); } catch { } }
    }

    public static void GrantSkillLevel(string skillId)
    {
        if (Skills == null) return;
        int before = OwnedSkillLevel(skillId);
        if (!TryDirectGrant(skillId, before))
        {
            try { Skills.UnlockSkill(skillId); }
            catch (System.Exception e) { Plugin.Logger.LogWarning($"Grant {skillId} failed: {e.Message}"); }
        }
        int after = OwnedSkillLevel(skillId);
        if (after <= before) Plugin.Logger.LogWarning($"Grant {skillId}: level stayed at {after}");
        else Plugin.Logger.LogInfo($"Granted {skillId} level {after}");
    }

    static bool TryDirectGrant(string skillId, int current)
    {
        try
        {
            if (!Skills.Skills.ContainsKey(skillId)) return false;
            var def = Skills.Skills[skillId];

            if (current >= def.MaxLevel) return true;
            var levels = Skills.SaveData.SkillLevels;
            levels[skillId] = current + 1;
            ApplySkillBonuses(skillId, def, current + 1);
            Skills.OnSkillUnlocked?.Invoke(def, current + 1);
            Skills.NotifyIfSkillListChanged(def);
            return true;
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning($"Direct grant {skillId} failed: {e.Message}"); return false; }
    }

    public static void ApplySkillPriceScale()
    {
        if (Skills == null || !ApClient.Connected) return;
        int changed = 0;
        try
        {
            foreach (var kv in SkillCosts.Levels)
            {
                if (!Skills.Skills.ContainsKey(kv.Key)) continue;
                var levels = Skills.Skills[kv.Key].Levels;
                for (int i = 0; i < levels.Count && i < kv.Value.Length; i++)
                {
                    var costs = levels[i].Costs;
                    for (int c = 0; c < costs.Count; c++)
                    {
                        var cost = costs[c];
                        if (cost.Currency != null && cost.Currency.CurrencyId != Currency) continue;
                        int want = ApClient.Price(kv.Value[i]);
                        if (cost.Amount != want) { cost.Amount = want; changed++; }
                    }
                }
            }
            if (changed > 0) { Plugin.Logger.LogInfo($"Scaled {changed} skill prices to {ApClient.PriceScale:P0}"); RefreshSkillWindows(); }
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Skill price scaling failed: " + e.Message); }
    }

    public static void RefreshSkillWindows()
    {
        try
        {
            foreach (var w in FindAll<TwoPixels.Windows95.Windows95SkillsWindow>())
            {
                if (!w.gameObject.activeInHierarchy) continue;
                w.Refresh();
                w.RefreshDetails();
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("Skill window refresh: " + e.Message); }
    }

    public static void ApplySkillBonuses(string skillId, TwoPixels.Services.Skill.SkillDefinition def, int level)
    {
        Skills.RemoveSkillTemplates(def);
        if (level <= 0) return;
        if (ApClient.BoostedSkills && !ApClient.IsVanillaSkill(skillId))
            for (int i = 0; i < level; i++) Skills.ApplyLevelTemplates(def, i);
        else
            Skills.ApplyLevelTemplates(def, level - 1);
    }

    public static void ReapplySkillTemplates()
    {
        if (Skills == null) return;
        int fixedCount = 0;
        try
        {
            var levels = Skills.SaveData.SkillLevels;
            foreach (var id in SkillCosts.Levels.Keys)
            {
                if (!Skills.Skills.ContainsKey(id)) continue;
                int lv = levels.ContainsKey(id) ? levels[id] : 0;
                ApplySkillBonuses(id, Skills.Skills[id], lv);
                if (lv > 0) fixedCount++;
            }
            Plugin.Logger.LogInfo($"Rebuilt skill bonuses for {fixedCount} skills ({(ApClient.BoostedSkills ? "boosted" : "vanilla")})");
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Rebuilding skill bonuses failed: " + e.Message); }
    }

    public static int OwnedSkillLevel(string skillId)
    {
        if (Skills == null) return 0;
        try
        {
            var levels = Skills.SaveData.SkillLevels;
            return levels.ContainsKey(skillId) ? levels[skillId] : 0;
        }
        catch
        {
            SkillPatches.ShowOwnedLevel = true;
            try { return Skills.GetSkillLevel(skillId); }
            finally { SkillPatches.ShowOwnedLevel = false; }
        }
    }

    public static void ClampSkillLevels()
    {
        if (Skills == null || !ApClient.Connected || ItemHandler.Granting) return;
        try
        {
            var st = SaveState.Current;
            var levels = Skills.SaveData.SkillLevels;
            foreach (var id in SkillCosts.Levels.Keys)
            {
                if (!levels.ContainsKey(id) || !Skills.Skills.ContainsKey(id) || ApClient.IsVanillaSkill(id)) continue;
                int have = levels[id], allowed = st.Get(st.Received, "skill:" + id);
                if (have <= allowed) continue;
                var def = Skills.Skills[id];
                levels[id] = allowed;
                ApplySkillBonuses(id, def, allowed);
                Skills.NotifyIfSkillListChanged(def);
                Plugin.Logger.LogWarning($"Removed {id} level {have} -> {allowed}: not received from the multiworld");
            }
        }
        catch (System.Exception e) { Plugin.CrumbOnce("clamp failed: " + e.Message); }
    }

    public static void EnsureSkillLevel(string skillId, int level)
    {
        for (int guard = 0; guard < 10; guard++)
        {
            int have = OwnedSkillLevel(skillId);
            if (have >= level) return;
            GrantSkillLevel(skillId);
            if (OwnedSkillLevel(skillId) <= have) return;
        }
    }

    public static void Unlock(string id)
    {
        if (!UnlockStatById.TryGetValue(id, out var stat)) RebuildMaps();
        if (!UnlockStatById.TryGetValue(id, out stat)) { Plugin.Logger.LogWarning($"No unlock statistic for {id}"); return; }
        SetStatistic(stat, 1);
        foreach (var v in FindAll<BallVent>()) if (v.ventId == id) v.RefreshUnlockedState();
        foreach (var c in FindAll<DayTimeClock>()) if (c.clockId == id) c.RefreshUnlockedState();
    }

    public static void ReevaluateRewards() => Rewards?.EvaluateRewards(true);

    public static string ApplyBuff(string effect)
    {
        if (Status == null) return null;
        if (effect == "fruit_random")
        {
            var fruits = new[] { "FruitBoost_Apple", "FruitBoost_Banana", "FruitBoost_Pear", "FruitBoost_Lemon" };
            effect = fruits[UnityEngine.Random.Range(0, fruits.Length)];
        }
        else
        {
            effect = effect.Replace("StatusEffect_", "");
            if (ApClient.BuffMode == 3 && effect.StartsWith("CoffeeBoost")) effect = CoffeeTierEffect(effect);
        }
        return Status.ApplyStatusEffect(effect);
    }

    public static float Attr(TwoPixels.Services.Status.AttributeType type, float fallback)
    {
        try
        {
            var st = Status?.Status;
            if (st == null) return fallback;
            float v = st.GetAttributeValue(type);
            return v > 0f ? v : fallback;
        }
        catch (System.Exception e) { Plugin.LogOnce("Attr " + type + ": " + e.Message); return fallback; }
    }

    static string CoffeeTierEffect(string fallback)
    {
        try
        {
            var ids = TwoPixels.Coffee.CoffeeStation.TierEffectIds;
            if (ids == null) return fallback;
            int count = ids.Cast<Il2CppSystem.Collections.Generic.IReadOnlyCollection<string>>().Count;
            if (count == 0) return fallback;
            int tier = (int)Attr(TwoPixels.Services.Status.AttributeType.CoffeeEffectTier, 0f);
            tier = System.Math.Clamp(tier, 0, count - 1);
            Plugin.LogOnce($"Coffee tiers: {count}, using tier {tier} ({ids[tier]})");
            return ids[tier];
        }
        catch (System.Exception e) { Plugin.LogOnce("Coffee tier: " + e.Message); return fallback; }
    }

    public static float SkillBuffSeconds(bool coffee)
    {
        var type = coffee ? TwoPixels.Services.Status.AttributeType.CoffeeDuration : TwoPixels.Services.Status.AttributeType.FruitDuration;
        float fallback = 180f;
        try { fallback = coffee ? TwoPixels.Coffee.CoffeeStation.FallbackDuration : TwoPixels.Coffee.FruitBasketStation.FallbackDuration; } catch { }
        float d = Attr(type, fallback);
        Plugin.Logger.LogInfo($"{(coffee ? "Coffee" : "Fruit")} duration from skills: {d} (fallback {fallback})");
        try { if (coffee && TwoPixels.Coffee.CoffeeStation.IsWholeDay(d)) return float.PositiveInfinity; } catch { }
        return d;
    }

    public static void GrantBonusBalls(int amount)
    {
        if (Balls == null) { Plugin.Logger.LogWarning("Bonus Balls: game not ready"); return; }
        try
        {
            int carried = Balls.CarriedBalls, cap = Balls.CarryCapacity, space = cap - carried;
            if (space <= 0) { Notify("Bonus Balls: your pockets are already full!"); return; }
            int add = (int)System.Math.Ceiling(space * 0.1);
            var byColor = new System.Collections.Generic.Dictionary<int, int>();
            for (int i = 0; i < add; i++)
            {
                int c = Balls.GetRandomColorIndex();
                byColor[c] = byColor.TryGetValue(c, out var n) ? n + 1 : 1;
            }
            var tally = Balls._carriedColors;
            foreach (var kv in byColor) tally.Add(kv.Key, kv.Value);
            Balls._carriedBalls = carried + add;
            try { Balls.OnCarriedBallsChanged?.Invoke(Balls.CarriedBalls, cap); } catch (System.Exception e) { Plugin.Logger.LogWarning("Bonus Balls HUD: " + e.Message); }
            Plugin.Logger.LogInfo($"Bonus Balls: carried {carried} -> {Balls.CarriedBalls} of {cap} (tally {tally.Total})");
            Notify($"Bonus Balls: +{add} balls!");
        }
        catch (System.Exception e) { Plugin.Logger.LogError("Bonus Balls: " + e); }
    }

    static void SkipToNight(string toast = "Lights Out! Night is falling.")
    {
        var d = DayTime;
        if (d == null) { Plugin.Logger.LogWarning("Lights Out: day service not found"); return; }
        try
        {
            if (d.CurrentDayTime != TwoPixels.DayTime.DayTimeType.Day || d.IsTransitioning)
            {
                Plugin.Logger.LogInfo($"Lights Out: already {d.CurrentDayTime}{(d.IsTransitioning ? " (transitioning)" : "")}, nothing to do");
                return;
            }
            float before = d.RemainingTime;
            d._timer = d._currentDayDuration;
            float after = d.RemainingTime;
            Plugin.Logger.LogInfo($"Lights Out: day time left {before:0}s -> {after:0}s");
            if (after > 1f)
            {
                d.EnterPhase(TwoPixels.DayTime.DayTimeService.CyclePhase.ToNight, new Il2CppSystem.Nullable<TwoPixels.DayTime.DayTimeType>(TwoPixels.DayTime.DayTimeType.Night));
                Plugin.Logger.LogInfo("Lights Out: forced the switch to night");
            }
            Notify(toast);
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Lights Out failed: " + e.Message); }
    }

    public static void NightKey()
    {
        if (Christmas.On || !InGame || ApSaves.AtMenu || !ApClient.Connected || !ApSaves.OnMatchingSave) return;
        if (UnityEngine.Cursor.lockState != UnityEngine.CursorLockMode.Locked) return;
        var d = DayTime;
        if (d == null) return;
        if (d.IsPrologue || d.IsOpeningNight) { Notify("The lights can't be turned off before the first day."); return; }
        if (d.CurrentDayTime != TwoPixels.DayTime.DayTimeType.Day || d.IsTransitioning) return;
        Plugin.Logger.LogInfo("Lights Out: P pressed");
        SkipToNight("Lights out!");
    }

    public static void Trap(string trap)
    {
        switch (trap)
        {
            case "drop_carried":
                if (Balls != null && Balls.CarriedBalls > 0)
                    Balls.TransferCarriedBalls(Balls.CarriedBalls, new BallColorTally());
                break;
            case "lights_out":
                SkipToNight();
                break;
            case "scare":
                Scares.Trap();
                break;
            case "susanne":
                SusanneTrap.Start();
                break;
            case "puppet":
                PuppetTrap.Start();
                break;
            case "elf":
                ElfTrap.Start();
                break;
        }
    }

    static readonly System.Random Rng = new();

    internal static UnityEngine.Color Hex(string hex)
    {
        hex = hex.TrimStart('#');
        float C(int i) => System.Convert.ToInt32(hex.Substring(i, 2), 16) / 255f;
        return new UnityEngine.Color(C(0), C(2), C(4), 1f);
    }

    static string _appliedPalette;

    public static void ApplyPalette()
    {
        if (Balls == null || !ApClient.Connected) return;
        if (ApClient.Palette.Count == 0) { Plugin.LogOnce($"Palette: none in this seed ('{ApClient.PaletteName}')"); return; }
        try
        {
            var cols = Balls.colors;
            if (cols == null || cols.Length == 0) { Plugin.LogOnce("Palette: the game's colour list is empty"); return; }
            var key = string.Join(",", ApClient.Palette) + "|" + Balls.Pointer;
            bool same = _appliedPalette == key;
            for (int i = 0; i < cols.Length && same; i++)
                if (cols[i] != Hex(ApClient.Palette[i % ApClient.Palette.Count])) same = false;
            if (same) return;

            for (int i = 0; i < cols.Length; i++) cols[i] = Hex(ApClient.Palette[i % ApClient.Palette.Count]);
            var mats = Balls._colorMaterialsByIndex;
            int recoloured = 0;
            if (mats != null)
                for (int i = 0; i < mats.Length && i < cols.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    var set = new List<string>();
                    foreach (var prop in new[] { "_BaseColor", "_Color", "_BaseColorTint", "_Tint" })
                        if (m.HasProperty(prop)) { m.SetColor(prop, cols[i]); set.Add(prop); }
                    m.color = cols[i];
                    if (i == 0) Plugin.LogOnce($"Palette: material '{m.name}' shader '{m.shader?.name}' props [{string.Join(",", set)}]");
                    recoloured++;
                }
            var byColor = Balls._colorMaterials;
            if (byColor != null && mats != null)
            {
                byColor.Clear();
                for (int i = 0; i < mats.Length && i < cols.Length; i++)
                    if (mats[i] != null && !byColor.ContainsKey(cols[i])) byColor[cols[i]] = mats[i];
            }
            _appliedPalette = key;
            Plugin.Logger.LogInfo($"Ball palette '{ApClient.PaletteName}': {cols.Length} colours, {recoloured} materials");
        }
        catch (System.Exception e) { Plugin.LogOnce("Palette failed: " + e); }
    }

    public static void BallPickUp(int count)
    {
        if (Rooms?.Rooms == null || Balls == null) { Plugin.Logger.LogWarning("Ball Pick Up: game not ready"); return; }
        var candidates = new List<TwoPixels.Room.RoomObject>();
        bool skipHotel = HotelLocks.HotelUnknown, skipSchool = SchoolLocks.SchoolUnknown;
        foreach (var r in Rooms.Rooms)
            if (r != null && r.CollectedBallCount < r.TotalBallCount && !(skipHotel && r.RoomId == "Room_Hotel")
                && !(skipSchool && r.RoomId == "Room_School")) candidates.Add(r);
        if (candidates.Count == 0) { Toasts.Add("Ball Pick Up", "Every room is already empty"); return; }
        var room = candidates[Rng.Next(candidates.Count)];

        string roomId = room.RoomId;
        int rainbow = RainbowHunt.SpotIndexFor(roomId);
        var locked = HotelLocks.LockedSpotsFor(roomId) ?? SchoolLocks.LockedSpotsFor(roomId) ?? AreaLocks.LockedSpotsFor(roomId);
        var all = room._ballSpots;
        bool Usable(BallSpot s) => s != null && !s.IsCollected && s.SpotIndex != rainbow && (locked == null || !locked.Contains(s.Pointer));
        var open = new List<BallSpot>();
        var taken = new HashSet<int>();
        for (int tries = 0; tries < 4000 && open.Count < count && all.Length > 0; tries++)
        {
            int i = Rng.Next(all.Length);
            if (!taken.Add(i)) continue;
            if (Usable(all[i])) open.Add(all[i]);
        }
        if (open.Count < count)
        {
            open.Clear();
            foreach (var spot in all) if (Usable(spot)) open.Add(spot);
            for (int i = open.Count - 1; i > 0; i--) { int j = Rng.Next(i + 1); (open[i], open[j]) = (open[j], open[i]); }
        }

        int cashBefore = Cash(), roomBefore = room.CollectedBallCount, moved = 0;
        var pit = Balls.GetDeliveryTargetPit();
        foreach (var spot in open)
        {
            if (moved >= count) break;
            try
            {
                int color = spot.ColorIndex;
                var ball = spot.Instance;
                if (ball != null) Balls.ReleaseBallInstance(ball); else Balls.RemoveDormant(spot);
                spot.OnBallCollected();
                if (pit != null) Balls.DeliverCountToPit(BallDepositChannel.Robot, color);
                moved++;
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("Ball Pick Up: " + e.Message); break; }
        }

        if (Cash() == cashBefore && moved > 0) GrantCash(moved);
        RefreshCashHud();
        Plugin.Logger.LogInfo($"Ball Pick Up: {moved} balls from {room.RoomId} (room {roomBefore} -> {room.CollectedBallCount}), " +
                              $"pit {(pit != null ? pit.ballPitId : "none")}, cash {cashBefore} -> {Cash()}");
        Toasts.Add("Ball Pick Up", $"{moved} balls from {RoomName(room)}");
    }

    static string RoomName(TwoPixels.Room.RoomObject r)
    {
        var id = r.RoomId ?? "a room";
        return id.StartsWith("Room_") ? id.Substring(5) : id;
    }

    public static IEnumerable<(string, int, int)> RoomProgress()
    {
        var rooms = Rooms?.Rooms;
        if (rooms == null) yield break;
        foreach (var r in rooms)
            if (r != null) yield return (r.RoomId, r.CollectedBallCount, r.TotalBallCount);
    }

    public static int BallsTakenFromRooms()
    {
        int sum = 0;
        foreach (var (_, c, _) in RoomProgress()) sum += c;
        return sum;
    }

    public static void EnforceGameMode()
    {
        try
        {
            var want = ApClient.GameMode == 0 ? GameModeType.Cozy : GameModeType.Normal;
            var cur = GameMode.Current;
            int saved = ApSaves.SavedMode(ApSaves.ActiveSlot);
            var target = saved >= 0 ? (GameModeType)saved : cur;
            if (target == GameModeType.Hardcore) target = want;
            if (cur != target)
            {
                Plugin.Logger.LogInfo($"Game mode {cur} -> {target}");
                GameMode.Current = target;
            }
        }
        catch (Exception e) { Plugin.Logger.LogWarning("GameMode: " + e.Message); }
    }

    public static bool IsCozy
    {
        get { try { return GameMode.Current == GameModeType.Cozy; } catch { return ApClient.GameMode == 0; } }
    }

    public static void ReceiveDeath(string source)
    {
        Plugin.Logger.LogInfo($"DeathLink from {source}: lights out");
        Multiplayer.ToAllGuests("death:" + source);
        var d = DayTime;
        bool day = d != null && d.CurrentDayTime == TwoPixels.DayTime.DayTimeType.Day && !d.IsTransitioning;
        if (day) SkipToNight($"DeathLink: {source} died. Lights out!");
        else Notify($"DeathLink: {source} died (it's already dark).");
    }

    public static void Notify(string text) => Toasts.Add("Archipelago", text);
}
