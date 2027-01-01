using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TwoPixels.BackroomCleaner;
using UnityEngine;

namespace PlayroomsAP;

public static class ElfSync
{
    class Copy
    {
        public SeasonalElf Elf;
        public int Owner;
        public Vector3 Pos;
        public float Yaw, Speed, AnimSpeed = 1f, Heard;
        public int Mode;
        public string State = "";
    }

    class Own
    {
        public SeasonalElf Elf;
        public int Id;
        public float Since, CloserSince = -1f;
    }

    const float Every = 0.1f, Forget = 3f;
    static readonly Dictionary<int, Copy> _copies = new();
    static readonly Dictionary<IntPtr, Own> _own = new();
    static readonly HashSet<IntPtr> _isCopy = new();
    static float _next;
    static int _made, _empty;

    static bool Sharing => Christmas.On && Multiplayer.Playing && GameBridge.InGame;

    internal static bool HostsElves => ApClient.Remote && Christmas.On;
    internal static bool IsCopy(IntPtr p) => _isCopy.Count > 0 && _isCopy.Contains(p);

    public static void Reset()
    {
        foreach (var id in _copies.Keys.ToList()) Remove(id);
        _copies.Clear();
        _isCopy.Clear();
        _own.Clear();
        _empty = 0;
    }

    public static void Tick()
    {
        if (!Sharing)
        {
            if (_copies.Count > 0 || _own.Count > 0) Reset();
            return;
        }
        var night = SeasonalEventNight.Instance;
        if (night == null) return;
        float now = Time.unscaledTime;
        foreach (var id in _copies.Keys.ToList())
        {
            var c = _copies[id];
            if (c.Elf == null || now - c.Heard > Forget) { Remove(id); continue; }
            try { Move(c); } catch (Exception e) { Plugin.LogOnce("Elves, copy: " + e.Message); }
        }
        if (now < _next) return;
        _next = now + Every;
        FindOwn(night);
        foreach (var o in _own.Values.ToList()) PassOn(night, o, now);
        Send();
    }

    static void FindOwn(SeasonalEventNight night)
    {
        var there = new HashSet<IntPtr>();
        var list = night._elves;
        if (list != null)
            for (int i = 0; i < list.Count; i++)
            {
                var elf = list[i];
                if (elf == null || IsCopy(elf.Pointer)) continue;
                there.Add(elf.Pointer);
                if (_own.ContainsKey(elf.Pointer)) continue;
                var o = new Own { Elf = elf, Id = Multiplayer.MyNumber * 100000 + ++_made, Since = Time.unscaledTime };
                _own[elf.Pointer] = o;
                Plugin.Logger.LogInfo($"Elves: sharing elf {o.Id}{(ElfTrap.Is(elf) ? " of the Elf Trap" : "")}");
            }
        foreach (var p in _own.Keys.ToList()) if (!there.Contains(p)) _own.Remove(p);
    }

    static float Far(Vector3 a, Vector3 b)
    {
        var d = a - b;
        d.y *= 2f;
        return d.magnitude;
    }

    static void PassOn(SeasonalEventNight night, Own o, float now)
    {
        var elf = o.Elf;
        if (ElfTrap.Is(elf) || elf.IsCatching || elf.IsChasing || elf._mode == SeasonalElf.Mode.Emerge || now - o.Since < 4f) { o.CloserSince = -1f; return; }
        var at = elf.transform.position;
        var body = Multiplayer.Body();
        float mine = body != null && night.IsInMall(body.position) ? Far(at, body.position) : float.MaxValue, best = mine - 5f;
        int to = -1;
        foreach (var (player, pos) in Avatars.Positions())
        {
            if (!night.IsInMall(pos)) continue;
            float far = Far(at, pos);
            if (far >= best) continue;
            best = far;
            to = player;
        }
        if (to < 0) { o.CloserSince = -1f; return; }
        if (o.CloserSince < 0f) o.CloserSince = now;
        if (now - o.CloserSince < 1f) return;

        bool going = elf._mode == SeasonalElf.Mode.Investigate;
        var w = new Multiplayer.Writer(WorldSync.MsgElfGive);
        w.Int(o.Id); w.Int(to);
        w.Byte((byte)((going ? 1 : 0) | (elf._scareOnly ? 2 : 0)));
        w.Float(at.x); w.Float(at.y); w.Float(at.z); w.Float(elf.transform.eulerAngles.y);
        w.Float(elf._target.x); w.Float(elf._target.y); w.Float(elf._target.z);
        Multiplayer.SendElves(w.Bytes(), true);
        _own.Remove(elf.Pointer);
        night._elves.Remove(elf);
        var c = new Copy { Elf = elf, Owner = to, Pos = at, Yaw = elf.transform.eulerAngles.y, Heard = now, Mode = (int)elf._mode, State = elf._animationState ?? "" };
        Freeze(elf);
        _copies[o.Id] = c;
        Plugin.Logger.LogInfo($"Elves: elf {o.Id} is player {to}'s now");
    }

