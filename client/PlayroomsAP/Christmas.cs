using System;
using System.Collections.Generic;
using HarmonyLib;
using TwoPixels.BackroomCleaner;
using TwoPixels.UserInterfaces;
using TwoPixels.Utilities;
using UnityEngine;

namespace PlayroomsAP;

public static class Christmas
{
    public const string Game = "Playrooms Christmas";
    public const string ResetRef = "mallreset", GingerbreadRef = "gingerbread";
    const string Currency = "xmas_candy";

    public static bool On { get; private set; }
    public static int GoalReset = 5, GoalPercent = 80;

    static bool _santa;
    static List<int> _steps = new();

    public static void Configure(bool on, Dictionary<string, object> sd)
    {
        On = on;
        SkillCosts.Event = null;
        _stageSeen = -1;
        _lastCandy = -1;
        _owned.Clear();
        _santa = _waitingForBallie = false;
        _rainbowSections = null;
        _bounds = null;
        if (!on) return;
        _santa = sd.TryGetValue("santas_house", out var santa) && Convert.ToInt32(santa) != 0;
        _candyScale = sd.TryGetValue("candy_price_scale", out var candy) ? Convert.ToInt32(candy) : 100;
        GoalReset = Convert.ToInt32(sd["goal_reset"]);
        GoalPercent = Convert.ToInt32(sd["goal_percent"]);
        _steps = ((Newtonsoft.Json.Linq.JArray)sd["clean_steps"]).ToObject<List<int>>();
        SkillCosts.Event = ((Newtonsoft.Json.Linq.JObject)sd["skill_costs"]).ToObject<Dictionary<string, int[]>>();
        Plugin.Logger.LogInfo($"Christmas: the goal is {GoalPercent}% after reset {GoalReset}, {SkillCosts.Event.Count} skills");
    }

    internal static int Count(string gameRef) => SaveState.Current.Get(SaveState.Current.Received, gameRef);

    public static int Stage => Active ? SeasonalEventProgress.Stage : 0;
    internal static bool Active => On && ApClient.Connected && ApSaves.OnMatchingSave && SeasonalEvent.IsEventRun;

    public const int FirstOwner = 15000, SaveBase = 20000, FirstSlot = SaveBase + FirstOwner;
    public const int GuestSlot = SaveBase + 19998;
    public static bool IsSlot(int slot) => slot >= FirstSlot && slot <= GuestSlot;
    static int OwnerOf(int slot) => slot - SaveBase;

    static SeasonalEventDefinition _def;
    static int _realBase = -1;

    static SeasonalEventDefinition Definition()
    {
        var d = SeasonalEvent.Active;
        if (d == null) d = SeasonalEventAccess.ShippedDefinition();
        if (d == null) d = SeasonalEventAccess.FindDefinition();
        return d;
    }

    static bool StartRun(int slot, bool fresh, GameModeType mode)
    {
        _def = Definition();
        if (_def == null) { Plugin.Logger.LogError("Christmas: this game version has no Christmas event"); return false; }
        var gm = GameManager.Instance;
        int owner = OwnerOf(slot), amount = gm.saveSlotAmount;
        string key = GameManager.LAST_SLOT_KEY;
        bool had = PlayerPrefs.HasKey(key);
        int last = PlayerPrefs.GetInt(key, 0);
        if (_realBase < 0) _realBase = _def.saveSlot;
        bool ok;
        try
        {
            if ((fresh || !TwoPixelsEasyAutoSaveHelper.SlotExists(slot)) && !ApClient.Remote) SeasonalProfile.Delete(owner);
            _def.saveSlot = SaveBase;
            ScaleCandyPrices(_candyScale);
            OpenLastUpgrades(ApClient.Locations.ContainsKey("skill:event_ball_value:1"));
            gm.saveSlotAmount = SaveBase;
            ApSaves.Expect = slot;
            ok = SeasonalEventAccess.StartRun(_def, owner, fresh, mode);
        }
        finally
        {
            gm.saveSlotAmount = amount;

            if (had) PlayerPrefs.SetInt(key, last); else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(GameManager.LAST_EVENT_KEY_PREFIX + owner);
            PlayerPrefs.Save();
        }
        Plugin.Logger.LogInfo($"Christmas: started the Mall on save {slot} (player slot {owner}, fresh {fresh}, mode {mode}): {ok}, now on {ApSaves.ActiveSlot}");
        if (!ok) { ApSaves.Expect = -1; RestoreSlots(); return false; }
        ApSaves.Activated(slot);
        return true;
    }

