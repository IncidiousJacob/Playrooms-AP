using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using TwoPixels.BackroomCleaner;
using TwoPixels.Ball;
using TwoPixels.Room;
using TwoPixels.Services.Skill;
using UnityEngine;

namespace PlayroomsAP;

public static class WorldSync
{
    public const byte MsgBalls = 20, MsgRestore = 21, MsgPit = 22, MsgCash = 23, MsgTotals = 24, MsgDay = 25, MsgMall = 26, MsgMask = 27, MsgNight = 28, MsgElves = 29, MsgElfGive = 30, MsgRainbow = 31;
    const int PicksPerFrame = 400, PitBallsPerFrame = 25;

    class Totals
    {
        public int Cash;
        public Dictionary<string, int> Rooms = new(), Pits = new();
        public int Day = -1, Phase = -1;
        public float Timer, DayLength;
    }

    internal static bool Applying;

    static bool _picks, _on, _flush;
    static readonly List<byte[]> _out = new(), _waiting = new();
    static readonly Dictionary<string, List<int>> _picked = new();
    static readonly Dictionary<string, RoomObject> _rooms = new();
    static readonly Dictionary<string, BallPit> _pits = new();
    static readonly Dictionary<string, int> _roomSeen = new(), _pitSeen = new(), _pitLate = new(), _pitQueue = new(), _pitAhead = new();
    static readonly Queue<(string room, int index)> _pickQueue = new();
    static readonly Dictionary<string, (int diff, int times)> _drift = new();
    static readonly Dictionary<string, (int diff, int asked)> _settled = new();
    static readonly Dictionary<string, float> _fullAt = new();
    static int _cashSeen, _sentPicks, _gotPicks;
    static float _nextSmall, _nextRooms, _nextTotals, _pausedUntil;

    public static void Begin()
    {
        Stop();
        _picks = _on = true;
        Baseline();
        Plugin.Logger.LogInfo($"World sync: watching {_rooms.Count} rooms and {_pits.Count} pits, cash {_cashSeen}");
    }

    public static bool On => _on;

    public static bool Settle()
    {
        if (_held || _pausedUntil > 0f || _waiting.Count > 0 || _pickQueue.Count > 0 || _pitQueue.Count > 0) return false;
        SendPicks();
        WatchPitsAndCash();
        foreach (var m in _out) Multiplayer.SendReliable(m);
        _out.Clear();
        return true;
    }

    public static void BeginGuest()
    {
        _on = true;
        EmptyPockets();
        Baseline();
        Plugin.Logger.LogInfo($"World sync: watching {_rooms.Count} rooms and {_pits.Count} pits, cash {_cashSeen}, {_waiting.Count} changes waiting");
    }

    static void EmptyPockets()
    {
        try
        {
            int carried = GameBridge.Balls.CarriedBalls;
            if (carried > 0) GameBridge.Balls.TransferCarriedBalls(carried, new BallColorTally());
        }
        catch (Exception e) { Plugin.LogOnce("World sync, emptying pockets: " + e.Message); }
    }

    public static void WatchPicks() { _picks = true; _flush = true; }

    public static void Flush() => _flush = true;

    public static void Stop()
    {
        if (_on) Plugin.Logger.LogInfo($"World sync: stopped, {_sentPicks} balls sent, {_gotPicks} received");
        _picks = _on = _flush = _held = false;
        _out.Clear(); _waiting.Clear(); _picked.Clear(); _pickQueue.Clear(); _pitQueue.Clear(); _pitLate.Clear(); _pitAhead.Clear();
        _drift.Clear(); _fullAt.Clear(); _scans.Clear(); _settled.Clear(); _rooms.Clear(); _pits.Clear();
        _sentPicks = _gotPicks = 0;
        _pausedUntil = 0f;
    }

    static bool _held;

