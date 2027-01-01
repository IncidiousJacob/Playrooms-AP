using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TwoPixels.Ball;
using TwoPixels.Player;
using UnityEngine;

namespace PlayroomsAP;

public static class EquipmentSync
{
    const byte SubStream = 0, SubHeld = 1, SubTake = 2, SubRelease = 3, SubUse = 4, SubStore = 5, SubStock = 6;
    const int Nobody = -1;
    const float StreamEvery = 0.1f;

    class Item
    {
        public byte Key;
        public string Name;
        public RobotVacuum Robot;
        public RobotStation Station;
        public VacuumDevice Vacuum;

        public bool Mine, WasPlacing;

        public int Holder = Nobody;
        public float ClashSince = -1f, NextTake, IgnoreUntil;
        public bool Known;
        public Vector3 Pos;
        public Quaternion Rot = Quaternion.identity;

        public Transform Tr => Robot != null ? Robot.transform : Station != null ? Station.transform : Vacuum.transform;
        public Rigidbody Body => Robot != null ? Robot.body : Station != null ? Station.stationBody : Vacuum.deviceRigidbody;
        public Collider Box => Robot != null ? Robot.bodyCollider : Station != null ? Station.stationCollider : Vacuum.deviceCollider;
        public bool Alive => Robot != null || Station != null || Vacuum != null;
        public bool Usable => Robot != null ? Robot.IsGranted : Station != null ? Station.IsUnlocked && !Station.IsFixed : Vacuum.IsGranted;
        public bool Placing => Robot != null ? Robot.IsPlacing : Station != null ? Station.IsPlacing : Vacuum.IsPlacing;

        public bool Carried
        {
            get => Robot != null ? Robot.IsCarried : Station != null ? Station.IsCarried : Vacuum.IsCarried;
            set
            {
                if (Robot != null) Robot.IsCarried = value;
                else if (Station != null) Station.IsCarried = value;
                else Vacuum.IsCarried = value;
            }
        }
    }

    static readonly Dictionary<byte, Item> Items = new();
    static readonly HashSet<IntPtr> Copies = new();
    static float _nextFind, _nextStream, _nextStock;
    static int _seq, _lastSeq;

    public static void Reset()
    {
        if (!ApClient.Remote)
            foreach (var it in Items.Values)
                if (it.Alive && it.Holder > 0) PutDown(it, false, it.Tr.position, it.Tr.rotation, Vector3.zero);
        Items.Clear();
        Copies.Clear();
        _nextFind = 0f;
        _seq = _lastSeq = 0;
    }

    internal static bool IsCopy(IntPtr p) => ApClient.Remote && Copies.Contains(p);

    static void Find()
    {
        var old = Items.Values.ToList();
        Items.Clear();
        Copies.Clear();
        void Add(Item it)
        {
            var was = old.Find(o => o.Key == it.Key && o.Alive);
            Items[it.Key] = was ?? it;
        }
        foreach (var r in GameBridge.FindAll<RobotVacuum>())
        {
            if (r == null || !r.gameObject.scene.IsValid() || r.IsGuest || r.IsStandalone) continue;
            Copies.Add(r.Pointer);
            Add(new Item { Key = (byte)r.robotIndex, Robot = r, Name = "robot " + r.robotIndex });
        }
        foreach (var s in GameBridge.FindAll<RobotStation>())
            if (s != null && s.gameObject.scene.IsValid() && !s.IsFixed) Add(new Item { Key = (byte)(100 + s.stationIndex), Station = s, Name = "station " + s.stationIndex });
        foreach (var v in GameBridge.FindAll<VacuumDevice>())
        {
            if (v == null || !v.gameObject.scene.IsValid()) continue;
            Copies.Add(v.Pointer);
            Add(new Item { Key = (byte)(200 + v.deviceIndex), Vacuum = v, Name = "vacuum " + v.deviceIndex });
        }
        _nextFind = Time.unscaledTime + (Items.Count == 0 ? 10f : 120f);
        if (old.Count != Items.Count)
            Plugin.Logger.LogInfo($"Equipment: sharing {Items.Keys.Count(k => k < 100)} robots, {Items.Keys.Count(k => k >= 100 && k < 200)} stations, {Items.Keys.Count(k => k >= 200)} vacuums");
    }