    public static void RestoreSlots()
    {
        if (_realBase < 0 || _def == null) return;
        _def.saveSlot = _realBase;
        _realBase = -1;
        ScaleCandyPrices(100);
        OpenLastUpgrades(false);
    }

    const int LastReset = 8;
    static bool _lastOpen;
    static readonly List<Action> _lastUndo = new();

    static void OpenLastUpgrades(bool open)
    {
        foreach (var undo in _lastUndo)
            try { undo(); } catch (Exception e) { Plugin.LogOnce("Christmas, last upgrades back: " + e.Message); }
        _lastUndo.Clear();
        _lastOpen = open;
        if (!open) return;
        try
        {
            foreach (var s in _def.eventSkills) if (s != null) { Lower(s.levelOpensAt); Lower(s.levelResets); }
            foreach (var l in _def.skillLadders) if (l != null) { Lower(l.levelOpensAt); Lower(l.levelResets); }
            foreach (var p in _def.priceTable)
            {
                if (p == null || p.opensAt <= LastReset) continue;
                int was = p.opensAt;
                p.opensAt = LastReset;
                _lastUndo.Add(() => p.opensAt = was);
            }
            Plugin.Logger.LogInfo($"Christmas: the upgrades of reset 9 open at reset {LastReset} ({_lastUndo.Count} changes)");
        }
        catch (Exception e) { Plugin.Logger.LogError("Christmas, last upgrades: " + e); }
    }

    static void Lower(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int> resets)
    {
        if (resets == null) return;
        for (int i = 0; i < resets.Length; i++)
        {
            if (resets[i] <= LastReset) continue;
            int at = i, was = resets[i];
            resets[i] = LastReset;
            _lastUndo.Add(() => resets[at] = was);
        }
    }

    [HarmonyPatch(typeof(SeasonalEventSkills), nameof(SeasonalEventSkills.Apply))]
    static class LastSkillsPatch
    {
        static void Postfix()
        {
            if (!_lastOpen) return;
            try
            {
                int n = Lower(SeasonalEventSkills._afterCategory?.Unlock);
                foreach (var s in SeasonalEventSkills.Built)
                {
                    if (s == null) continue;
                    n += Lower(s.Unlock);
                    foreach (var l in s.Levels)
                        if (l != null && l.GateStatistic == SeasonalEventProgress.ResetsStatistic && l.GateAmount > LastReset) { l.GateAmount = LastReset; n++; }
                }
                Plugin.Logger.LogInfo($"Christmas: {n} skill locks lowered to reset {LastReset}");
            }
            catch (Exception e) { Plugin.Logger.LogError("Christmas, last skills: " + e); }
        }

        static int Lower(TwoPixels.Balancing.UnlockRule rule)
        {
            if (rule == null || rule.statisticName != SeasonalEventProgress.ResetsStatistic || rule.statisticAmount <= LastReset) return 0;
            rule.SetStatistic(rule.statisticName, LastReset);
            return 1;
        }
    }

    static int _candyScale = 100;
    static readonly Dictionary<string, int> _candyPrices = new();

