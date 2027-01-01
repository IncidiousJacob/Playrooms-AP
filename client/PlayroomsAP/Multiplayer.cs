using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Newtonsoft.Json;
using Steamworks;
using UnityEngine;

namespace PlayroomsAP;

public static class Multiplayer
{
    public enum Role { None, Host, Guest }

    const byte MsgHello = 1, MsgWelcome = 2, MsgState = 3, MsgBye = 4, MsgReady = 5, MsgWorld = 6, MsgChunk = 7,
        MsgAck = 8, MsgAp = 9, MsgCheck = 10, MsgTrap = 11, MsgPing = 12, MsgRefuse = 13, MsgPlayers = 14,
        MsgDeath = 15, MsgDeathHeard = 16, MsgCaught = 17, MsgSave = 18;
    internal const byte MsgEquipment = 19;
    const int ChannelReliable = 0, ChannelState = 1, ChunkSize = 32 * 1024, Window = 8;
    const float Timeout = 60f;
    const string KeyHost = "pap_host", KeyJoin = "pap_join", KeyVersion = "pap_version";

    public const int MaxPlayers = 4;

    const string Protocol = Plugin.Version + " build 11";

    class Guest
    {
        public ulong Id;
        public string Name = "";
        public byte Number;
        public bool Linked, Ready, In, Announced, Heard;
        public byte[] Payload;
        public int Sent, Acked, Chunks, ItemsSent = -1, ChecksSent = -1;
        public float LastHeard, StateAt = -100f;

        public List<byte[]> Held;

        public bool Behind;

        public byte[] Restore;
        public bool Restoring;
    }

    class Checkpoint { public int Death, ConsumedAtSave; }

    static readonly List<Guest> Guests = new();
    static Guest _saving;

    public static Role Mode { get; private set; }
    public static ulong Peer { get; private set; }
    public static string PeerName { get; private set; } = "";
    static bool _toHost;
    public static bool Linked => Mode == Role.Host ? Guests.Exists(g => g.Linked) : _toHost;
    public static string MyName { get { try { return SteamClient.Name; } catch { return "A player"; } } }
    public static string Status { get; private set; } = "";
    public static bool CloseWindow;

    public struct Hosting { public ulong Id; public string Name; public string Version; }
    public static readonly List<Hosting> Hosts = new();

    class World
    {
        public string Seed, SlotName, SlotData, State;
        public int Mode;
        public List<ApClient.ApItem> Items;
        public List<long> Checked;
        public Christmas.Shared Mall;
    }

    class ApUpdate { public List<ApClient.ApItem> Items; public List<long> Checked; }

    static float _nextPoll, _nextState, _lastHeard, _nextHello, _nextPing, _nextAp;
    static readonly Il2CppStructArray<byte> ReadBuffer = new(512 * 1024);
    static readonly System.Random Dice = new();

    static float _saveAsked = -1f;
    static DateTime _savedBefore;
    static readonly HashSet<string> _pendingChecks = new();

    static byte _myNumber;
    public static int MyNumber => _myNumber;
    static Dictionary<int, string> _players = new();
    static bool _readySent, _entered;
    static byte[] _incoming;
    static int _received, _expected;
    static float _cleanAt = 5f, _syncAt = -1f;

    public static bool SteamReady
    {
        get { try { return SteamClient.IsValid; } catch { return false; } }
    }

    static ulong Me => SteamClient.SteamId.Value;

    public static bool Playing => InWorld && (Mode == Role.Host ? Guests.Exists(g => g.In) : Mode == Role.Guest && _entered);
    static bool InWorld => !ApSaves.AtMenu && GameBridge.InGame;

    public static void Host()
    {
        if (!SteamReady) { Status = "Steam isn't running."; return; }
        Leave(false);
        Mode = Role.Host;
        _requests.Clear();
        Listen();
        SteamFriends.SetRichPresence(KeyHost, "1");
        SteamFriends.SetRichPresence(KeyVersion, Plugin.Version);
        Status = "Hosting. Up to 3 friends can join from their multiplayer window (F7).";
        Plugin.Logger.LogInfo($"Multiplayer: hosting with {Protocol} on game {Application.version}, Steam online: {Online()}");
    }

    public static void Join(Hosting host)
    {
        if (!SteamReady) { Status = "Steam isn't running."; return; }
        Leave(false);
        if (ApClient.Connected) ApClient.Disconnect();
        Mode = Role.Guest;
        Peer = host.Id;
        PeerName = host.Name;
        SteamFriends.SetRichPresence(KeyJoin, host.Id.ToString());
        Status = $"Joining {host.Name}...";
        _nextHello = 0f;
        _lastHeard = _joinAt = Time.unscaledTime;
        _nextJoinLog = _joinAt + 10f;
        _hellos = 0;
        _sessions.Remove(host.Id);
        Plugin.Logger.LogInfo($"Multiplayer: joining {host.Name} ({host.Id}), who has {host.Version}. This is {Protocol} on game {Application.version}, Steam online: {Online()}");
    }

    public static void Leave(bool say = true)
    {
        bool wasGuest = ApClient.Remote;
        if (Mode == Role.Host) foreach (var g in Guests) SendTo(g.Id, new[] { MsgBye }, ChannelReliable, P2PSend.Reliable);
        else if (_toHost) ToHost(new[] { MsgBye }, ChannelReliable, P2PSend.Reliable);
        else if (Peer != 0) CloseSession(Peer);
        try { SteamFriends.SetRichPresence(KeyHost, ""); SteamFriends.SetRichPresence(KeyJoin, ""); } catch { }
        if (say && Mode != Role.None) Plugin.Logger.LogInfo("Multiplayer: left");
        Mode = Role.None;
        Peer = 0;
        PeerName = "";
        _toHost = false;
        Guests.Clear();
        _players = new();
        _myNumber = 0;
        _readySent = _entered = false;
        _saving = null;
        _saveAsked = -1f;
        _incoming = null;
        _hostSave = _sharedSave = null;
        _death = 0;
        _needSave = _dismissed = _askedDeath = _incomingIsSave = false;
        _pendingChecks.Clear();
        Avatars.Clear();
        try { EquipmentSync.Reset(); } catch (Exception e) { Plugin.LogOnce("Equipment, stopping: " + e.Message); }
        try { ElfSync.Reset(); } catch (Exception e) { Plugin.LogOnce("Elves, stopping: " + e.Message); }
        WorldSync.Stop();
        if (say) Status = "";
        if (wasGuest)
        {
            ApSaves.LeaveGuestWorld();
            ApClient.EndRemote();
            _cleanAt = Time.unscaledTime + 5f;
        }
    }

