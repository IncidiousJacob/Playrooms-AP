using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Packets;
using Newtonsoft.Json.Linq;

namespace PlayroomsAP;

public static class ApClient
{
    public static ArchipelagoSession Session;
    public static DeathLinkService DeathLink;
    public static bool Connected => LoggedIn && (Session?.Socket.Connected ?? false);

    static bool LoggedIn;
    public static string SlotName = "";
    public static string Status = "";
    public static bool UserDisconnected;

    public static Dictionary<string, long> Locations = new();
    public static Dictionary<long, string> Items = new();
    public static List<int> RoomSteps = new();
    public static int Goal, PitsRequired, GoalBalls, GameMode;
    public static double PriceScale = 1.0;

    public static HashSet<string> CutGates = new();

    public static List<string> Palette = new();

    public static bool SkillRoomGates = true;
    public static string PaletteName = "";

    static readonly ConcurrentQueue<Action> MainThread = new();
    public static void RunOnMainThread(Action a) => MainThread.Enqueue(a);
    public static void ProcessMainThreadQueue()
    {
        while (MainThread.TryDequeue(out var a))
        {
            try { a(); } catch (Exception e) { Plugin.Logger.LogError(e); }
        }
    }

    static void OnLogMessage(Archipelago.MultiClient.Net.MessageLog.Messages.LogMessage message)
    {
        try
        {
            if (message is not Archipelago.MultiClient.Net.MessageLog.Messages.ItemSendLogMessage m) return;
            if (message is Archipelago.MultiClient.Net.MessageLog.Messages.HintItemSendLogMessage) return;
            int me = Session.ConnectionInfo.Slot;
            string item = m.Item.ItemName ?? $"Item {m.Item.ItemId}";
            bool toMe = m.Receiver.Slot == me, fromMe = m.Sender.Slot == me;
            if (toMe && fromMe) Toasts.Add("You found your", item);
            else if (toMe) Toasts.Add($"Received from {m.Sender.Name}", item);
            else if (fromMe) Toasts.Add($"Sent to {m.Receiver.Name}", item);
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Message log: " + e.Message); }
    }

    public static void Disconnect()
    {
        try { Session?.Socket.DisconnectAsync(); } catch (Exception e) { Plugin.Logger.LogWarning(e.Message); }
        Session = null; DeathLink = null; LoggedIn = false;
        UserDisconnected = true;
        Status = "Disconnected.";
    }

    public static void Connect(string host, string slot, string password)
    {
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(slot)) { Status = "Enter a server and slot name."; return; }
        UserDisconnected = false;
        LoggedIn = false;
        try
        {
            Session = ArchipelagoSessionFactory.CreateSession(host);
            var result = Session.TryConnectAndLogin("Playrooms", slot, ItemsHandlingFlags.AllItems,
                new Version(0, 6, 4), password: string.IsNullOrEmpty(password) ? null : password);
            if (result is LoginFailure fail)
            {
                Status = "Failed: " + string.Join(", ", fail.Errors);
                try { Session.Socket.DisconnectAsync(); } catch { }
                Session = null;
                return;
            }
            var ok = (LoginSuccessful)result;
            LoggedIn = true;
            SlotName = slot;
            ReadSlotData(ok.SlotData);
            Session.Items.ItemReceived += helper =>
            {
                helper.DequeueItem();
                RunOnMainThread(ItemHandler.OnReceived);
            };
            Session.MessageLog.OnMessageReceived += OnLogMessage;
            if (Convert.ToBoolean(ok.SlotData.GetValueOrDefault("death_link", 0L)))
            {
                DeathLink = Session.CreateDeathLinkService();
                DeathLink.EnableDeathLink();
                DeathLink.OnDeathLinkReceived += d => RunOnMainThread(() => { if (ApSaves.OnMatchingSave) GameBridge.ReceiveDeath(d.Source); });
            }
            Ballie.Reset();
            RainbowHunt.Reset();
            SaveState.Load(Session.RoomState.Seed, slot);
            Status = "Connected.";
        }
        catch (Exception e)
        {
            Status = "Error: " + e.Message;
            Plugin.Logger.LogError(e);
        }
    }