    public static void Tick(bool host)
    {
        float now = Time.unscaledTime;
        if (now >= _nextFind || Items.Values.Any(i => !i.Alive)) Find();
        int me = Multiplayer.MyNumber;
        foreach (var it in Items.Values)
        {
            try
            {
                if (!it.Usable) continue;
                WatchOwn(it, host, me, now);
                if (!host && !it.Mine) Follow(it, me, now);
            }
            catch (Exception e) { Plugin.LogOnce($"Equipment, {it.Name}: {e.Message}"); }
        }
        if (now < _nextStream) return;
        _nextStream = now + StreamEvery;
        if (host)
        {
            SendStream();
            if (now >= _nextStock) { _nextStock = now + 1f; SendStock(); }
        }
        else SendHeld();
    }

    static void WatchOwn(Item it, bool host, int me, float now)
    {
        if (host && it.Holder > 0) return;
        bool carried = it.Carried;
        if (carried && !it.Mine)
        {
            it.Mine = true;
            it.WasPlacing = false;
            it.ClashSince = -1f;
            if (host) it.Holder = me;
            else { it.NextTake = now + 2f; Send(SubTake, it, true); }
            Plugin.Logger.LogInfo($"Equipment: picked up {it.Name}");
        }
        if (!it.Mine) return;
        if (carried)
        {
            if (host) return;
            if (it.Holder == Nobody && now >= it.NextTake) { it.NextTake = now + 2f; Send(SubTake, it, true); }
            bool clash = it.Holder != Nobody && it.Holder != me;
            if (!clash) it.ClashSince = -1f;
            else if (it.ClashSince < 0f) it.ClashSince = now;
            else if (now - it.ClashSince > 1f)
            {
                Plugin.Logger.LogInfo($"Equipment: someone else already has {it.Name}, letting go");
                LetGo(it);
                it.Mine = false;
            }
            return;
        }
        if (it.Placing) { it.WasPlacing = true; return; }
        it.Mine = false;
        if (host) { it.Holder = Nobody; return; }
        var body = it.Body;
        bool placed = it.WasPlacing || it.Station != null;
        var vel = placed || body == null || body.isKinematic ? Vector3.zero : body.linearVelocity;
        var w = Start(SubRelease, it.Key);
        w.Byte(placed ? (byte)1 : (byte)0);
        Pose(w, it.Tr.position, it.Tr.rotation);
        w.Float(vel.x); w.Float(vel.y); w.Float(vel.z);
        Multiplayer.SendEquipment(w.Bytes(), true);
        it.Pos = it.Tr.position;
        it.Rot = it.Tr.rotation;
        it.IgnoreUntil = now + 3f;
        Plugin.Logger.LogInfo($"Equipment: put down {it.Name}{(placed ? "" : ", dropped")}");
    }

    static void LetGo(Item it)
    {
        try
        {
            var list = PersistentPlayer.Instance.PlayerBehaviourController.Behaviours;
            for (int i = 0; i < list.Count; i++) list[i]?.TryCast<CarryBehaviour>()?.ReleaseAllForced();
        }
        catch (Exception e) { Plugin.LogOnce("Equipment, letting go: " + e.Message); }
        if (!it.Carried) return;
        if (it.Robot != null) it.Robot.ForceRelease();
        else if (it.Station != null) it.Station.ForceRelease();
        else it.Vacuum.ForceRelease();
    }

    static void Follow(Item it, int me, float now)
    {
        if (!it.Known) return;
        var body = it.Body;
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }

        if (now < it.IgnoreUntil && it.Holder == me) return;
        var box = it.Box;
        bool free = it.Holder == Nobody;
        if (box != null && box.enabled != free) box.enabled = free;
        var t = it.Tr;
        float far = (t.position - it.Pos).sqrMagnitude;
        if (far < 0.000001f && Quaternion.Angle(t.rotation, it.Rot) < 0.1f) return;
        float k = far > 9f ? 1f : 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        t.SetPositionAndRotation(Vector3.Lerp(t.position, it.Pos, k), Quaternion.Slerp(t.rotation, it.Rot, k));
    }

    static Multiplayer.Writer Start(byte sub, byte key)
    {
        var w = new Multiplayer.Writer(Multiplayer.MsgEquipment);
        w.Byte(sub);
        w.Byte(key);
        return w;
    }

    static void Send(byte sub, Item it, bool reliable) => Multiplayer.SendEquipment(Start(sub, it.Key).Bytes(), reliable);

    static void Pose(Multiplayer.Writer w, Vector3 p, Quaternion q)
    {
        w.Float(p.x); w.Float(p.y); w.Float(p.z);
        w.Float(q.x); w.Float(q.y); w.Float(q.z); w.Float(q.w);
    }

    static (Vector3, Quaternion) Pose(Multiplayer.Reader r) =>
        (new Vector3(r.Float(), r.Float(), r.Float()), new Quaternion(r.Float(), r.Float(), r.Float(), r.Float()));

    static void SendStream()
    {
        var there = Items.Values.Where(i => i.Alive && i.Usable).ToList();
        var w = Start(SubStream, (byte)there.Count);
        w.Int(++_seq);
        foreach (var it in there)
        {
            w.Byte(it.Key);
            w.Byte((byte)(it.Holder + 1));
            w.Byte(it.Robot != null ? (byte)it.Robot._state : (byte)0);
            Pose(w, it.Tr.position, it.Tr.rotation);
        }
        Multiplayer.SendEquipment(w.Bytes(), false);
    }

    static void SendStock()
    {
        var there = Items.Values.Where(i => i.Alive && i.Station == null && i.Usable).ToList();
        var w = Start(SubStock, (byte)there.Count);
        foreach (var it in there)
        {
            w.Byte(it.Key);
            w.Float(it.Robot != null ? it.Robot.BatteryFraction : 0f);
            w.Byte(it.Robot != null && it.Robot.IsPaused ? (byte)1 : (byte)0);
            var counts = Tank(it).ToArray();
            w.Byte((byte)counts.Length);
            for (int i = 0; i < counts.Length; i++) w.Int(counts[i]);
        }
        Multiplayer.SendEquipment(w.Bytes(), false);
    }

    static BallColorTally Tank(Item it) => it.Robot != null ? it.Robot._storedColors : it.Vacuum._storedColors;

    static void SendHeld()
    {
        var held = Items.Values.Where(i => i.Mine && i.Alive).ToList();
        if (held.Count == 0) return;
        var w = Start(SubHeld, (byte)held.Count);
        foreach (var it in held) { w.Byte(it.Key); Pose(w, it.Tr.position, it.Tr.rotation); }
        Multiplayer.SendEquipment(w.Bytes(), false);
    }

    internal static void FromHost(Multiplayer.Reader r)
    {
        byte sub = r.Byte(), count = r.Byte();
        if (Items.Count == 0) return;
        if (sub == SubStream)
        {
            int seq = r.Int();
            if (seq <= _lastSeq && _lastSeq - seq < 1000) return;
            _lastSeq = seq;
            for (int i = 0; i < count; i++)
            {
                byte key = r.Byte();
                int holder = r.Byte() - 1;
                byte state = r.Byte();
                var (pos, rot) = Pose(r);
                if (!Items.TryGetValue(key, out var it) || !it.Alive) continue;
                it.Holder = holder;
                if (it.Mine) continue;
                if (holder != Multiplayer.MyNumber || !it.Known) { it.Pos = pos; it.Rot = rot; }
                it.Known = true;
                if (it.Robot == null || (byte)it.Robot._state == state) continue;
                it.Robot._state = (RobotVacuum.RobotState)state;
                it.Robot.RefreshIndicator();
            }
        }
        else if (sub == SubStock)
        {
            for (int i = 0; i < count; i++)
            {
                byte key = r.Byte();
                float battery = r.Float();
                bool paused = r.Byte() == 1;
                var counts = new int[r.Byte()];
                for (int c = 0; c < counts.Length; c++) counts[c] = r.Int();
                if (!Items.TryGetValue(key, out var it) || !it.Alive || it.Station != null) continue;
                Tank(it).Load(counts);
                if (it.Robot != null)
                {
                    it.Robot.BatteryFraction = battery;
                    it.Robot.IsPaused = paused;
                    it.Robot.RefreshIndicator();
                }
                else
                {
                    it.Vacuum.RefreshPower();
                    it.Vacuum.RefreshIndicator();
                }
            }
        }
    }

    internal static void FromGuest(int player, string name, Multiplayer.Reader r)
    {
        byte sub = r.Byte(), key = r.Byte();
        if (sub == SubHeld)
        {
            for (int i = 0; i < key; i++)
            {
                byte k = r.Byte();
                var (p, q) = Pose(r);
                if (Items.TryGetValue(k, out var h) && h.Alive && h.Holder == player) h.Tr.SetPositionAndRotation(p, q);
            }
            return;
        }
        if (!Items.TryGetValue(key, out var it) || !it.Alive || !it.Usable) return;
        switch (sub)
        {
            case SubTake:
                if (it.Holder != Nobody || it.Mine || it.Carried || it.Placing) return;
                it.Holder = player;
                Hold(it);
                Plugin.Logger.LogInfo($"Equipment: {name} picked up {it.Name}");
                break;
            case SubRelease:
                if (it.Holder != player) return;
                bool placed = r.Byte() == 1;
                var (pos, rot) = Pose(r);
                PutDown(it, placed, pos, rot, new Vector3(r.Float(), r.Float(), r.Float()));
                Plugin.Logger.LogInfo($"Equipment: {name} put down {it.Name}{(placed ? "" : ", dropped")}");
                break;
            case SubUse:
                if (it.Robot == null || it.Holder != Nobody) return;
                it.Robot.Interact(null);
                Plugin.Logger.LogInfo($"Equipment: {name} used {it.Name}, paused {it.Robot.IsPaused}");
                break;
            case SubStore:
                if (it.Vacuum == null) return;
                int n = r.Byte();
                for (int i = 0; i < n; i++)
                {
                    int color = r.Byte();
                    it.Vacuum._storedColors.Add(color, r.Int());
                }
                it.Vacuum.RefreshIndicator();
                break;
        }
    }

    static void Hold(Item it)
    {
        var body = it.Body;
        if (it.Robot != null)
        {
            RobotDockRegistry.Release(it.Robot);
            it.Robot.SetState(RobotVacuum.RobotState.Carried);
        }
        if (body != null)
        {
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }
        if (it.Box != null) it.Box.enabled = false;
        it.Carried = true;
    }

    static void PutDown(Item it, bool placed, Vector3 pos, Quaternion rot, Vector3 vel)
    {
        it.Holder = Nobody;
        it.Carried = false;
        if (it.Robot != null) it.Robot.TeleportTo(pos, rot);
        else if (it.Station != null) it.Station.WritePose(pos, rot);
        else it.Vacuum.TeleportTo(pos, rot);
        try
        {
            if (it.Station != null) it.Station.FinishPlacement();
            else if (it.Robot != null) { if (placed) it.Robot.FinishPlacement(); else it.Robot.Drop(vel); }
            else { if (placed) it.Vacuum.FinishPlacement(); else it.Vacuum.Drop(vel); }
        }
        catch (Exception e)
        {
            Plugin.LogOnce($"Equipment, putting down {it.Name}: {e.Message}");
            if (it.Box != null) it.Box.enabled = true;
            if (it.Station != null) return;
            if (it.Body != null) it.Body.isKinematic = false;
            if (it.Robot != null) it.Robot.SetState(RobotVacuum.RobotState.Falling);
        }
    }

    public static void PlayerLeft(int player)
    {
        foreach (var it in Items.Values)
            if (it.Alive && it.Holder == player && player > 0) PutDown(it, false, it.Tr.position, it.Tr.rotation, Vector3.zero);
    }

    public static void OnReload()
    {
        foreach (var it in Items.Values)
        {
            if (it.Alive && it.Holder > 0 && !ApClient.Remote) it.Carried = false;
            it.Mine = it.WasPlacing = it.Known = false;
            it.Holder = Nobody;
            it.IgnoreUntil = 0f;
        }
    }

    static Item Of(IntPtr p)
    {
        foreach (var it in Items.Values)
            if (it.Alive && ((it.Robot != null && it.Robot.Pointer == p) || (it.Vacuum != null && it.Vacuum.Pointer == p))) return it;
        return null;
    }

    internal static void LogPress()
    {
        var cam = Camera.main;
        if (!ApClient.Remote || cam == null) return;
        Item near = null;
        float best = 4f;
        foreach (var it in Items.Values)
        {
            if (!it.Alive) continue;
            var to = it.Tr.position - cam.transform.position;
            if (to.magnitude > best || Vector3.Angle(cam.transform.forward, to) > 35f) continue;
            best = to.magnitude;
            near = it;
        }
        if (near == null) return;
        var box = near.Box;
        Plugin.Logger.LogInfo($"Equipment: carry key at {near.Name}, {best:0.0} m away. Owned {near.Usable}, carried {near.Carried}, holder {near.Holder}, "
            + $"from the host {near.Known}, can be hit {box != null && box.enabled && box.gameObject.activeInHierarchy}, layer {(box != null ? box.gameObject.layer : -1)}");
    }

    internal static bool Use(RobotVacuum robot)
    {
        if (!IsCopy(robot.Pointer)) return false;
        var it = Of(robot.Pointer);
        if (it != null) Send(SubUse, it, true);
        return true;
    }

    internal static int[] BeforeStore(VacuumDevice v)
    {
        if (!IsCopy(v.Pointer) || v._storedColors == null) return null;
        var a = v._storedColors.ToArray();
        var b = new int[a.Length];
        for (int i = 0; i < b.Length; i++) b[i] = a[i];
        return b;
    }

    internal static void AfterStore(VacuumDevice v, int[] before)
    {
        var it = before == null ? null : Of(v.Pointer);
        if (it == null) return;
        var after = v._storedColors.ToArray();
        var more = new List<(int color, int n)>();
        for (int i = 0; i < after.Length; i++)
        {
            int n = after[i] - (i < before.Length ? before[i] : 0);
            if (n > 0) more.Add((i, n));
        }
        if (more.Count == 0) return;
        var w = Start(SubStore, it.Key);
        w.Byte((byte)more.Count);
        foreach (var (color, n) in more) { w.Byte((byte)color); w.Int(n); }
        Multiplayer.SendEquipment(w.Bytes(), true);
    }
}