    public static void Hold()
    {
        _held = true;
        EquipmentSync.OnReload();
        ElfSync.Reset();
        _out.Clear(); _waiting.Clear(); _picked.Clear(); _pickQueue.Clear(); _pitQueue.Clear(); _pitLate.Clear(); _pitAhead.Clear();
        _drift.Clear(); _fullAt.Clear(); _scans.Clear(); _settled.Clear();
        _dayTarget = -1;
    }

    public static void OnReload()
    {
        if (!_on) return;
        if (Multiplayer.AwaitingSave) { Plugin.Logger.LogInfo("World sync: waiting for the shared save"); return; }
        if (_held && ApClient.Remote) EmptyPockets();
        _held = false;
        EquipmentSync.OnReload();
        ElfSync.Reset();
        _pausedUntil = Time.unscaledTime + 3f;
        Plugin.Logger.LogInfo("World sync: paused while the game reloads its save");
    }

    static void Baseline()
    {
        FindFixtures();
        _roomSeen.Clear(); _pitSeen.Clear();
        foreach (var kv in _rooms) _roomSeen[kv.Key] = kv.Value.CollectedBallCount;
        foreach (var kv in _pits) _pitSeen[kv.Key] = kv.Value.BallAmount;
        _cashSeen = GameBridge.Cash();
        _daySeen = Day;
        _dayTarget = -1;
        _nightSeen = IsNight;
        _announce = _afterReset = _openingSeen = false;
        _apart = 0;
        _stageSeen = Christmas.Stage;
        Christmas.Baseline();
    }

    static void WatchMall()
    {
        var s = Christmas.Changes();
        if (s == null) return;
        if (s.Stage >= 0) _scans.Clear();
        SendPicks();
        var w = new Multiplayer.Writer(MsgMall);
        w.Str(JsonConvert.SerializeObject(s));
        _out.Add(w.Bytes());
    }

    static void FindFixtures()
    {
        _rooms.Clear(); _pits.Clear();
        var rooms = GameBridge.Rooms?.Rooms;
        if (rooms != null) foreach (var r in rooms) if (r != null && !string.IsNullOrEmpty(r.RoomId)) _rooms[r.RoomId] = r;
        foreach (var p in GameBridge.FindAll<BallPit>())
            if (p != null && p.gameObject.scene.IsValid() && !string.IsNullOrEmpty(p.BallPitId)) _pits[p.BallPitId] = p;
    }

    static RoomObject Room(string id)
    {
        if (_rooms.TryGetValue(id, out var r) && r != null) return r;
        FindFixtures();
        return _rooms.TryGetValue(id, out r) ? r : null;
    }

    internal static void Collected(RoomObject room, int index)
    {
        if (!_picks || _held || Applying || room == null) return;
        string id = room.RoomId;
        if (!_picked.TryGetValue(id, out var l)) _picked[id] = l = new List<int>();
        l.Add(index);
        if (_roomSeen.TryGetValue(id, out var n)) _roomSeen[id] = n + 1;
    }

    internal static void Restored(RoomObject room, int index, Vector3 pos, Vector3 vel)
    {
        if (!_on || _held || _pausedUntil > 0f || Applying || room == null) return;
        string id = room.RoomId;
        if (_roomSeen.TryGetValue(id, out var n)) _roomSeen[id] = n - 1;
        SendPicks();
        var w = new Multiplayer.Writer(MsgRestore);
        w.Str(id); w.Int(index);
        w.Float(pos.x); w.Float(pos.y); w.Float(pos.z);
        w.Float(vel.x); w.Float(vel.y); w.Float(vel.z);
        _out.Add(w.Bytes());
    }

    static void SendPicks()
    {
        foreach (var kv in _picked)
            for (int at = 0; at < kv.Value.Count; at += 8000)
                _out.Add(Picks(kv.Key, kv.Value.GetRange(at, Math.Min(8000, kv.Value.Count - at)), false));
        _picked.Clear();
    }

    static byte[] Picks(string room, List<int> spots, bool answer)
    {
        var w = new Multiplayer.Writer(MsgBalls);
        w.Str(room);
        w.Byte(answer ? (byte)1 : (byte)0);
        w.Int(spots.Count);
        foreach (var i in spots) w.Int(i);
        _sentPicks += spots.Count;
        return w.Bytes();
    }