    static void ReadSlotData(Dictionary<string, object> sd)
    {
        Locations = ((JObject)sd["locations"]).ToObject<Dictionary<string, long>>();
        Items = ((JObject)sd["items"]).ToObject<Dictionary<string, string>>()
            .ToDictionary(kv => long.Parse(kv.Key), kv => kv.Value);
        RoomSteps = ((JArray)sd["room_steps"]).ToObject<List<int>>();
        Goal = Convert.ToInt32(sd["goal"]);
        PitsRequired = Convert.ToInt32(sd["pits_required"]);
        GoalBalls = Convert.ToInt32(sd["goal_balls"]);
        GameMode = Convert.ToInt32(sd["game_mode"]);
        PriceScale = sd.TryGetValue("price_multiplier", out var pm) ? Convert.ToDouble(pm) : Convert.ToInt32(sd["price_scale"]) / 100.0;
        Palette = sd.TryGetValue("ball_palette", out var bp) ? ((JArray)bp).ToObject<List<string>>() : new List<string>();
        PaletteName = sd.TryGetValue("ball_palette_name", out var bpn) ? Convert.ToString(bpn) : "";
        if (sd.TryGetValue("area_locks", out var al) && al is Newtonsoft.Json.Linq.JArray arr)
            AreaLocks.Configure(arr.Select(t => (string)t));
        else if (sd.TryGetValue("left_pool_lock", out var lpl) && Convert.ToBoolean(lpl))
            AreaLocks.Configure(new[] { "poollock:left", "poollock:centre", "poollock:upper" });
        else
            AreaLocks.Configure(null);
        SchoolLocks.Enabled = sd.TryGetValue("school_classroom_locks", out var scl) && Convert.ToBoolean(scl);
        HotelLocks.Enabled = sd.TryGetValue("hotel_room_locks", out var hrl) && Convert.ToBoolean(hrl);
        RainbowHunt.Sections.Clear();
        if (sd.TryGetValue("rainbow_sections", out var rs) && rs is Newtonsoft.Json.Linq.JObject rso)
            foreach (var kv in rso) RainbowHunt.Sections[kv.Key] = (string)kv.Value;
        RainbowHunt.Required = sd.TryGetValue("rainbow_balls_required", out var rbr) ? Convert.ToInt32(rbr) : 5;
        Ballie.RequiredForGoal = !sd.TryGetValue("ballie_required", out var br) || Convert.ToBoolean(br);
        Equipment.Colors = sd.TryGetValue("equipment_colors", out var ec) ? ((JArray)ec).ToObject<List<string>>() : new List<string>();
        Plugin.Logger.LogInfo(sd.ContainsKey("equipment_colors")
            ? $"Equipment colours: {Equipment.Colors.Count} from the seed"
            : "Equipment colours: the seed has none (generated with an apworld older than 0.4.2)");
        Plugin.Logger.LogInfo(sd.ContainsKey("ball_palette")
            ? $"Seed ball palette: {PaletteName} ({Palette.Count} colours)"
            : "Seed has no ball palette (generated with an older apworld)");
        BuffMode = sd.TryGetValue("buff_duration_mode", out var bm) ? Convert.ToInt32(bm) : 2;
        BuffSeconds = sd.TryGetValue("buff_duration", out var bd) ? Convert.ToInt32(bd) : 180;
        VanillaSkills = sd.TryGetValue("vanilla_skills", out var vs) ? new HashSet<string>(((JArray)vs).ToObject<List<string>>()) : new HashSet<string>();
        BoostedSkills = sd.TryGetValue("skill_progression", out var sp) && Convert.ToInt32(sp) == 1;
        SkillRoomGates = !sd.TryGetValue("skill_room_gates", out var srg) || Convert.ToBoolean(srg);
        CutGates = sd.TryGetValue("cut_gates", out var cg) ? new HashSet<string>(((JArray)cg).ToObject<List<string>>()) : new HashSet<string>();
    }

    public static void Check(string gameRef)
    {
        if (!Connected || !ApSaves.OnMatchingSave || !Locations.TryGetValue(gameRef, out var id)) return;
        if (Session.Locations.AllLocationsChecked.Contains(id)) return;
        if (!_sent.Add((Session, id))) return;
        Plugin.Logger.LogInfo($"Check {gameRef}");
        Session.Locations.CompleteLocationChecks(id);
    }

    static readonly HashSet<(ArchipelagoSession, long)> _sent = new();

    public static HashSet<string> VanillaSkills = new();

    public static bool BoostedSkills;
    public static bool IsVanillaSkill(string id) => id != null && VanillaSkills.Contains(id);
    public static int BuffMode = 2, BuffSeconds = 180;

    public static bool IsChecked(string gameRef) =>
        Locations.TryGetValue(gameRef, out var id) && Session.Locations.AllLocationsChecked.Contains(id);

    public static void SendGoal()
    {
        if (!Connected || !ApSaves.OnMatchingSave) return;
        Session.Socket.SendPacket(new StatusUpdatePacket { Status = ArchipelagoClientState.ClientGoal });
    }

    public static void SendDeath(string cause)
    {
        if (DeathLink == null || ItemHandler.ApplyingDeath || !ApSaves.OnMatchingSave) return;
        DeathLink.SendDeathLink(new DeathLink(SlotName, cause));
    }

    public static int Price(int vanilla) => Math.Max(1, (int)Math.Round(vanilla * PriceScale));
}