    static void Freeze(SeasonalElf elf)
    {
        _isCopy.Add(elf.Pointer);
        try { elf.EndCall(); } catch { }
        elf.StopAllCoroutines();
        if (elf._agent != null) elf._agent.enabled = false;
    }

    static void Send()
    {
        if (_own.Count == 0 && ++_empty > 5) return;
        if (_own.Count > 0) _empty = 0;
        var w = new Multiplayer.Writer(WorldSync.MsgElves);
        w.Int(Multiplayer.MyNumber);
        w.Byte((byte)_own.Count);
        foreach (var o in _own.Values)
        {
            var t = o.Elf.transform;
            var p = t.position;
            var a = o.Elf.animator;
            w.Int(o.Id);
            w.Float(p.x); w.Float(p.y); w.Float(p.z); w.Float(t.eulerAngles.y);
            w.Float(a != null ? a.GetFloat(SeasonalElf.SpeedParameter) : 0f);
            w.Float(a != null ? a.speed : 1f);
            w.Byte((byte)o.Elf._mode);
            w.Str(o.Elf._animationState ?? "");
        }
        Multiplayer.SendElves(w.Bytes(), false);
    }

    internal static void Handle(byte[] data)
    {
        if (!Sharing) return;
        var night = SeasonalEventNight.Instance;
        if (night == null) return;
        var r = new Multiplayer.Reader(data);
        if (r.Byte() == WorldSync.MsgElfGive) { Given(night, r); return; }
        int owner = r.Int(), count = r.Byte();
        float now = Time.unscaledTime;
        var there = new HashSet<int>();
        for (int i = 0; i < count; i++)
        {
            int id = r.Int();
            var pos = new Vector3(r.Float(), r.Float(), r.Float());
            float yaw = r.Float(), speed = r.Float(), anim = r.Float();
            int mode = r.Byte();
            string state = r.Str();
            there.Add(id);
            if (_own.Values.Any(o => o.Id == id)) continue;
            if (!_copies.TryGetValue(id, out var c))
            {
                var elf = Make(night, pos, yaw);
                if (elf == null) continue;
                _copies[id] = c = new Copy { Elf = elf, Owner = owner };
                Plugin.Logger.LogInfo($"Elves: showing player {owner}'s elf {id}");
            }
            if (c.Owner != owner)
            {
                if (now - c.Heard < 1f) continue;
                c.Owner = owner;
            }
            if (c.Mode != mode && c.Elf != null)
                try
                {
                    if (mode == (int)SeasonalElf.Mode.Chase) c.Elf.Speak(c.Elf.spottedClips);
                    else if (c.Mode == (int)SeasonalElf.Mode.Chase && mode == (int)SeasonalElf.Mode.Search) c.Elf.Speak(c.Elf.lostClips);
                }
                catch (Exception e) { Plugin.LogOnce("Elves, voice: " + e.Message); }
            c.Pos = pos; c.Yaw = yaw; c.Speed = speed; c.AnimSpeed = anim; c.Mode = mode; c.Heard = now;
            if (state != "" && state != c.State && c.Elf != null && c.Elf.animator != null) c.Elf.animator.CrossFadeInFixedTime(state, c.Elf.stateFade);
            c.State = state;
        }
        foreach (var id in _copies.Keys.ToList())
            if (_copies[id].Owner == owner && !there.Contains(id) && now - _copies[id].Heard > 0.3f) Remove(id);
    }

    static SeasonalElf Make(SeasonalEventNight night, Vector3 pos, float yaw)
    {
        try
        {
            var go = UnityEngine.Object.Instantiate(night.elfPrefab.gameObject, pos, Quaternion.Euler(0f, yaw, 0f));
            var elf = go.GetComponent<SeasonalElf>();
            elf._night = night;
            Freeze(elf);
            if (!go.activeSelf) go.SetActive(true);
            return elf;
        }
        catch (Exception e) { Plugin.LogOnce("Elves, making a copy: " + e); return null; }
    }

