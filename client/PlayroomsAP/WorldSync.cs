using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using TwoPixels.Ball;
using TwoPixels.Room;
using TwoPixels.Services.Skill;
using UnityEngine;

namespace PlayroomsAP;

public static class WorldSync
{
    public const byte MsgBalls = 20, MsgRestore = 21, MsgPit = 22, MsgCash = 23, MsgTotals = 24, MsgDay = 25;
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
        _drift.Clear(); _fullAt.Clear(); _rooms.Clear(); _pits.Clear();
        _sentPicks = _gotPicks = 0;
        _pausedUntil = 0f;
    }

    static bool _held;

    public static void Hold()
    {
        _held = true;
        EquipmentSync.OnReload();
        _out.Clear(); _waiting.Clear(); _picked.Clear(); _pickQueue.Clear(); _pitQueue.Clear(); _pitLate.Clear(); _pitAhead.Clear();
        _drift.Clear(); _fullAt.Clear();
        _dayTarget = -1;
    }

    public static void OnReload()
    {
        if (!_on) return;
        if (Multiplayer.AwaitingSave) { Plugin.Logger.LogInfo("World sync: waiting for the shared save"); return; }
        if (_held && ApClient.Remote) EmptyPockets();
        _held = false;
        EquipmentSync.OnReload();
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
        if (_fullAt.TryGetValue(id, out var next) && now < next) return;
        _fullAt[id] = now + 10f;
        var room = Room(id);
        if (room == null) return;
        var spots = new List<int>();
        foreach (var s in room._ballSpots) if (s != null && s.IsCollected) spots.Add(s.SpotIndex);
        Plugin.Logger.LogInfo($"World sync: sending all {spots.Count} collected balls of {id}");
        for (int at = 0; at < spots.Count || at == 0; at += 8000)
            _out.Add(Picks(id, spots.GetRange(at, Math.Min(8000, spots.Count - at)), answer && at + 8000 >= spots.Count));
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
            ApplyQueues();
            if (now >= _nextSmall) { _nextSmall = now + 0.2f; WatchPitsAndCash(); WatchDay(); }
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

    static int _daySeen = -1, _dayTarget = -1, _dayTries;
    static float _nextDayTry;
    static Vector3 _wakeAt;

    static int Day { get { try { return GameBridge.DayTime != null ? GameBridge.DayTime.CurrentDay : -1; } catch { return -1; } } }

    static void WatchDay()
    {
        int day = Day;
        if (day < 0) return;
        if (_dayTarget >= 0) { FollowDay(day); return; }
        if (day > _daySeen && _daySeen >= 0)
        {
            var body = Multiplayer.Body();
            var pos = body != null ? body.position : Vector3.zero;
            var w = new Multiplayer.Writer(MsgDay);
            w.Int(day);
            w.Float(pos.x); w.Float(pos.y); w.Float(pos.z);
            w.Str(Multiplayer.MyName);
            _out.Add(w.Bytes());
            Plugin.Logger.LogInfo($"World sync: day {_daySeen} -> {day} here, taking the others along");
        }
        _daySeen = day;
    }

    static void StartDay(int day, Vector3 at, string who)
    {
        if (Day >= day) return;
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
            return;
        }
        if (d == null || Time.unscaledTime < _nextDayTry) return;
        _nextDayTry = Time.unscaledTime + 2f;
        if (++_dayTries > 30)
        {
            Plugin.Logger.LogWarning($"World sync: couldn't start day {_dayTarget}, still on day {day}");
            _daySeen = day;
            _dayTarget = -1;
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
        if (data[0] != MsgBalls || data.Length < 5) return data;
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
        if (_pickQueue.Count > 0 || _pitQueue.Count > 0) return;
        foreach (var kv in host.Rooms)
        {
            var room = Room(kv.Key);
            if (room == null || !Persists("room " + kv.Key, kv.Value - room.CollectedBallCount)) continue;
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
        int off = host.Cash - GameBridge.Cash();
        if (!Persists("cash", off)) return;
        Plugin.Logger.LogWarning($"World sync: cash is {GameBridge.Cash()} here, {host.Cash} at the host; using the host's");
        AddCash(off);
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