    static void CloseSession(ulong id)
    {
        try { SteamNetworking.CloseP2PSessionWithUser(new SteamId { Value = id }); } catch { }
    }

    static void Ended(string log, string toast)
    {
        Plugin.Logger.LogInfo("Multiplayer: " + log);
        GameBridge.Notify(toast);
        _toHost = false;
        Leave();
        Status = toast;
    }

    static void Drop(Guest g, string log, string toast)
    {
        Plugin.Logger.LogInfo("Multiplayer: " + log);
        if (toast != null) GameBridge.Notify(toast);
        Guests.Remove(g);
        Avatars.Remove(g.Number);
        try { EquipmentSync.PlayerLeft(g.Number); } catch (Exception e) { Plugin.LogOnce("Equipment, player left: " + e.Message); }
        CloseSession(g.Id);
        if (_saving == g) { _saving = null; _saveAsked = -1f; }
        if (!Guests.Exists(x => x.Linked)) { WorldSync.Stop(); Avatars.Clear(); }
        SendPlayers();
        HostStatus();
    }

    static void HostStatus()
    {
        var names = new List<string>();
        foreach (var g in Guests) if (g.In) names.Add(g.Name);
        Status = names.Count == 0 ? "Hosting. Up to 3 friends can join from their multiplayer window (F7)." : $"In your world: {string.Join(", ", names)}.";
    }

    static void SendPlayers()
    {
        var all = new Dictionary<int, string> { [0] = MyName };
        foreach (var g in Guests) if (g.In) all[g.Number] = g.Name;
        var w = new Writer(MsgPlayers);
        w.Str(JsonConvert.SerializeObject(all));
        foreach (var g in Guests) if (g.In) SendTo(g.Id, w.Bytes(), ChannelReliable, P2PSend.Reliable);
    }

    static void GotPlayers(Dictionary<int, string> now)
    {
        bool first = _players.Count == 0;
        foreach (var kv in _players)
        {
            if (now.ContainsKey(kv.Key) || kv.Key == _myNumber) continue;
            Avatars.Remove(kv.Key);
            GameBridge.Notify($"{kv.Value} left the game.");
        }
        if (!first) foreach (var kv in now) if (!_players.ContainsKey(kv.Key) && kv.Key != _myNumber) GameBridge.Notify($"{kv.Value} joined the game.");
        _players = now;
        if (_entered) GuestStatus();
    }

    static void GuestStatus()
    {
        var names = new List<string>();
        foreach (var kv in _players) if (kv.Key != 0 && kv.Key != _myNumber) names.Add(kv.Value);
        Status = $"In {PeerName}'s world{(names.Count > 0 ? " with " + string.Join(", ", names) : "")}.";
    }

    public static void Tick()
    {
        float now = Time.unscaledTime;
        if (_cleanAt >= 0f && now >= _cleanAt && Mode != Role.Guest && ApSaves.AtMenu)
        {
            _cleanAt = -1f;
            ApSaves.DeleteGuestSave();
        }
        if (!SteamReady) return;
        if (now >= _nextPoll)
        {
            _nextPoll = now + 2f;
            PollFriends();
        }
        if (Mode == Role.None) return;
        AnswerRequests();
        Receive();
        if (Mode == Role.Guest && !_toHost && now >= _nextHello)
        {
            _nextHello = now + 1f;
            var w = new Writer(MsgHello);
            w.Str(Protocol);
            w.Str(Application.version);
            ToHost(w.Bytes(), ChannelReliable, P2PSend.Reliable);
            _hellos++;
            StillJoining(now);
        }
        if (Mode == Role.Host)
        {
            if (now >= _nextSessionLook)
            {
                _nextSessionLook = now + 1f;
                foreach (var g in Guests) if (!g.Linked) Session(g.Id, g.Name);
            }
            DropSilent(now);
        }
        if (Linked)
        {
            if (now >= _nextPing)
            {
                _nextPing = now + 1f;
                if (Mode == Role.Guest) ToHost(new[] { MsgPing }, ChannelState, P2PSend.Unreliable);
                else foreach (var g in Guests) if (g.Linked) SendTo(g.Id, new[] { MsgPing }, ChannelState, P2PSend.Unreliable);
            }
            if (Mode == Role.Host) TickHost(now); else TickGuest();
        }
        if (Linked && InWorld)
        {
            WorldSync.Tick(Mode == Role.Host);
            EquipmentSync.Tick(Mode == Role.Host);
            ElfSync.Tick();
        }
        if (Linked && InWorld && now >= _nextState)
        {
            _nextState = now + 1f / 15f;
            SendState();
        }
        if (_toHost && now - _lastHeard > Timeout) Ended("lost contact with " + PeerName, $"Lost contact with {PeerName}.");
        Avatars.Tick();
    }

    static void DropSilent(float now)
    {
        foreach (var g in Guests.ToArray())
        {
            float quiet = now - g.LastHeard;
            if (g.Linked && quiet > Timeout) Drop(g, "lost contact with " + g.Name, $"Lost contact with {g.Name}.");
            else if (!g.Linked && quiet > 20f) Drop(g, $"{g.Name} never finished joining. {(g.Heard ? "Their game was heard" : "Nothing arrived from them")}, Steam connection: {Session(g.Id, g.Name)}", null);
        }
    }