    static void SendWholeRoom(string id, bool answer)
    {
        float now = Time.unscaledTime;
        if (_scans.Exists(s => s.Room == id && s.Bits == null)) return;
        if (_fullAt.TryGetValue(id, out var next) && now < next) return;
        var room = Room(id);
        if (room == null || room._ballSpots == null) return;
        _fullAt[id] = now + (room._ballSpots.Length > 50000 ? 60f : 10f);
        _scans.Add(new Scan { Room = id, Answer = answer });
    }

    class Scan
    {
        public string Room;
        public bool Answer;
        public int At, Base, Found;
        public byte[] Bits, Out;
        public int OutBase = -1;
    }

    const int ScanPerFrame = 12000, MaskBalls = 160000;
    static readonly List<Scan> _scans = new();

    static void RunScans()
    {
        if (_scans.Count == 0) return;
        var s = _scans[0];
        var room = Room(s.Room);
        var spots = room != null ? room._ballSpots : null;
        if (spots == null) { _scans.RemoveAt(0); return; }
        if (s.Bits != null)
        {
            int end = Math.Min(s.Bits.Length * 8, s.At + ScanPerFrame);
            for (; s.At < end; s.At++)
            {
                if ((s.Bits[s.At >> 3] & (1 << (s.At & 7))) == 0) continue;
                int slot = room.SpotSlot(s.Base + s.At);
                if (slot < 0 || slot >= spots.Length) continue;
                var spot = spots[slot];
                if (spot == null || spot.IsCollected) continue;
                _pickQueue.Enqueue((s.Room, s.Base + s.At));
                s.Found++;
            }
            if (s.At < s.Bits.Length * 8) return;
            if (s.Found > 0) Plugin.Logger.LogInfo($"World sync: {s.Found} balls of {s.Room} were missing here");
        }
        else
        {
            int end = Math.Min(spots.Length, s.At + ScanPerFrame);
            for (; s.At < end; s.At++)
            {
                var spot = spots[s.At];
                if (spot == null || !spot.IsCollected) continue;
                int index = spot.SpotIndex, start = index / MaskBalls * MaskBalls;
                if (s.OutBase != start)
                {
                    SendMask(s, false);
                    s.OutBase = start;
                    s.Out = new byte[MaskBalls / 8];
                }
                s.Out[(index - start) >> 3] |= (byte)(1 << ((index - start) & 7));
                s.Found++;
            }
            if (s.At < spots.Length) return;
            Plugin.Logger.LogInfo($"World sync: sent all {s.Found} collected balls of {s.Room}");
            SendMask(s, true);
        }
        _scans.RemoveAt(0);
    }

    static void SendMask(Scan s, bool last)
    {
        if (s.Out == null && !(last && s.Answer)) return;
        var w = new Multiplayer.Writer(MsgMask);
        w.Str(s.Room);
        w.Byte(last && s.Answer ? (byte)1 : (byte)0);
        w.Int(Christmas.Stage);
        w.Int(Math.Max(0, s.OutBase));
        w.Blob(Multiplayer.Zip(s.Out ?? Array.Empty<byte>()));
        _out.Add(w.Bytes());
        s.Out = null;
    }