    static void Given(SeasonalEventNight night, Multiplayer.Reader r)
    {
        int id = r.Int(), to = r.Int(), flags = r.Byte();
        var pos = new Vector3(r.Float(), r.Float(), r.Float());
        float yaw = r.Float();
        var target = new Vector3(r.Float(), r.Float(), r.Float());
        _copies.TryGetValue(id, out var c);
        if (to != Multiplayer.MyNumber)
        {
            if (c != null) { c.Owner = to; c.Heard = Time.unscaledTime; }
            return;
        }
        var elf = c?.Elf;
        if (elf == null) elf = Make(night, pos, yaw);
        if (elf == null) return;
        _copies.Remove(id);
        _isCopy.Remove(elf.Pointer);
        elf.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        if (elf.animator != null) elf.animator.speed = 1f;
        elf._agent.enabled = true;
        elf._agent.Warp(pos);
        elf.Setup(night, null, (flags & 2) != 0);
        if (!night._elves.Contains(elf)) night._elves.Add(elf);
        elf._target = target;
        elf.Enter((flags & 1) != 0 ? SeasonalElf.Mode.Investigate : SeasonalElf.Mode.Patrol);
        _own[elf.Pointer] = new Own { Elf = elf, Id = id, Since = Time.unscaledTime };
        _empty = 0;
        Plugin.Logger.LogInfo($"Elves: elf {id} is ours now, {(flags & 1) != 0} investigating, on the floor mesh {elf._agent.isOnNavMesh}");
    }

    static void Move(Copy c)
    {
        var t = c.Elf.transform;
        float k = (t.position - c.Pos).sqrMagnitude > 25f ? 1f : 1f - Mathf.Exp(-12f * Time.deltaTime);
        t.SetPositionAndRotation(Vector3.Lerp(t.position, c.Pos, k), Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, c.Yaw, 0f), k));
        var a = c.Elf.animator;
        if (a != null)
        {
            a.SetFloat(SeasonalElf.SpeedParameter, c.Speed, 0.12f, Time.deltaTime);
            a.speed = c.AnimSpeed;
        }
        c.Elf.DampAcrossStoreys();
        if (c.Mode is (int)SeasonalElf.Mode.Patrol or (int)SeasonalElf.Mode.Search) c.Elf.UpdateIdleVoice();
    }

    static void Remove(int id)
    {
        if (!_copies.TryGetValue(id, out var c)) return;
        _copies.Remove(id);
        if (c.Elf is null) return;
        _isCopy.Remove(c.Elf.Pointer);
        if (c.Elf != null) UnityEngine.Object.Destroy(c.Elf.gameObject);
    }
}

[HarmonyPatch(typeof(SeasonalElf), nameof(SeasonalElf.Update))]
static class ElfCopyPatch
{
    static bool Prefix(SeasonalElf __instance) => !ElfSync.IsCopy(__instance.Pointer);
}

[HarmonyPatch(typeof(SeasonalEventNight), nameof(SeasonalEventNight.SpawnElves))]
static class ElfSpawnPatch
{
    static bool Prefix()
    {
        if (!ElfSync.HostsElves) return true;
        Plugin.Logger.LogInfo("Elves: this night's elves come from the host");
        return false;
    }
}

[HarmonyPatch(typeof(SeasonalGingerbreadSwarm), nameof(SeasonalGingerbreadSwarm.TryCall))]
static class GingerbreadCallLog
{
    static void Postfix(SeasonalGingerbreadSwarm __instance, bool __result)
    {
        try
        {
            var room = GameBridge.Rooms != null ? GameBridge.Rooms.PlayerRoom : null;
            Plugin.Logger.LogInfo($"Gingerbread men: called, came {__result}. Owned {SeasonalGingerbread.FoundCount}, out {__instance.OwnFigures}, "
                + $"at home {SeasonalGingerbreadPocket.IsHome}, room {(room != null ? room.name : "none")}, wait {__instance._cooldownRemaining:0.0} s");
        }
        catch (Exception e) { Plugin.LogOnce("Gingerbread men, log: " + e.Message); }
    }
}

[HarmonyPatch(typeof(SeasonalGingerbreadSwarm), nameof(SeasonalGingerbreadSwarm.Update))]
static class GingerbreadKeyCheck
{
    static float _next;
    static string _was;

    static void Postfix(SeasonalGingerbreadSwarm __instance)
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        if (!Christmas.On || !Multiplayer.Playing || !__instance.IsAvailable) return;
        try
        {
            var action = __instance._callAction;
            string now = action == null ? "no action found" : $"{action.name}, listening {action.enabled}, keys {string.Join(" ", action.bindings.ToArray().Select(b => b.effectivePath))}";
            if (now != _was) { _was = now; Plugin.Logger.LogInfo("Gingerbread men, call key: " + now); }
            if (action == null || action.enabled || action.actionMap == null || !action.actionMap.enabled) return;
            action.Enable();
            Plugin.Logger.LogInfo("Gingerbread men: the call key was off, turned on");
        }
        catch (Exception e) { Plugin.LogOnce("Gingerbread men, call key: " + e.Message); }
    }
}