    static void ScaleCandyPrices(int percent)
    {
        try
        {
            if (_candyPrices.Count == 0)
            {
                if (percent == 100) return;
                foreach (var i in _def.shopCatalog) if (i != null) _candyPrices[i.ItemId] = i.price;
            }
            int n = 0;
            foreach (var list in new[] { _def.shopCatalog, _def.ShopCatalog })
                foreach (var i in list)
                {
                    if (i == null || !_candyPrices.TryGetValue(i.ItemId, out int price) || price <= 0) continue;
                    i.price = Math.Max(1, (int)Math.Round(price * percent / 100.0));
                    n++;
                }
            Plugin.Logger.LogInfo($"Christmas: candy prices at {percent}% ({n} entries)");
        }
        catch (Exception e) { Plugin.Logger.LogError("Christmas, candy prices: " + e); }
    }

    public static void AtMenu()
    {
        if (_realBase >= 0 && SeasonalEvent.Active == null && ApSaves.Expect < 0) RestoreSlots();
    }

    public static void DeleteGuestProfile()
    {
        try { SeasonalProfile.Delete(OwnerOf(GuestSlot)); }
        catch (Exception e) { Plugin.LogOnce("Christmas, guest candy: " + e.Message); }
    }

    [HarmonyPatch]
    internal static class StartPatch
    {
        [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.BeginRun))]
        static bool Begin(MainMenuCanvas __instance, int slot, bool freshStart, GameModeType mode)
        {
            if (!IsSlot(slot)) return true;
            bool ok = false;
            try { ok = StartRun(slot, freshStart, mode); }
            catch (Exception e) { Plugin.Logger.LogError("Christmas: starting the Mall failed: " + e); }
            if (!ok)
            {
                GameBridge.Notify("The Christmas Mall couldn't be opened. See LogOutput.log.");
                try { __instance.AbortStart(); } catch (Exception e) { Plugin.Logger.LogError("Christmas: " + e.Message); }
            }
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(GameManager), nameof(GameManager.EventRunExists))]
        static void Exists(int ownerSlot, ref bool __result)
        {
            if (ownerSlot >= FirstOwner) __result = TwoPixelsEasyAutoSaveHelper.SlotExists(SaveBase + ownerSlot);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.ReturnFromEventRun))]
        static bool GoHome()
        {
            if (!IsSlot(ApSaves.ActiveSlot)) return true;
            GameBridge.Notify("This AP game is all in the Mall. Use the menu to leave.");
            return false;
        }
    }

    static bool _following;

    static bool ResetAllowed
    {
        get
        {
            int stage = SeasonalEventProgress.Stage;
            return stage < GoalReset && (Hunt || !SaveState.Current.GoalSent) && Count(ResetRef) > stage;
        }
    }

    [HarmonyPatch(typeof(SeasonalEventProgress), nameof(SeasonalEventProgress.CanReset))]
    static class ResetPatch
    {
        static void Postfix(ref bool __result)
        {
            if (_following) { __result = true; return; }
            if (!IsSlot(ApSaves.ActiveSlot)) return;
            if (__result) __result = Active && ResetAllowed;
        }
    }

    [HarmonyPatch(typeof(SeasonalAdventDoor), nameof(SeasonalAdventDoor.IsAvailable), MethodType.Getter)]
    static class DoorPatch
    {
        static void Postfix(SeasonalAdventDoor __instance, ref bool __result)
        {
            if (!IsSlot(ApSaves.ActiveSlot)) return;
            __result = Active && HasDoor(__instance.number);
        }
    }

    [HarmonyPatch(typeof(SeasonalAdventDoor), nameof(SeasonalAdventDoor.Interact))]
    static class DoorHint
    {
        static float _next;
        static void Prefix(SeasonalAdventDoor __instance)
        {
            if (!Active || __instance.IsOpened || HasDoor(__instance.number) || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 3f;
            GameBridge.Notify(_santa && __instance.number == SantaDoor
                ? $"Santa's house opens when the Mall is {GoalPercent}% clean after reset {GoalReset}."
                : $"Advent door {__instance.number} needs its unlock item.");
        }
    }

    [HarmonyPatch(typeof(SeasonalGingerbread), nameof(SeasonalGingerbread.FoundCount), MethodType.Getter)]
    static class HelpersPatch
    {
        static void Postfix(ref int __result)
        {
            if (Active) __result = Math.Min(SeasonalGingerbread.Total, Count(GingerbreadRef));
        }
    }

    const int SantaDoor = 24;
    const string Cleaned = "ap_mall_cleaned", SantaOpen = "ap_santa_open", SantaVisited = "ap_santa_visited";
    static readonly Vector3 SantaAt = new(-55.1f, 18.5f, 103.2f);

    static bool HasDoor(int number) => _santa && number == SantaDoor
        ? GameBridge.GetStatistic(SantaOpen) > 0 || Count("advent:" + number) > 0
        : Count("advent:" + number) > 0;

    static bool AtSantas()
    {
        var cam = Camera.main;
        if (cam == null || GameBridge.GetStatistic(SeasonalAdventDoor.OpenedKey(SantaDoor)) <= 0) return false;
        var d = cam.transform.position - SantaAt;
        return Math.Abs(d.y) < 5f && d.x * d.x + d.z * d.z < 9f * 9f;
    }

    static SeasonalBallRain _rain;
    static Vector2Int _rainFirst, _rainLast;
    static int _rainCap;

    static void LimitRain(int collected)
    {
        var rain = SeasonalBallRain.Current;
        if (rain == null) return;
        if (_rain == null || rain.Pointer != _rain.Pointer)
        {
            _rain = rain;
            _rainFirst = rain.ballsFirstStage;
            _rainLast = rain.ballsLastStage;
            _rainCap = rain.ballCap;
            Plugin.Logger.LogInfo($"Christmas: ball rain is {_rainFirst.x}-{_rainFirst.y} balls at first, {_rainLast.x}-{_rainLast.y} at last, at most {_rainCap}; limited to 5% of the collected balls");
        }

        int most = ApClient.Remote ? 0 : collected / 20;
        rain.ballsFirstStage = new Vector2Int(Math.Min(_rainFirst.x, most), Math.Min(_rainFirst.y, most));
        rain.ballsLastStage = new Vector2Int(Math.Min(_rainLast.x, most), Math.Min(_rainLast.y, most));
        rain.ballCap = _rainCap > 0 ? Math.Min(_rainCap, most) : most;
    }

    public static void GiveCandy(int amount)
    {
        SeasonalProfile.AddCurrency(Currency, amount);
        GameBridge.RefreshCashHud();
        Plugin.Logger.LogInfo($"Christmas: +{amount} candy, now {SeasonalProfile.GetCurrency(Currency)}");
    }

    static int _stageSeen = -1, _toldStage = -1;
    static float _settleUntil;
    static bool _waitingForBallie;

    public static void Poll()
    {
        if (!Active) return;
        RepairDocks.Poll();
        foreach (var gameRef in ApClient.Locations.Keys)
        {
            if (ApClient.IsChecked(gameRef)) continue;
            int at = gameRef.IndexOf(':');
            string kind = at < 0 ? gameRef : gameRef.Substring(0, at), arg = gameRef.Substring(at + 1);
            bool done = kind switch
            {
                "advent" => GameBridge.GetStatistic(SeasonalAdventDoor.OpenedKey(int.Parse(arg))) > 0,
                "gingerbread" => GameBridge.GetStatistic(SeasonalGingerbread.FoundKey(int.Parse(arg))) > 0,
                "decor" => SeasonalProfile.Owns(arg),
                "dock" => RepairDocks.IsRepaired(int.Parse(arg)),
                "lexi" => arg == "find" && GameBridge.GetStatistic(SeasonalAdventLexiRide.FoundStatistic) > 0,
                _ => false,
            };
            if (done) ApClient.Check(gameRef);
        }

        int stage = SeasonalEventProgress.Stage;
        if (stage != _stageSeen)
        {
            Plugin.Logger.LogInfo($"Christmas: the Mall is at reset {stage}, {Count(ResetRef)} Progressive Resets received");
            _stageSeen = stage;
            _settleUntil = Time.unscaledTime + 5f;
        }
        var room = SeasonalEventProgress.FindEventRoom();
        int open = SeasonalEventProgress.OpenBalls();
        if (room == null || open <= 0) return;
        int got = SeasonalEventProgress.OpenCollected(room);
        LimitRain(got);
        if (!Settled) return;
        double pct = 100.0 * got / open;
        foreach (var step in _steps) if (pct >= step) ApClient.Check($"mall:{stage}:{step}");

        if (got >= SeasonalEventProgress.ResetQuota() && stage < GoalReset && Count(ResetRef) <= stage && _toldStage != stage)
        {
            _toldStage = stage;
            GameBridge.Notify("Clean enough to reset! Waiting for the next Progressive Reset.");
        }
        var st = SaveState.Current;
        if (st.GoalSent) return;
        if (Hunt)
        {
            if (ApClient.Remote || RainbowHunt.Found() < RainbowHunt.Required) return;
        }
        else if (_santa)
        {
            if (stage >= GoalReset && pct >= GoalPercent && GameBridge.GetStatistic(SantaOpen) <= 0)
            {
                GameBridge.SetStatistic(SantaOpen, 1);
                Plugin.Logger.LogInfo("Christmas: Santa's house is open");
                GameBridge.Notify("Clean enough! Santa's house is open, behind advent door 24.");
            }
            if (GameBridge.GetStatistic(SantaVisited) <= 0 && AtSantas())
            {
                GameBridge.SetStatistic(SantaVisited, 1);
                Plugin.Logger.LogInfo("Christmas: at Santa's house");
            }
            if (ApClient.Remote || GameBridge.GetStatistic(SantaVisited) <= 0) return;
        }
        else
        {
            if (stage >= GoalReset && pct >= GoalPercent && GameBridge.GetStatistic(Cleaned) <= 0) GameBridge.SetStatistic(Cleaned, 1);
            if (ApClient.Remote || GameBridge.GetStatistic(Cleaned) <= 0) return;
        }
        if (Ballie.InSeed && Ballie.RequiredForGoal && !Ballie.Received)
        {
            if (!_waitingForBallie) { _waitingForBallie = true; GameBridge.Notify("Goal reached, but Ballie hasn't arrived yet. The goal is sent once he does."); }
            return;
        }
        st.GoalSent = true;
        SaveState.Save();
        ApClient.SendGoal();
        GameBridge.Notify("Goal complete!");
    }

    static bool Hunt => RainbowHunt.Active;

    public static bool Settled => Active && !SeasonalResetSequence.IsRunning && Time.unscaledTime >= _settleUntil
        && SeasonalEventProgress.Stage == _stageSeen;

    static Dictionary<string, string> _rainbowSections;
    public static Dictionary<string, string> Sections()
    {
        if (_rainbowSections != null) return _rainbowSections;
        var all = new Dictionary<string, string>();
        var d = Definition();
        if (d == null) return all;
        foreach (var s in d.sections) if (s != null && ApClient.Locations.ContainsKey("rainbow:" + s.SectionId)) all[s.SectionId] = s.Title;
        return _rainbowSections = all;
    }

    public static IEnumerable<(string id, TwoPixels.Room.RoomObject room, int first, int count)> BallRanges()
    {
        var room = SeasonalEventProgress.FindEventRoom();
        var d = Definition();
        if (room == null || d == null) yield break;
        foreach (var s in d.sections)
            if (s != null && Sections().ContainsKey(s.SectionId) && SeasonalEventProgress.IsOpen(s))
                yield return (s.SectionId, room, s.FirstBall, s.ActiveBalls(s.RequiredStage));
    }

    static List<Bounds> _bounds;
    static System.IntPtr _boundsRoom;

    public static List<Bounds> AdventRoomBounds()
    {
        var room = SeasonalEventProgress.FindEventRoom();
        if (room == null) return new List<Bounds>();
        if (_bounds != null && _boundsRoom == room.Pointer) return _bounds;
        _bounds = new List<Bounds>();
        _boundsRoom = room.Pointer;
        var root = room.transform.Find("AdventRooms");
        if (root == null) root = GameObject.Find("Room_Mall/AdventRooms")?.transform;
        if (root == null) { Plugin.Logger.LogWarning("Rainbow Hunt: the rooms behind the advent doors weren't found"); return _bounds; }
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds;
            if (b.size.sqrMagnitude < 0.01f) continue;
            b.Expand(new Vector3(0.6f, 0f, 0.6f));
            b.max += Vector3.up * 3f;
            _bounds.Add(b);
        }
        Plugin.Logger.LogInfo($"Rainbow Hunt: {_bounds.Count} pieces of rooms behind advent doors left out");
        return _bounds;
    }

    public static bool OnFloor(Vector3 p)
    {
        try
        {
            return UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 1f, -1)
                && Math.Abs(hit.position.x - p.x) < 0.5f && Math.Abs(hit.position.z - p.z) < 0.5f;
        }
        catch (Exception e) { Plugin.LogOnce("Rainbow Hunt, floor: " + e.Message); return true; }
    }

    internal static void GoalTab(TMPro.TMP_Text header, TwoPixels.Windows95.Win95Meter meter, TMPro.TMP_Text left, TMPro.TMP_Text right,
                                 Dictionary<string, int> counts, int total, int checkedCount)
    {
        int stage = SeasonalEventProgress.Stage, open = SeasonalEventProgress.OpenBalls();
        var room = SeasonalEventProgress.FindEventRoom();
        double pct = room != null && open > 0 ? 100.0 * SeasonalEventProgress.OpenCollected(room) / open : 0;
        int need = stage >= GoalReset ? GoalPercent : (int)Math.Round(100.0 * SeasonalEventProgress.ResetQuota() / Math.Max(1, open));
        bool done = SaveState.Current.GoalSent;
        header.text = $"<b>Clean {GoalPercent}% of the Mall after reset {GoalReset}{(_santa ? ", then visit Santa's house" : "")}</b>\n"
            + $"Reset {stage} / {GoalReset}, {(int)pct}% clean, {need}% needed" + (done ? "   <color=#007A00><b>Goal complete!</b></color>" : "");
        meter.SetFraction(Mathf.Clamp01((float)(pct / Math.Max(1, need))));
        if (Hunt)
        {
            header.text = $"<b>Rainbow Hunt: find {RainbowHunt.Required} Rainbow Balls</b>\n{RainbowHunt.Found()} / {RainbowHunt.Required}"
                + (done ? "   <color=#007A00><b>Goal complete!</b></color>" : "");
            meter.SetFraction(Mathf.Clamp01((float)RainbowHunt.Found() / Math.Max(1, RainbowHunt.Required)));
        }

        int Got(string r) => counts.TryGetValue(r, out var n) ? n : 0;
        left.text = $"Slot: <b>{ApClient.SlotName}</b>\nItems received: {total}\nLocations checked: {checkedCount} / {ApClient.Locations.Count}\n"
            + $"Progressive Resets: {Got(ResetRef)} / {GoalReset}\nGingerbread Men: {Got(GingerbreadRef)} / {SeasonalGingerbread.Total}"
            + (Ballie.InSeed ? $"\nBallie: {YesNo(Ballie.Received)}{(Ballie.RequiredForGoal ? " (needed for goal)" : "")}" : "")
            + (ColorLock.InSeed ? "\n" + ColorLock.Summary() : "")
            + (LetterLock.InSeed ? "\n" + LetterLock.Summary() : "")
            + (Hunt ? $"\nReset {stage} / {GoalReset}, {(int)pct}% clean" + (GoalReset >= 2 ? $"\nRainbow Scanner Mod: {YesNo(Got("rainbowscanner") > 0)}" : "") : "");

        int owned = 0, sold = 0, found = 0, hidden = 0;
        foreach (var r in ApClient.Locations.Keys)
        {
            if (r.StartsWith("gingerbread:")) { hidden++; if (ApClient.IsChecked(r)) found++; }
            if (r.StartsWith("decor:")) { sold++; if (ApClient.IsChecked(r)) owned++; }
        }
        right.text = $"Candy: {SeasonalProfile.GetCurrency(Currency)}\nDecorations: {owned} / {sold}\nGingerbread Men found: {found} / {hidden}"
            + (ApClient.Locations.ContainsKey("lexi:find") ? $"\nLexi: {(ApClient.IsChecked("lexi:find") ? "<color=#007A00>found</color>" : "-")}" : "");
        if (Hunt)
        {
            right.text += "\n\n<b>Rainbow Balls</b>";
            foreach (var (id, title) in Sections())
                right.text += $"\n{title}: " + (SaveState.Current.RainbowFound.Contains(id) || ApClient.IsChecked("rainbow:" + id) ? "<color=#007A00>found</color>" : "-");
        }
    }

    static string YesNo(bool yes) => yes ? "<color=#007A00>received</color>" : "<color=#9A0000>not yet</color>";

    internal static void MallTab(TMPro.TMP_Text header, TMPro.TMP_Text left, TMPro.TMP_Text right, Dictionary<string, int> counts)
    {
        header.text = "<b>The Mall</b>\nSections and advent doors";
        var room = SeasonalEventProgress.FindEventRoom();
        var l = new System.Text.StringBuilder();
        var d = Definition();
        if (d != null)
            foreach (var s in d.sections)
            {
                if (s == null || s.RequiredStage > GoalReset) continue;
                l.AppendLine(SeasonalEventProgress.IsOpen(s)
                    ? $"{s.Title}: <color=#007A00>{(room != null ? (int)(100 * SeasonalEventProgress.Fill(room, s)) : 0)}% cleaned</color>"
                    : $"<color=#777777>{s.Title}: opens at reset {s.RequiredStage}</color>");
            }
        left.text = l.ToString();

        var ready = new List<string>();
        int got = 0, all = 0, opened = 0;
        for (int n = 1; n <= SeasonalAdventDoor.Total; n++)
        {
            if (!ApClient.Locations.ContainsKey("advent:" + n)) continue;
            all++;
            bool has = counts.ContainsKey("advent:" + n), isOpen = GameBridge.GetStatistic(SeasonalAdventDoor.OpenedKey(n)) > 0;
            if (has) got++;
            if (isOpen) opened++;
            else if (has) ready.Add(n.ToString());
        }
        right.text = $"<b>Advent doors</b>\nUnlocks received: {got} / {all}\nOpened: {opened} / {all}"
            + (ready.Count > 0 ? "\nReady to open: " + string.Join(", ", ready) : "")
            + RepairText();
    }

    static string RepairText()
    {
        if (!RepairDocks.InSeed) return "";
        int kits = 0, fixedOnes = 0;
        for (int n = 1; n <= RepairDocks.Total; n++) { if (RepairDocks.HasKit(n)) kits++; if (RepairDocks.IsRepaired(n)) fixedOnes++; }
        return $"\n\n<b>Broken stations (door 16)</b>\nRepair kits: {kits} / {RepairDocks.Total}\nRepaired: {fixedOnes} / {RepairDocks.Total}";
    }

    public class Shared
    {
        public int Stage = -1, Candy;
        public List<string> Owned = new(), Stats = new();
    }

    static readonly HashSet<string> _owned = new(), _stats = new();
    static int _lastCandy = -1, _stageShared = -1;
    static List<string> _items, _keys;

    static List<string> Items()
    {
        if (_items != null && _items.Count > 0) return _items;
        _items = new List<string>();
        var d = Definition();
        if (d != null) foreach (var i in d.ShopCatalog) _items.Add(i.ItemId);
        return _items;
    }

    static List<string> Keys()
    {
        if (_keys != null) return _keys;
        _keys = new List<string>();
        for (int i = 1; i <= SeasonalAdventDoor.Total; i++) _keys.Add(SeasonalAdventDoor.OpenedKey(i));
        for (int i = 1; i <= SeasonalGingerbread.Total; i++) _keys.Add(SeasonalGingerbread.FoundKey(i));
        for (int i = 1; i <= RepairDocks.Total; i++) _keys.Add(RepairDocks.Key(i));
        _keys.Add(SeasonalAdventLexiRide.FoundStatistic);
        _keys.Add(SantaOpen);
        _keys.Add(Cleaned);
        _keys.Add(SantaVisited);
        return _keys;
    }

    public static Shared Now()
    {
        if (!On) return null;
        var s = new Shared { Stage = SeasonalEventProgress.Stage, Candy = SeasonalProfile.GetCurrency(Currency) };
        foreach (var i in Items()) if (SeasonalProfile.Owns(i)) s.Owned.Add(i);
        return s;
    }

    static bool _refreshCandy;
    static Shared _join;
    public static void Join(Shared s) => _join = s;

    public static void Baseline()
    {
        if (!Active) return;
        if (_join != null)
        {
            int more = _join.Candy - SeasonalProfile.GetCurrency(Currency);
            if (more > 0) SeasonalProfile.AddCurrency(Currency, more);
            foreach (var i in _join.Owned) if (!SeasonalProfile.Owns(i)) SeasonalProfile.Grant(i);
            _join = null;
        }
        _lastCandy = SeasonalProfile.GetCurrency(Currency);
        _stageShared = SeasonalEventProgress.Stage;
        _owned.Clear();
        _stats.Clear();
        foreach (var i in Items()) if (SeasonalProfile.Owns(i)) _owned.Add(i);
        foreach (var k in Keys()) if (GameBridge.GetStatistic(k) > 0) _stats.Add(k);
    }

    public static Shared Changes()
    {
        if (!Active || _lastCandy < 0) return null;
        Shared s = null;
        int stage = SeasonalEventProgress.Stage, candy = SeasonalProfile.GetCurrency(Currency);
        if (stage > _stageShared) { s = new Shared { Stage = stage }; _stageShared = stage; }
        if (candy != _lastCandy) { (s ??= new Shared()).Candy = candy - _lastCandy; _lastCandy = candy; }
        foreach (var i in Items()) if (!_owned.Contains(i) && SeasonalProfile.Owns(i)) { _owned.Add(i); (s ??= new Shared()).Owned.Add(i); }
        foreach (var k in Keys()) if (!_stats.Contains(k) && GameBridge.GetStatistic(k) > 0) { _stats.Add(k); (s ??= new Shared()).Stats.Add(k); }
        return s;
    }

    public static void Follow(Shared s)
    {
        if (!Active || _lastCandy < 0) return;
        if (s.Candy != 0) _refreshCandy = true;
        if (s.Candy > 0) SeasonalProfile.AddCurrency(Currency, s.Candy);
        else if (s.Candy < 0) SeasonalProfile.TrySpend(Currency, Math.Min(-s.Candy, SeasonalProfile.GetCurrency(Currency)));
        _lastCandy = SeasonalProfile.GetCurrency(Currency);
        if (_refreshCandy) { _refreshCandy = false; GameBridge.RefreshCashHud(); }
        foreach (var i in s.Owned) { _owned.Add(i); if (!SeasonalProfile.Owns(i)) SeasonalProfile.Grant(i); }
        foreach (var k in s.Stats) { _stats.Add(k); GameBridge.SetStatistic(k, 1); }
        for (int guard = 0; guard < 8 && s.Stage > SeasonalEventProgress.Stage; guard++)
        {
            bool ok;
            _following = true;
            try { ok = SeasonalEventProgress.TryReset(); }
            finally { _following = false; }
            Plugin.Logger.LogInfo($"Christmas: followed another player's reset: {ok}, now at {SeasonalEventProgress.Stage}");
            if (!ok) break;
            GameBridge.Notify($"The Mall was reset. It is bigger now (reset {SeasonalEventProgress.Stage}).");
        }
        _stageShared = Math.Max(_stageShared, SeasonalEventProgress.Stage);
    }
}