    public static void Tick(bool host)
    {
        float now = Time.unscaledTime;
        if (_held) return;
        if (_pausedUntil > 0f)
        {
            if (now < _pausedUntil) return;
            _pausedUntil = 0f;
            Baseline();
            Plugin.Logger.LogInfo($"World sync: going on after the reload, day {_daySeen}, cash {_cashSeen}, {_waiting.Count} changes waiting");
        }
        if (_on)
        {
            if (_waiting.Count > 0)
            {
                var held = _waiting.ToArray();
                _waiting.Clear();
                foreach (var m in held) Apply(m);
            }
            RunScans();
            ApplyQueues();
            if (now >= _nextSmall) { _nextSmall = now + 0.2f; WatchPitsAndCash(); WatchDay(); WatchMall(); }
            if (now >= _nextRooms)
            {
                _nextRooms = now + 2f;
                foreach (var kv in _rooms.ToArray())
                {
                    if (kv.Value == null) continue;
                    int count = kv.Value.CollectedBallCount;
                    _roomSeen.TryGetValue(kv.Key, out var seen);
                    if (count > seen) SendWholeRoom(kv.Key, false);
                    _roomSeen[kv.Key] = count;
                }
            }
            if (host && _flush && now >= _nextTotals) { _nextTotals = now + 5f; SendTotals(); }
        }
        if (!_flush) return;
        if (_picked.Count > 0) SendPicks();
        foreach (var m in _out) Multiplayer.SendReliable(m);
        _out.Clear();
    }

    static int _daySeen = -1, _dayTarget = -1, _dayTries, _stageSeen, _apart;
    static bool _nightSeen, _openingSeen, _announce, _afterReset;
    static float _nextDayTry;
    static Vector3 _wakeAt;

    static int Day { get { try { return GameBridge.DayTime != null ? GameBridge.DayTime.CurrentDay : -1; } catch { return -1; } } }

    static bool IsNight { get { var d = GameBridge.DayTime; return d != null && (int)d._phase is 1 or 2; } }

    static void WatchDay()
    {
        int day = Day;
        if (day < 0) return;
        int stage = Christmas.Stage;
        if (stage > _stageSeen) _afterReset = true;
        _stageSeen = stage;
        if (_dayTarget >= 0) { FollowDay(day); return; }
        if (_afterReset && !SeasonalResetSequence.IsRunning)
        {
            _afterReset = false;
            if (IsNight && day == _daySeen) { NewDay(day + 1, "the Mall was reset at night"); return; }
        }
        bool night = IsNight;
        if (night && !_nightSeen && day == _daySeen)
        {
            SendPart(day, true);
            Plugin.Logger.LogInfo($"World sync: night on day {day} here, taking the others along");
        }

        if (!night && _openingSeen && day == _daySeen)
        {
            SendPart(day, false);
            Plugin.Logger.LogInfo("World sync: the opening night is over here, taking the others along");
        }
        _nightSeen = night;
        _openingSeen = night && GameBridge.DayTime.IsOpeningNight;
        if (day > _daySeen && _daySeen >= 0)
        {
            SendDay(day);
            Plugin.Logger.LogInfo($"World sync: day {_daySeen} -> {day} here, taking the others along");
        }
        _daySeen = day;
    }

    public static void SendRainbow(string section, int spot)
    {
        if (!_on) return;
        var w = new Multiplayer.Writer(MsgRainbow);
        w.Str(section);
        w.Int(spot);
        _out.Add(w.Bytes());
    }

    static void SendPart(int day, bool night)
    {
        var w = new Multiplayer.Writer(MsgNight);
        w.Int(day);
        w.Int(night ? 1 : 0);
        _out.Add(w.Bytes());
    }

    static void SendDay(int day, bool takeAlong = true)
    {
        var body = takeAlong ? Multiplayer.Body() : null;
        var pos = body != null ? body.position : Vector3.zero;
        var w = new Multiplayer.Writer(MsgDay);
        w.Int(day);
        w.Float(pos.x); w.Float(pos.y); w.Float(pos.z);
        w.Str(Multiplayer.MyName);
        _out.Add(w.Bytes());
    }

    static void NewDay(int day, string why)
    {
        Plugin.Logger.LogInfo($"World sync: starting day {day} for everyone, as {why}");
        _dayTarget = day;
        _dayTries = 0;
        _nextDayTry = 0f;
        _wakeAt = Vector3.zero;
        _announce = true;
    }

    static void StartNight(int day, string why)
    {
        var d = GameBridge.DayTime;
        if (d == null || day != Day || _dayTarget >= 0 || (int)d._phase != 0) return;
        Plugin.Logger.LogInfo($"World sync: night on day {day}, as {why}");
        d._timer = Math.Max(d._timer, d._currentDayDuration);
    }