[HarmonyPatch(typeof(RobotVacuum), nameof(RobotVacuum.FixedUpdate))]
static class EquipmentRobotPatch
{
    static bool Prefix(RobotVacuum __instance) => !EquipmentSync.IsCopy(__instance.Pointer);
}

[HarmonyPatch(typeof(CarryBehaviour), nameof(CarryBehaviour.HandlePress))]
static class EquipmentPressLog
{
    static void Prefix() { try { EquipmentSync.LogPress(); } catch (Exception e) { Plugin.LogOnce("Equipment, press: " + e.Message); } }
}

[HarmonyPatch(typeof(VacuumDevice), nameof(VacuumDevice.FixedUpdate))]
static class EquipmentVacuumPatch
{
    static bool Prefix(VacuumDevice __instance) => !EquipmentSync.IsCopy(__instance.Pointer);
}

[HarmonyPatch(typeof(RobotVacuum), nameof(RobotVacuum.Interact))]
static class EquipmentUsePatch
{
    static bool Prefix(RobotVacuum __instance, ref bool __result)
    {
        try
        {
            if (!EquipmentSync.Use(__instance)) return true;
            __result = true;
            return false;
        }
        catch (Exception e) { Plugin.LogOnce("Equipment, using a robot: " + e.Message); return true; }
    }
}

[HarmonyPatch(typeof(VacuumDevice), nameof(VacuumDevice.Interact))]
static class EquipmentFillPatch
{
    static void Prefix(VacuumDevice __instance, out int[] __state) { __state = null; try { __state = EquipmentSync.BeforeStore(__instance); } catch { } }
    static void Postfix(VacuumDevice __instance, int[] __state) { try { EquipmentSync.AfterStore(__instance, __state); } catch (Exception e) { Plugin.LogOnce("Equipment, filling a vacuum: " + e.Message); } }
}

[HarmonyPatch(typeof(VacuumDevice), nameof(VacuumDevice.DepositIntoTank))]
static class EquipmentDepositPatch
{
    static void Prefix(VacuumDevice __instance, out int[] __state) { __state = null; try { __state = EquipmentSync.BeforeStore(__instance); } catch { } }
    static void Postfix(VacuumDevice __instance, int[] __state) { try { EquipmentSync.AfterStore(__instance, __state); } catch (Exception e) { Plugin.LogOnce("Equipment, filling a vacuum: " + e.Message); } }
}