    static void TickHost(float now)
    {
        if (ApSaves.AtMenu && Guests.Exists(g => g.In))
        {
            Plugin.Logger.LogInfo("Multiplayer: the host went back to the menu");
            Leave();
            Host();
            GameBridge.Notify("Your guests were sent back to their menu.");
            return;
        }
        if (_saving == null) _saving = Guests.Find(g => g.Ready && !g.In && g.Payload == null);
        if (_saving != null && _hostSave == null) PrepareWorld(_saving, now);
        foreach (var g in Guests)
        {
            if (g.Restore != null && g.Payload == null && g.In)
            {
                g.Payload = g.Restore;
                g.Restore = null;
                g.Restoring = true;
                g.Chunks = (g.Payload.Length + ChunkSize - 1) / ChunkSize;
                g.Sent = g.Acked = 0;
                var s = new Writer(MsgSave);
                s.Int(g.Payload.Length);
                SendTo(g.Id, s.Bytes(), ChannelReliable, P2PSend.Reliable);
            }
            while (g.Payload != null && g.Sent < g.Chunks && g.Sent - g.Acked < Window)
            {
                int at = g.Sent * ChunkSize, n = Math.Min(ChunkSize, g.Payload.Length - at);
                var c = new Writer(MsgChunk);
                c.Raw(g.Payload, at, n);
                SendTo(g.Id, c.Bytes(), ChannelReliable, P2PSend.Reliable);
                g.Sent++;
            }
        }
        if (_pendingChecks.Count > 0 && ApSaves.OnMatchingSave)
        {
            foreach (var r in _pendingChecks) ApClient.Check(r);
            _pendingChecks.Clear();
        }
        if (now < _nextAp || !ApClient.Connected || !Guests.Exists(g => g.In)) return;
        _nextAp = now + 1f;
        var items = ApClient.ReceivedItems;
        var done = ApClient.CheckedIds;
        byte[] update = null;
        foreach (var g in Guests)
        {
            if (!g.In || (items.Count == g.ItemsSent && done.Count == g.ChecksSent)) continue;
            g.ItemsSent = items.Count;
            g.ChecksSent = done.Count;
            if (update == null)
            {
                var w = new Writer(MsgAp);
                w.Blob(Zip(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new ApUpdate { Items = items, Checked = done }))));
                update = w.Bytes();
            }
            SendTo(g.Id, update, ChannelReliable, P2PSend.Reliable);
        }
    }

    static void PrepareWorld(Guest g, float now)
    {
        if (!InWorld || !ApSaves.OnMatchingSave)
        {
            Status = $"{g.Name} is waiting: load your AP save and connect.";
            return;
        }
        if (_saveAsked < 0f)
        {
            if (ApSaves.SaveBlocked) { Status = $"{g.Name} is waiting for the game to be able to save."; return; }
            if (WorldSync.On && !WorldSync.Settle()) return;
            _savedBefore = ApSaves.SavedAt;
            _saveAsked = now;
            Status = $"Saving for {g.Name}...";
            Plugin.Logger.LogInfo("Multiplayer: saving the world for " + g.Name);
            if (!WorldSync.On) { WorldSync.Begin(); WorldSync.Flush(); }
            g.Held = new();
            try { ApSaves.SaveNow(); }
            catch (Exception e) { Plugin.Logger.LogError("Multiplayer: save failed: " + (e.InnerException ?? e)); }
            return;
        }
        if (now - _saveAsked < 1f) return;
        bool fresh = ApSaves.SavedAt > _savedBefore;
        if (!fresh)
        {
            if (now - _saveAsked < 10f) return;
            Plugin.Logger.LogWarning("Multiplayer: the game didn't write a save within 10 s, trying again");
            _saveAsked = -1f;
            g.Held = null;
            return;
        }
        byte[] save;
        try { save = ApSaves.ReadActive(); }
        catch (Exception e) { Plugin.LogOnce("Multiplayer: reading the save: " + e.Message); return; }
        var world = new World
        {
            Seed = ApClient.Seed, SlotName = ApClient.SlotName, SlotData = ApClient.SlotDataJson,
            State = JsonConvert.SerializeObject(SaveState.Current), Mode = (int)TwoPixels.BackroomCleaner.GameMode.Current,
            Items = ApClient.ReceivedItems, Checked = ApClient.CheckedIds,
            Mall = Christmas.Now(),
        };
        var head = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(world));
        var all = new byte[4 + head.Length + save.Length];
        BitConverter.GetBytes(head.Length).CopyTo(all, 0);
        head.CopyTo(all, 4);
        save.CopyTo(all, 4 + head.Length);
        g.Payload = Zip(all);
        g.Chunks = (g.Payload.Length + ChunkSize - 1) / ChunkSize;
        g.Sent = g.Acked = 0;
        g.ItemsSent = world.Items.Count;
        g.ChecksSent = world.Checked.Count;
        _saveAsked = -1f;
        _saving = null;
        Status = $"Sending your world to {g.Name}...";
        Plugin.Logger.LogInfo($"Multiplayer: sending {g.Name} the world: save {save.Length} bytes, {g.Payload.Length} bytes packed in {g.Chunks} pieces");
        var w = new Writer(MsgWorld);
        w.Int(g.Payload.Length);
        SendTo(g.Id, w.Bytes(), ChannelReliable, P2PSend.Reliable);
        foreach (var m in g.Held) SendTo(g.Id, m, ChannelReliable, P2PSend.Reliable);
        g.Held = null;
        g.Announced = true;
    }

    static byte[] _hostSave, _sharedSave;
    static int _hostConsumed, _sharedConsumed, _death;
    static bool _following, _needSave, _dismissed, _askedDeath, _incomingIsSave;

    public static bool AwaitingSave => ApClient.Remote && _needSave;

    public static bool OnCaught(string killer, bool started)
    {
        if (_following) return true;
        if (Mode == Role.Host)
        {
            if (!started || !Guests.Exists(g => g.In || g.Announced)) return false;
            Everyone(null, killer);
            return true;
        }
        if (!ApClient.Remote || !_toHost) return false;
        if (!started) return true;
        _askedDeath = _needSave = true;
        _dismissed = false;
        _sharedSave = null;
        WorldSync.Hold();
        var w = new Writer(MsgCaught);
        w.Str(killer);
        ToHost(w.Bytes(), ChannelReliable, P2PSend.Reliable);
        Plugin.Logger.LogInfo($"Multiplayer: caught by {killer}, telling the host");
        return true;
    }

    static void Everyone(Guest who, string killer)
    {
        string name = who == null ? MyName : who.Name;
        _death++;
        if (_hostSave == null)
        {
            _hostConsumed = SaveState.Current.ConsumedAtSave;
            try { _hostSave = ApSaves.ReadActive(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Multiplayer: no save to go back to: " + e.Message); }
        }
        Plugin.Logger.LogInfo($"Multiplayer: {name} was caught by {killer}, everyone goes back to the last save ({_hostSave?.Length ?? 0} bytes, death {_death})");
        ApClient.SendDeath($"{(who == null ? ApClient.SlotName : who.Name)} got caught in the Playrooms.");
        if (_saving != null) { _saving.Held = null; _saving = null; _saveAsked = -1f; }
        byte[] packed = null;
        if (_hostSave != null)
        {
            var head = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new Checkpoint { Death = _death, ConsumedAtSave = _hostConsumed }));
            var all = new byte[4 + head.Length + _hostSave.Length];
            BitConverter.GetBytes(head.Length).CopyTo(all, 0);
            head.CopyTo(all, 4);
            _hostSave.CopyTo(all, 4 + head.Length);
            packed = Zip(all);
        }
        var w = new Writer(MsgDeath);
        w.Int(_death);
        w.Str(name);
        w.Str(killer);
        foreach (var g in Guests)
        {
            if (!g.In && !g.Announced) continue;
            g.Behind = true;
            g.Restore = packed;
            SendTo(g.Id, w.Bytes(), ChannelReliable, P2PSend.Reliable);
        }
        WorldSync.Hold();
        if (who != null && !DieToo(name, killer)) GoBack();
    }

    static TwoPixels.Enemy.EnemyService Enemies()
    {
        foreach (var e in GameBridge.FindAll<TwoPixels.Enemy.EnemyService>()) if (e != null) return e;
        return null;
    }

    static bool DieToo(string name, string killer)
    {
        GameBridge.Notify($"{name} got caught. Everyone goes back to the last save.");
        var es = Enemies();
        if (es == null) return false;
        if (es.IsDeathFlowActive) return true;
        _following = true;
        try
        {
            var noScare = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<Il2CppSystem.Action>>(
                new Action<Il2CppSystem.Action>(done => done?.Invoke()));
            bool ok = es.TriggerDeathFlow(noScare, killer);
            Plugin.Logger.LogInfo($"Multiplayer: dying along with {name}: {ok}");
            return ok;
        }
        catch (Exception e) { Plugin.Logger.LogError("Multiplayer: dying along failed: " + e); return false; }
        finally { _following = false; }
    }

    public static void BeforeRestore()
    {
        if (Mode == Role.Host && _hostSave != null)
        {
            ApSaves.WriteActive(_hostSave);
            SaveState.Current.ConsumedAtSave = _hostConsumed;
            _hostSave = null;
        }
        else if (ApClient.Remote && _needSave)
        {
            _dismissed = true;
            if (_sharedSave == null) return;
            ApSaves.WriteActive(_sharedSave);
            SaveState.Current.ConsumedAtSave = _sharedConsumed;
            _sharedSave = null;
            _needSave = false;
        }
    }

    static void GoBack()
    {
        BeforeRestore();
        ApSaves.RestoreLast();
        ItemHandler.OnDeathReload();
    }

    static void GotSave(byte[] packed)
    {
        var all = Unzip(packed);
        int n = BitConverter.ToInt32(all, 0);
        var c = JsonConvert.DeserializeObject<Checkpoint>(Encoding.UTF8.GetString(all, 4, n));
        if (c.Death != _death || !_needSave) { Plugin.Logger.LogInfo($"Multiplayer: skipped the save of death {c.Death}, now at {_death}"); return; }
        _sharedSave = new byte[all.Length - 4 - n];
        Array.Copy(all, 4 + n, _sharedSave, 0, _sharedSave.Length);
        _sharedConsumed = c.ConsumedAtSave;
        Plugin.Logger.LogInfo($"Multiplayer: got the save to go back to ({_sharedSave.Length} bytes), death screen over {_dismissed}");
    }

    public static void ToAllGuests(string trap)
    {
        if (Mode != Role.Host) return;
        var w = new Writer(MsgTrap);
        w.Str(trap);
        foreach (var g in Guests)
        {
            if (!g.In) continue;
            SendTo(g.Id, w.Bytes(), ChannelReliable, P2PSend.Reliable);
            Plugin.Logger.LogInfo($"Multiplayer: {trap} goes to {g.Name} too");
        }
    }

    public static bool TrapHitsGuest(string trap, string name)
    {
        if (Mode != Role.Host) return false;
        var there = Guests.FindAll(g => g.In && Time.unscaledTime - g.StateAt < 3f);
        int pick = Dice.Next(there.Count + 1);
        if (pick == there.Count) return false;
        var hit = there[pick];
        var w = new Writer(MsgTrap);
        w.Str(trap);
        SendTo(hit.Id, w.Bytes(), ChannelReliable, P2PSend.Reliable);
        Plugin.Logger.LogInfo($"Multiplayer: {name} hits {hit.Name}");
        GameBridge.Notify($"{name} hit {hit.Name}.");
        return true;
    }

    static void TickGuest()
    {
        if (!_readySent)
        {
            if (!ApSaves.AtMenu) { Status = $"Go back to the main menu to enter {PeerName}'s world."; return; }
            _readySent = true;
            Status = $"Waiting for {PeerName}'s world...";
            ToHost(new[] { MsgReady }, ChannelReliable, P2PSend.Reliable);
            Plugin.Logger.LogInfo("Multiplayer: ready for the host's world");
        }
        if (!ApClient.Remote) return;
        if (!_entered)
        {
            if (!ApSaves.InGuestWorld || !GameBridge.InGame) return;
            _entered = true;
            _syncAt = Time.unscaledTime + 5f;
            WorldSync.WatchPicks();
            CloseWindow = true;
            GuestStatus();
            Plugin.Logger.LogInfo("Multiplayer: entered the host's world");
        }
        else if (ApSaves.AtMenu) Leave();
        else if (_syncAt >= 0f)
        {
            if (Time.unscaledTime < _syncAt || (GameBridge.Balls == null && Time.unscaledTime < _syncAt + 60f)) return;
            _syncAt = -1f;
            WorldSync.BeginGuest();
        }
        else if (_needSave && _dismissed && _sharedSave != null) GoBack();
    }

    static void StartWorld(byte[] packed)
    {
        try
        {
            var all = Unzip(packed);
            int n = BitConverter.ToInt32(all, 0);
            var world = JsonConvert.DeserializeObject<World>(Encoding.UTF8.GetString(all, 4, n));
            var save = new byte[all.Length - 4 - n];
            Array.Copy(all, 4 + n, save, 0, save.Length);
            Plugin.Logger.LogInfo($"Multiplayer: got the world: save {save.Length} bytes, {world.Items.Count} items, {world.Checked.Count} checks done");
            ApClient.BeginRemote(world.Seed, world.SlotName, world.SlotData, world.State, world.Items, world.Checked);
            Christmas.Join(world.Mall);
            Status = $"Loading {PeerName}'s world...";
            ApSaves.PlayGuest(save, world.Mode);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Multiplayer: couldn't open the host's world: " + e);
            Leave();
            Status = "Couldn't open the host's world. See LogOutput.log.";
        }
    }

    public static void SendCheck(string gameRef)
    {
        var w = new Writer(MsgCheck);
        w.Str(gameRef);
        ToHost(w.Bytes(), ChannelReliable, P2PSend.Reliable);
        Plugin.Logger.LogInfo($"Multiplayer: check {gameRef} sent to the host");
    }

    static void PollFriends()
    {
        bool full = Guests.Count >= MaxPlayers - 1;
        if (Mode == Role.Host)
        {
            SteamFriends.SetRichPresence(KeyHost, full ? "" : "1");
            SteamFriends.SetRichPresence(KeyVersion, Plugin.Version);
        }
        else if (Mode == Role.Guest && !_toHost) SteamFriends.SetRichPresence(KeyJoin, Peer.ToString());
        Hosts.Clear();
        FriendsPlaying = 0;
        var list = SteamFriends.GetFriends();
        if (list == null) return;
        var en = list.GetEnumerator();
        var it = en.Cast<Il2CppSystem.Collections.IEnumerator>();
        string me = Me.ToString();
        while (it.MoveNext())
        {
            Friend f = en.Current;
            if (!f.IsPlayingThisGame) continue;
            FriendsPlaying++;
            string name = f.Name;
            if (f.GetRichPresence(KeyHost) == "1")
                Hosts.Add(new Hosting { Id = f.Id.Value, Name = name, Version = f.GetRichPresence(KeyVersion) });
            string joins = f.GetRichPresence(KeyJoin);
            Shows(f.Id.Value, name, f.GetRichPresence(KeyHost) == "1" ? "hosting" : string.IsNullOrEmpty(joins) ? "not in multiplayer" : joins == me ? "asking to join you" : "asking to join someone else");
            if (Mode != Role.Host || joins != me) continue;
            LetIn(f.Id.Value, name, "their Steam status");
        }
        string seen = $"{FriendsPlaying} friends in Playrooms, {Hosts.Count} hosting";
        if (seen != _seen) { _seen = seen; Plugin.Logger.LogInfo("Multiplayer: " + seen); }
    }

    static void LetIn(ulong id, string name, string how)
    {
        if (Guests.Exists(g => g.Id == id)) return;
        if (Guests.Count >= MaxPlayers - 1)
        {
            var no = new Writer(MsgRefuse);
            no.Str($"The game is full ({MaxPlayers} players).");
            SendTo(id, no.Bytes(), ChannelReliable, P2PSend.Reliable);
            return;
        }
        byte number = 1;
        while (Guests.Exists(g => g.Number == number)) number++;
        Guests.Add(new Guest { Id = id, Name = name, Number = number, LastHeard = Time.unscaledTime });
        Plugin.Logger.LogInfo($"Multiplayer: {name} wants to join (seen by {how}), accepting as player {number}");
        _sessions.Remove(id);
        if (!SteamNetworking.AcceptP2PSessionWithUser(new SteamId { Value = id })) Plugin.Logger.LogInfo($"Multiplayer: Steam has no connection request from {name} yet");
    }

    static Il2CppSystem.Action<SteamId> _onRequest;
    static readonly List<ulong> _requests = new();

    static void Listen()
    {
        if (_onRequest != null) return;
        try
        {
            _onRequest = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<SteamId>>(
                new Action<SteamId>(id => _requests.Add(id.Value)));
            SteamNetworking.OnP2PSessionRequest = _onRequest;
            Plugin.Logger.LogInfo("Multiplayer: listening for join requests");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Multiplayer: can't listen for join requests, only friends shown as playing can join: " + e.Message); }
    }

    static void AnswerRequests()
    {
        if (_requests.Count == 0) return;
        var ids = _requests.ToArray();
        _requests.Clear();
        if (Mode != Role.Host) return;
        foreach (var id in ids)
        {
            var f = new Friend { Id = new SteamId { Value = id } };
            if (!f.IsFriend) { Plugin.LogOnce($"Multiplayer: ignored a join request from {f.Name}, who isn't a Steam friend"); continue; }
            if (Guests.Exists(g => g.Id == id)) SteamNetworking.AcceptP2PSessionWithUser(new SteamId { Value = id });
            else LetIn(id, f.Name, "their connection request");
        }
    }

    static float _joinAt, _nextJoinLog, _nextSessionLook;
    static int _hellos;
    static readonly Dictionary<ulong, string> _sessions = new(), _shown = new();

    static string Online() { try { return SteamClient.IsLoggedOn ? "yes" : "no"; } catch { return "unknown"; } }

    static void Shows(ulong id, string name, string what)
    {
        if (_shown.TryGetValue(id, out var was) && was == what) return;
        _shown[id] = what;
        Plugin.Logger.LogInfo($"Multiplayer: {name}'s Steam status: {what}");
    }

    static string Session(ulong id, string name) => Session(id, name, out _);

    static string Session(ulong id, string name, out int error)
    {
        error = 0;
        string now;
        try
        {
            var st = new Steamworks.Data.P2PSessionState_t();
            if (!SteamNetworking.Internal.GetP2PSessionState(new SteamId { Value = id }, ref st)) now = "none";
            else
            {
                error = st.P2PSessionError;
                now = (st.ConnectionActive != 0 ? "connected" : st.Connecting != 0 ? "connecting" : "not connected")
                    + (st.UsingRelay != 0 ? " through Steam's relay" : "") + (error != 0 ? $", error {error} ({Reason(error)})" : "");
            }
        }
        catch (Exception e) { Plugin.LogOnce("Multiplayer, connection state: " + e.Message); return "unknown"; }
        if (!_sessions.TryGetValue(id, out var was) || was != now)
        {
            _sessions[id] = now;
            Plugin.Logger.LogInfo($"Multiplayer: Steam connection to {name}: {now}");
        }
        return now;
    }

    static string Reason(int error) => error switch
    {
        1 => "the other player isn't running the game",
        2 => "this account doesn't own the game",
        3 => "the other player isn't connected to Steam",
        4 => "timed out, the other player didn't answer",
        _ => "unknown",
    };

    static void StillJoining(float now)
    {
        string state = Session(Peer, PeerName, out int error);
        float waited = now - _joinAt;
        bool hosting = Hosts.Exists(h => h.Id == Peer);
        if (now >= _nextJoinLog)
        {
            _nextJoinLog = now + (waited < 60f ? 10f : 30f);
            Plugin.Logger.LogInfo($"Multiplayer: no answer from {PeerName} after {waited:0} s ({_hellos} requests sent). Steam connection: {state}. "
                + $"Still hosting: {(hosting ? "yes" : "no")}, Steam online: {Online()}");
        }
        if (waited < 30f) return;
        Status = !hosting ? $"{PeerName} isn't hosting any more. Leave, then try again."
            : error is 3 or 4 ? $"Steam can't reach {PeerName}. Leave and join again."
            : error != 0 ? $"Can't join: {Reason(error)}."
            : $"No answer from {PeerName} yet. Still trying...";
    }

    static string _seen = "";

    public static int FriendsPlaying;

    static void Receive()
    {
        for (int channel = 0; channel <= 1; channel++)
        {
            int guard = 64 * MaxPlayers;
            while (guard-- > 0 && Mode != Role.None && SteamNetworking.IsP2PPacketAvailable(channel))
            {
                uint size = 0;
                var from = new SteamId();
                if (!SteamNetworking.ReadP2PPacket(ReadBuffer, ref size, ref from, channel)) break;
                ulong sender = from.Value;
                var guest = Mode == Role.Host ? Guests.Find(g => g.Id == sender) : null;
                if (size == 0 || (Mode == Role.Host ? guest == null : sender != Peer)) continue;
                var data = new byte[size];
                for (int i = 0; i < size; i++) data[i] = ReadBuffer[i];
                if (guest != null) FromGuest(guest, data);
                else FromHost(data);
            }
        }
    }

    static void FromGuest(Guest g, byte[] data)
    {
        g.LastHeard = Time.unscaledTime;
        if (!g.Heard)
        {
            g.Heard = true;
            Plugin.Logger.LogInfo($"Multiplayer: first packet from {g.Name} (type {data[0]}, {data.Length} bytes)");
        }
        var r = new Reader(data);
        byte type = r.Byte();
        if (!g.Linked && type != MsgHello) return;
        if (type is WorldSync.MsgElves or WorldSync.MsgElfGive)
        {
            if (!g.In || g.Behind) return;
            foreach (var other in Guests) if (other != g && other.In) SendElf(other.Id, data, type == WorldSync.MsgElfGive);
            ElfSync.Handle(data);
            return;
        }
        if (type >= WorldSync.MsgBalls)
        {
            if (g.Behind) return;
            Broadcast(WorldSync.ForOthers(data), g);
            WorldSync.Handle(data);
            return;
        }
        switch (type)
        {
            case MsgHello:
                string build = r.Str(), game = r.Str();
                if (build != Protocol || game != Application.version)
                {
                    string why = build != Protocol
                        ? $"Everyone needs the same PlayroomsAP: the host has {Protocol}, {g.Name} has {build}."
                        : $"Playrooms versions differ: host {Application.version}, {g.Name} {game}.";
                    var no = new Writer(MsgRefuse);
                    no.Str(why);
                    SendTo(g.Id, no.Bytes(), ChannelReliable, P2PSend.Reliable);
                    Plugin.LogOnce("Multiplayer: refused " + g.Name + ". " + why);
                    Status = why;
                    return;
                }
                if (!g.Linked)
                {
                    g.Linked = true;
                    Status = $"Connected to {g.Name}.";
                    Plugin.Logger.LogInfo("Multiplayer: linked with " + g.Name);
                    GameBridge.Notify($"{g.Name} is joining your game.");
                }
                SendTo(g.Id, new[] { MsgWelcome, g.Number }, ChannelReliable, P2PSend.Reliable);
                break;
            case MsgState:
                g.StateAt = Time.unscaledTime;
                data[1] = g.Number;
                foreach (var other in Guests) if (other != g && other.In) SendTo(other.Id, data, ChannelState, P2PSend.UnreliableNoDelay);
                MovePlayer(data);
                break;
            case MsgBye:
                Drop(g, g.Name + " left", $"{g.Name} left the game.");
                break;
            case MsgReady:
                if (_saving == g) { _saving = null; _saveAsked = -1f; }
                g.Ready = true;
                g.In = g.Announced = false;
                g.Payload = g.Restore = null;
                g.Restoring = g.Behind = false;
                g.Held = null;
                break;
            case MsgDeathHeard:
                if (r.Int() == _death) g.Behind = false;
                break;
            case MsgEquipment:
                if (g.In && !g.Behind && _hostSave == null && InWorld) EquipmentSync.FromGuest(g.Number, g.Name, r);
                break;
            case MsgCaught:
                if (!g.Behind && g.In) Everyone(g, r.Str());
                break;
            case MsgAck:
                if (g.Payload == null) return;
                g.Acked++;
                if (g.Restoring)
                {
                    if (g.Acked < g.Chunks) return;
                    g.Payload = null;
                    g.Restoring = false;
                    Plugin.Logger.LogInfo($"Multiplayer: {g.Name} has the save to go back to");
                    return;
                }
                Status = $"Sending your world to {g.Name}... {100 * g.Acked / g.Chunks}%";
                if (g.Acked < g.Chunks) return;
                g.Payload = null;
                g.Ready = false;
                g.In = true;
                CloseWindow = true;
                Plugin.Logger.LogInfo($"Multiplayer: {g.Name} has the world");
                SendPlayers();
                HostStatus();
                break;
            case MsgCheck:
                string gameRef = r.Str();
                Plugin.Logger.LogInfo($"Multiplayer: {g.Name} found {gameRef}");
                _pendingChecks.Add(gameRef);
                ApClient.NoteBought(gameRef);
                break;
        }
    }

    static void MovePlayer(byte[] data)
    {
        if (!InWorld) return;
        var r = new Reader(data);
        r.Byte();
        int player = r.Byte();
        var pos = new Vector3(r.Float(), r.Float(), r.Float());
        Avatars.Update(player, pos, r.Float(), r.Float());
    }

    static void FromHost(byte[] data)
    {
        _lastHeard = Time.unscaledTime;
        var r = new Reader(data);
        byte type = r.Byte();
        if (!_toHost && type is not (MsgWelcome or MsgRefuse)) return;
        if (type is WorldSync.MsgElves or WorldSync.MsgElfGive) { if (InWorld && !_needSave) ElfSync.Handle(data); return; }
        if (type >= WorldSync.MsgBalls) { WorldSync.Handle(data); return; }
        switch (type)
        {
            case MsgWelcome:
                if (_toHost) return;
                _myNumber = r.Byte();
                try { SteamFriends.SetRichPresence(KeyJoin, ""); } catch { }
                _toHost = true;
                Status = $"Connected to {PeerName}.";
                Plugin.Logger.LogInfo($"Multiplayer: linked with {PeerName} as player {_myNumber}");
                GameBridge.Notify($"{PeerName} accepted.");
                break;
            case MsgRefuse:
                if (_toHost) return;
                string reason = r.Str();
                Plugin.Logger.LogWarning("Multiplayer: the host refused: " + reason);
                Leave();
                Status = reason;
                break;
            case MsgState:
                MovePlayer(data);
                break;
            case MsgBye:
                Ended(PeerName + " left", $"{PeerName} left the game.");
                break;
            case MsgPlayers:
                GotPlayers(JsonConvert.DeserializeObject<Dictionary<int, string>>(r.Str()));
                break;
            case MsgDeath:
                _death = r.Int();
                string whoDied = r.Str(), killer = r.Str();
                Plugin.Logger.LogInfo($"Multiplayer: {whoDied} was caught by {killer}, going back to the last save (death {_death})");
                WorldSync.Hold();
                var heard = new Writer(MsgDeathHeard);
                heard.Int(_death);
                ToHost(heard.Bytes(), ChannelReliable, P2PSend.Reliable);
                _sharedSave = null;
                if (_askedDeath) { _askedDeath = false; return; }
                _needSave = true;
                _dismissed = false;
                if (!_entered || !InWorld || !DieToo(whoDied, killer)) _dismissed = true;
                break;
            case MsgEquipment:
                if (ApClient.Remote && InWorld && !_needSave) EquipmentSync.FromHost(r);
                break;
            case MsgSave:
            case MsgWorld:
                _incomingIsSave = type == MsgSave;
                _expected = r.Int();
                _incoming = new byte[_expected];
                _received = 0;
                break;
            case MsgChunk:
                if (_incoming == null) return;
                int n = Math.Min(data.Length - 1, _expected - _received);
                Array.Copy(data, 1, _incoming, _received, n);
                _received += n;
                if (!_incomingIsSave) Status = $"Getting {PeerName}'s world... {100L * _received / _expected}%";
                ToHost(new[] { MsgAck }, ChannelReliable, P2PSend.Reliable);
                if (_received < _expected) return;
                var packed = _incoming;
                _incoming = null;
                if (_incomingIsSave) GotSave(packed);
                else StartWorld(packed);
                break;
            case MsgAp:
                var up = JsonConvert.DeserializeObject<ApUpdate>(Encoding.UTF8.GetString(Unzip(r.Blob())));
                ApClient.SetRemote(up.Items, up.Checked);
                ItemHandler.OnReceived();
                break;
            case MsgTrap:
                if (!ApClient.Remote || !InWorld) return;
                string trap = r.Str();
                Plugin.Logger.LogInfo($"Multiplayer: the host sent us the trap {trap}");
                if (trap.StartsWith("death:")) GameBridge.ReceiveDeath(trap.Substring(6));
                else GameBridge.Trap(trap);
                break;
        }
    }

    static void SendState()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var body = Body();
        var pos = body != null ? body.position : cam.transform.position - new Vector3(0f, 1.6f, 0f);
        var e = cam.transform.eulerAngles;
        var w = new Writer(MsgState);
        w.Byte(_myNumber);
        w.Float(pos.x); w.Float(pos.y); w.Float(pos.z);
        w.Float(e.y); w.Float(e.x);
        var state = w.Bytes();
        if (Mode == Role.Guest) ToHost(state, ChannelState, P2PSend.UnreliableNoDelay);
        else foreach (var g in Guests) if (g.In) SendTo(g.Id, state, ChannelState, P2PSend.UnreliableNoDelay);
    }

    static Rigidbody _body;
    static float _nextBody;

    internal static Rigidbody Body()
    {
        if (_body != null || Time.unscaledTime < _nextBody) return _body;
        _nextBody = Time.unscaledTime + 2f;
        foreach (var c in GameBridge.FindAll<CapsuleCollider>())
            if (c != null && c.gameObject.name == "PlayerBehaviourController" && c.attachedRigidbody != null) { _body = c.attachedRigidbody; break; }
        return _body;
    }

    internal static void SendEquipment(byte[] data, bool reliable)
    {
        int channel = reliable ? ChannelReliable : ChannelState;
        var how = reliable ? P2PSend.Reliable : P2PSend.UnreliableNoDelay;
        if (Mode == Role.Guest) ToHost(data, channel, how);
        else foreach (var g in Guests) if (g.In) SendTo(g.Id, data, channel, how);
    }

    static void SendElf(ulong to, byte[] data, bool reliable) =>
        SendTo(to, data, reliable ? ChannelReliable : ChannelState, reliable ? P2PSend.Reliable : P2PSend.UnreliableNoDelay);

    internal static void SendElves(byte[] data, bool reliable)
    {
        if (Mode == Role.Guest) SendElf(Peer, data, reliable);
        else foreach (var g in Guests) if (g.In) SendElf(g.Id, data, reliable);
    }

    static void ToHost(byte[] data, int channel, P2PSend how) => SendTo(Peer, data, channel, how);

    static void Broadcast(byte[] data, Guest except)
    {
        foreach (var g in Guests)
        {
            if (g == except || !g.Linked) continue;
            if (g.In || g.Announced) SendTo(g.Id, data, ChannelReliable, P2PSend.Reliable);
            else g.Held?.Add(data);
        }
    }

    static void SendTo(ulong id, byte[] data, int channel, P2PSend how)
    {
        if (id == 0) return;
        try
        {
            var arr = new Il2CppStructArray<byte>(data.Length);
            for (int i = 0; i < data.Length; i++) arr[i] = data[i];
            if (!SteamNetworking.SendP2PPacket(new SteamId { Value = id }, arr, data.Length, channel, how))
                Plugin.LogOnce($"Multiplayer: Steam refused a packet of type {data[0]} ({data.Length} bytes)");
        }
        catch (Exception e) { Plugin.LogOnce("Multiplayer send: " + e.Message); }
    }

    internal static byte[] Zip(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(data, 0, data.Length);
        return ms.ToArray();
    }

    internal static byte[] Unzip(byte[] data)
    {
        using var z = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var o = new MemoryStream();
        z.CopyTo(o);
        return o.ToArray();
    }

    internal static void SendReliable(byte[] data)
    {
        if (Mode == Role.Host) Broadcast(data, null);
        else ToHost(data, ChannelReliable, P2PSend.Reliable);
    }

    internal sealed class Writer
    {
        readonly List<byte> _b = new();
        public Writer(byte type) { _b.Add(type); }
        public void Byte(byte v) => _b.Add(v);
        public void Int(int v) => _b.AddRange(BitConverter.GetBytes(v));
        public void Float(float v) => _b.AddRange(BitConverter.GetBytes(v));
        public void Raw(byte[] d, int at, int n) => _b.AddRange(new ArraySegment<byte>(d, at, n));
        public void Blob(byte[] d) { Int(d.Length); _b.AddRange(d); }
        public void Str(string s) => Blob(Encoding.UTF8.GetBytes(s ?? ""));
        public byte[] Bytes() => _b.ToArray();
    }

    internal sealed class Reader
    {
        readonly byte[] _d;
        int _i;
        public Reader(byte[] d) { _d = d; }
        public byte Byte() => _i < _d.Length ? _d[_i++] : (byte)0;
        public int Int()
        {
            if (_i + 4 > _d.Length) return 0;
            int v = BitConverter.ToInt32(_d, _i);
            _i += 4;
            return v;
        }
        public float Float()
        {
            if (_i + 4 > _d.Length) return 0f;
            float v = BitConverter.ToSingle(_d, _i);
            _i += 4;
            return v;
        }
        public byte[] Blob()
        {
            int n = Math.Max(0, Math.Min(Int(), _d.Length - _i));
            var b = new byte[n];
            Array.Copy(_d, _i, b, 0, n);
            _i += n;
            return b;
        }
        public string Str() => Encoding.UTF8.GetString(Blob());
    }
}