    static void StartMorning(int day, string why)
    {
        var d = GameBridge.DayTime;
        if (d == null || day != Day || _dayTarget >= 0 || !IsNight) return;
        Plugin.Logger.LogInfo($"World sync: daytime on day {day}, as {why}");
        if (d.IsOpeningNight) d.WakeUp();
        else d.EnterPhase(TwoPixels.DayTime.DayTimeService.CyclePhase.ToDay, new Il2CppSystem.Nullable<TwoPixels.DayTime.DayTimeType>(TwoPixels.DayTime.DayTimeType.Day));
        _nightSeen = IsNight;
        _openingSeen = false;
    }

    static void StartDay(int day, Vector3 at, string who)
    {
        if (Day >= day) return;
        _announce = false;
        _dayTarget = day;
        _dayTries = 0;
        _nextDayTry = 0f;
        _wakeAt = at;
        GameBridge.Notify($"{who} started day {day}.");
    }

    static void FollowDay(int day)
    {
        var d = GameBridge.DayTime;
        if (day >= _dayTarget)
        {
            Plugin.Logger.LogInfo($"World sync: followed to day {day}");
            _daySeen = day;
            _dayTarget = -1;
            _nightSeen = IsNight;
            if (_announce) SendDay(day, false);
            _announce = false;
            return;
        }
        if (d == null || Time.unscaledTime < _nextDayTry) return;
        _nextDayTry = Time.unscaledTime + 2f;
        if (++_dayTries > 30)
        {
            Plugin.Logger.LogWarning($"World sync: couldn't start day {_dayTarget}, still on day {day}");
            _daySeen = day;
            _dayTarget = -1;
            _announce = false;
            return;
        }
        var body = Multiplayer.Body();
        if (_dayTries == 1 && body != null && _wakeAt != Vector3.zero)
        {
            body.position = _wakeAt;
            body.transform.position = _wakeAt;
            body.linearVelocity = Vector3.zero;
        }
        string before = $"{d.CurrentDayTime} phase {(int)d._phase}{(d.IsTransitioning ? " (changing)" : "")}{(d._newDayHeld ? " (held)" : "")}";

        bool night = _dayTries % 2 == 0 && d.CurrentDayTime == TwoPixels.DayTime.DayTimeType.Day && !d.IsTransitioning;
        try { if (night) d.BeginNightNow(); else d.WakeUp(); }
        catch (Exception e) { Plugin.LogOnce("World sync, new day: " + e.Message); }
        Plugin.Logger.LogInfo($"World sync: {(night ? "BeginNightNow" : "WakeUp")} on day {day}, {before} -> day {Day}, {d.CurrentDayTime} phase {(int)d._phase}");
    }

    static void FollowClock(Totals host)
    {
        var d = GameBridge.DayTime;

        bool night = host.Phase is 1 or 2;
        if (d == null || host.Day != Day || _dayTarget >= 0 || night == IsNight) _apart = 0;
        else if (++_apart >= 2)
        {
            _apart = 0;
            if (night) StartNight(host.Day, "it is night at the host");
            else if (!d.IsPrologue) StartMorning(host.Day, "it is day at the host");
        }
        if (d == null || host.Day != Day || host.Phase != (int)d._phase || Math.Abs(host.Timer - d._timer) < 2f) return;
        Plugin.LogOnce($"World sync: clock {d._timer:0.0} set to the host's {host.Timer:0.0}");
        d._currentDayDuration = host.DayLength;
        d._timer = host.Timer;
    }

    static void WatchPitsAndCash()
    {
        foreach (var kv in _pits)
        {
            if (kv.Value == null) continue;
            int amount = kv.Value.BallAmount;
            if (!_pitSeen.TryGetValue(kv.Key, out var seen)) { _pitSeen[kv.Key] = amount; continue; }
            if (amount == seen) continue;
            _pitSeen[kv.Key] = amount;
            int more = amount - seen;

            if (more > 0 && _pitLate.TryGetValue(kv.Key, out var late) && late > 0)
            {
                int mine = Math.Min(more, late);
                _pitLate[kv.Key] = late - mine;
                more -= mine;
            }
            if (more <= 0) continue;
            var w = new Multiplayer.Writer(MsgPit);
            w.Str(kv.Key); w.Int(more);
            _out.Add(w.Bytes());
        }
        int cash = GameBridge.Cash();
        if (cash == _cashSeen) return;
        var c = new Multiplayer.Writer(MsgCash);
        c.Int(cash - _cashSeen);
        _out.Add(c.Bytes());
        _cashSeen = cash;
    }

    static void SendTotals()
    {
        var t = new Totals { Cash = GameBridge.Cash() };
        foreach (var kv in _rooms) if (kv.Value != null) t.Rooms[kv.Key] = kv.Value.CollectedBallCount;
        foreach (var kv in _pits) if (kv.Value != null) t.Pits[kv.Key] = kv.Value.BallAmount;
        var d = GameBridge.DayTime;
        if (d != null) { t.Day = Day; t.Phase = (int)d._phase; t.Timer = d._timer; t.DayLength = d._currentDayDuration; }
        var w = new Multiplayer.Writer(MsgTotals);
        w.Str(JsonConvert.SerializeObject(t));
        _out.Add(w.Bytes());
    }

    public static void Handle(byte[] data)
    {
        if (_on && !_held && _pausedUntil <= 0f) Apply(data);
        else if (data[0] != MsgTotals) _waiting.Add(data);
    }

    public static byte[] ForOthers(byte[] data)
    {
        if (data[0] is not (MsgBalls or MsgMask) || data.Length < 5) return data;
        int at = 5 + BitConverter.ToInt32(data, 1);
        if (at < 5 || at >= data.Length || data[at] == 0) return data;
        var copy = (byte[])data.Clone();
        copy[at] = 0;
        return copy;
    }

    static void Apply(byte[] data)
    {
        var r = new Multiplayer.Reader(data);
        switch (r.Byte())
        {
            case MsgBalls:
                string room = r.Str();
                bool answer = r.Byte() == 1;
                int n = r.Int();
                for (int i = 0; i < n; i++) _pickQueue.Enqueue((room, r.Int()));
                if (answer) SendWholeRoom(room, false);
                break;
            case MsgMask:
                string masked = r.Str();
                bool reply = r.Byte() == 1;
                int stage = r.Int(), from = r.Int();
                if (stage != Christmas.Stage) break;
                var bits = Multiplayer.Unzip(r.Blob());
                if (bits.Length > 0) _scans.Add(new Scan { Room = masked, Base = from, Bits = bits });
                if (reply) SendWholeRoom(masked, false);
                break;
            case MsgMall:
                _scans.Clear();
                while (_pickQueue.Count > 0) ApplyPick();
                Christmas.Follow(JsonConvert.DeserializeObject<Christmas.Shared>(r.Str()));
                foreach (var kv in _rooms) if (kv.Value != null) _roomSeen[kv.Key] = kv.Value.CollectedBallCount;
                break;
            case MsgRestore:
                while (_pickQueue.Count > 0) ApplyPick();
                var back = Room(r.Str());
                int spot = r.Int();
                var pos = new Vector3(r.Float(), r.Float(), r.Float());
                var vel = new Vector3(r.Float(), r.Float(), r.Float());
                if (back == null) return;
                Applying = true;
                try { back.RestoreCollectedBall(spot, pos, vel); }
                catch (Exception e) { Plugin.LogOnce("World sync, restoring a ball: " + e.Message); }
                finally { Applying = false; }
                _roomSeen[back.RoomId] = back.CollectedBallCount;
                break;
            case MsgPit:
                string pit = r.Str();
                int balls = r.Int();
                if (_pitAhead.TryGetValue(pit, out var ahead))
                {
                    int skip = Math.Min(ahead, balls);
                    balls -= skip;
                    if (skip == ahead) _pitAhead.Remove(pit); else _pitAhead[pit] = ahead - skip;
                    if (balls == 0) break;
                }
                _pitQueue[pit] = (_pitQueue.TryGetValue(pit, out var q) ? q : 0) + balls;
                break;
            case MsgCash:
                AddCash(r.Int());
                break;
            case MsgDay:
                StartDay(r.Int(), new Vector3(r.Float(), r.Float(), r.Float()), r.Str());
                break;
            case MsgRainbow:
                string section = r.Str();
                SaveState.Current.RainbowSpots[section] = r.Int();
                SaveState.Save();
                Plugin.Logger.LogInfo($"Rainbow Hunt: {section} Rainbow Ball is spot {SaveState.Current.RainbowSpots[section]}, from the host");
                break;
            case MsgNight:
                int partDay = r.Int();
                if (r.Int() != 0) StartNight(partDay, "it became night for another player");
                else StartMorning(partDay, "another player's opening night is over");
                break;
            case MsgTotals:
                Compare(JsonConvert.DeserializeObject<Totals>(r.Str()));
                break;
        }
    }

    static void ApplyQueues()
    {
        for (int i = 0; i < PicksPerFrame && _pickQueue.Count > 0; i++) ApplyPick();
        if (_pitQueue.Count == 0) return;
        int budget = PitBallsPerFrame;
        foreach (var id in _pitQueue.Keys.ToArray())
        {
            if (_pitQueue[id] > 200 && _pits.TryGetValue(id, out var shaft) && shaft != null && shaft.IsEndless)
            {
                WatchPitsAndCash();
                int rest = _pitQueue[id] - 100;
                shaft.BallAmount += rest;
                _pitSeen[id] = shaft.BallAmount;
                _pitQueue[id] = 100;
            }
            int n = Math.Min(budget, _pitQueue[id]);
            if (n <= 0) continue;
            budget -= n;
            FillPit(id, n);
            if ((_pitQueue[id] -= n) <= 0) _pitQueue.Remove(id);
        }
    }

    static void ApplyPick()
    {
        var (id, index) = _pickQueue.Dequeue();
        var room = Room(id);
        if (room == null) { Plugin.LogOnce("World sync: no room " + id); return; }
        Applying = true;
        try
        {
            int slot = room.SpotSlot(index);
            var spots = room._ballSpots;
            if (slot < 0 || spots == null || slot >= spots.Length) return;
            var spot = spots[slot];
            if (spot == null || spot.IsCollected) return;
            if (spot.SpotIndex != index) { Plugin.LogOnce($"World sync: spot {index} of {id} is spot {spot.SpotIndex} here"); return; }
            var ball = spot.Instance;
            if (ball != null) GameBridge.Balls.ReleaseBallInstance(ball); else GameBridge.Balls.RemoveDormant(spot);
            spot.OnBallCollected();
            _gotPicks++;
        }
        catch (Exception e) { Plugin.LogOnce("World sync, removing a ball: " + e.Message); }
        finally
        {
            Applying = false;
            _roomSeen[id] = room.CollectedBallCount;
        }
    }

    static void FillPit(string id, int n)
    {
        if (!_pits.TryGetValue(id, out var pit) || pit == null)
        {
            FindFixtures();
            if (!_pits.TryGetValue(id, out pit)) { Plugin.LogOnce("World sync: no pit " + id); return; }
        }

        WatchPitsAndCash();
        int before = pit.BallAmount, cash = GameBridge.Cash();
        Applying = true;
        try
        {
            for (int i = 0; i < n; i++)
                if (!pit.OnCountDelivered(BallDepositChannel.Robot, GameBridge.Balls.GetRandomColorIndex())) break;
        }
        catch (Exception e) { Plugin.LogOnce("World sync, filling a pit: " + e.Message); }
        finally { Applying = false; }
        int now = pit.BallAmount, paid = GameBridge.Cash() - cash;
        _pitSeen[id] = now;
        if (now - before < n && !pit.IsFull) _pitLate[id] = (_pitLate.TryGetValue(id, out var l) ? l : 0) + n - (now - before);
        if (paid != 0) { Plugin.LogOnce($"World sync: a remote deposit paid {paid} here, taken back"); _cashSeen += paid; AddCash(-paid); }
    }

    static void AddCash(int amount)
    {
        if (amount == 0) return;
        int before = GameBridge.Cash();
        _cashSeen += amount;
        if (amount > 0) GameBridge.GrantCash(amount);
        else GameBridge.SpendCash(Math.Min(-amount, before));
        if (GameBridge.Cash() != before + amount)
        {
            Plugin.LogOnce($"World sync: cash went {before} -> {GameBridge.Cash()} instead of by {amount}");
            _cashSeen += GameBridge.Cash() - (before + amount);
        }
        GameBridge.RefreshCashHud();
    }

    static bool Persists(string what, int diff)
    {
        _drift.TryGetValue(what, out var last);
        if (diff == 0) { _drift.Remove(what); return false; }
        int times = last.diff == diff ? last.times + 1 : 1;
        _drift[what] = (diff, times);
        if (times < 3) return false;
        _drift.Remove(what);
        return true;
    }

    static void Compare(Totals host)
    {
        FollowClock(host);
        if (_pickQueue.Count > 0 || _pitQueue.Count > 0 || _scans.Count > 0) return;
        foreach (var kv in host.Rooms)
        {
            var room = Room(kv.Key);
            if (room == null) continue;
            int off = kv.Value - room.CollectedBallCount;

            if (_settled.TryGetValue(kv.Key, out var done) && done.diff == off && done.asked >= 2) continue;
            if (!Persists("room " + kv.Key, off)) continue;
            _settled[kv.Key] = (off, done.diff == off ? done.asked + 1 : 1);
            if (_settled[kv.Key].asked == 2) Plugin.Logger.LogInfo($"World sync: leaving {kv.Key} at a difference of {off}");
            Plugin.Logger.LogWarning($"World sync: {kv.Key} has {room.CollectedBallCount} balls collected here, {kv.Value} at the host; comparing");
            SendWholeRoom(kv.Key, true);
        }
        foreach (var kv in host.Pits)
        {
            if (!_pits.TryGetValue(kv.Key, out var pit) || pit == null) continue;
            int diff = kv.Value - pit.BallAmount;
            if (diff >= 0) _pitAhead.Remove(kv.Key);
            if (!Persists("pit " + kv.Key, diff)) continue;
            Plugin.Logger.LogWarning($"World sync: pit {kv.Key} has {pit.BallAmount} here, {kv.Value} at the host");
            if (diff > 0) _pitQueue[kv.Key] = diff;
            else _pitAhead[kv.Key] = -diff;
        }
        int cash = host.Cash - GameBridge.Cash();
        if (!Persists("cash", cash)) return;
        Plugin.Logger.LogWarning($"World sync: cash is {GameBridge.Cash()} here, {host.Cash} at the host; using the host's");
        AddCash(cash);
    }
}

[HarmonyPatch(typeof(RoomObject), nameof(RoomObject.NotifyBallCollected))]
static class SyncCollectedPatch
{
    static void Postfix(RoomObject __instance, int index) => WorldSync.Collected(__instance, index);
}

[HarmonyPatch(typeof(RoomObject), nameof(RoomObject.RestoreCollectedBall))]
static class SyncRestoredPatch
{
    static void Postfix(RoomObject __instance, int index, Vector3 position, Vector3 velocity, bool __result)
    {
        if (__result) WorldSync.Restored(__instance, index, position, velocity);
    }
}

[HarmonyPatch(typeof(SkillService), nameof(SkillService.GrantCurrency))]
static class SyncNoDoublePayPatch
{
    static bool Prefix() => !WorldSync.Applying;
}
