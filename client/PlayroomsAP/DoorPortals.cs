using System.Collections.Generic;
using TwoPixels.Interactables;
using TwoPixels.Portals;
using UnityEngine;

namespace PlayroomsAP;

public static class DoorPortals
{
    public sealed class Doorway
    {
        public string Path, Room;
        public float PlayroomSide;
        public string RoomId;
        public DoorInteractable Leaf;
        public Portal Inner, Outer;
    }

    public static readonly Doorway[] Doorways =
    {
        new Doorway { Path = "Wall_Left/Door_1/Door_Playroom_1/Door", Room = "Poolroom", PlayroomSide = 1f },
        new Doorway { Path = "Wall_Left/Door/Door_Playroom/Door", Room = "School", PlayroomSide = 1f },
        new Doorway { Path = "Wall_Left/Door_2/Door_Playroom_2/Door", Room = "Hotel", PlayroomSide = 1f },
        new Doorway { Path = "Wall_Right/Door_2/Door_Playroom_2/Door", Room = "Backroom", PlayroomSide = -1f },
        new Doorway { Path = "Wall_Right/Door/Door_Playroom/Door", Room = "Waiting Area", PlayroomSide = -1f },
        new Doorway { Path = "Wall_Right/Door_1/Door_Playroom_1/Door", Room = "Office", PlayroomSide = -1f },
    };

    const float Width = 1.27f, Height = 2.63f;

    static readonly List<GameObject> Made = new();

    public static void Reset()
    {
        foreach (var go in Made) if (go != null) Object.Destroy(go);
        Made.Clear();
        Anchored.Clear();
        MayShut.Clear();
        Refused.Clear();
        _applied = false;
        ShowLeaves();
        foreach (var d in Doorways) { d.Leaf = null; d.Inner = null; d.Outer = null; }
    }

    static float _checkAt = -1f;

    public static void Tick()
    {
        Keep();
        Cross();
        AutoApply();
        if (_checkAt < 0f || Time.unscaledTime < _checkAt) return;
        _checkAt = -1f;
        foreach (var d in Doorways)
        {
            if (d.Leaf == null || d.Inner == null) continue;
            int on = 0, all = 0;
            foreach (var r in d.Inner.door.GetComponentsInChildren<Renderer>(true)) { all++; if (r.enabled && r.gameObject.activeInHierarchy) on++; }
            Plugin.Logger.LogInfo($"Door portals: {d.Room} portal door active {d.Inner.door.gameObject.activeInHierarchy}, {on} of {all} renderers showing, " +
                                  $"inner active {Safe(() => d.Inner.IsActive)}, outer active {Safe(() => d.Outer.IsActive)}");
        }
    }

    static bool Safe(System.Func<bool> f) { try { return f(); } catch { return false; } }

    static readonly HashSet<System.IntPtr> Anchored = new();
    static float _crossCooldown;
    static Rigidbody _body;

    static Rigidbody PlayerBody()
    {
        if (_body != null) return _body;
        foreach (var c in GameBridge.FindAll<CapsuleCollider>())
        {
            if (c == null || c.gameObject.name != "PlayerBehaviourController") continue;
            _body = c.attachedRigidbody;
            if (_body != null) return _body;
        }
        return null;
    }

    static float _facing, _facingAt = -1f;

    static void Cross()
    {
        if (_facingAt >= 0f && Time.unscaledTime >= _facingAt && Camera.main != null)
        {
            _facingAt = -1f;
            Plugin.Logger.LogInfo($"Door portals: facing {Camera.main.transform.eulerAngles.y:0} after the crossing, meant {_facing:0}");
        }
        if (Time.unscaledTime < _crossCooldown) return;
        var cam = Camera.main;
        if (cam == null) return;
        foreach (var d in Doorways)
        {
            foreach (var p in new[] { d.Inner, d.Outer })
            {
                if (p == null || !Safe(() => p.IsActive)) continue;
                Portal to = null;
                try { to = p.linkedPortal; } catch { }
                if (to == null) continue;
                var eye = p.transform.InverseTransformPoint(cam.transform.position);
                if (eye.z > 0.08f || eye.z < -0.6f || !Safe(() => p.IsInsideOpening(eye, 0.1f))) continue;
                var body = PlayerBody();
                if (body == null) { Plugin.LogOnce("Door portals: player body not found"); return; }
                _crossCooldown = Time.unscaledTime + 1f;
                var before = body.transform.position;
                var flip = Quaternion.Euler(0f, 180f, 0f);
                var localBody = p.transform.InverseTransformPoint(before);
                var arrive = to.transform.TransformPoint(new Vector3(-localBody.x, localBody.y, 0.45f));
                var turn = to.transform.rotation * flip * Quaternion.Inverse(p.transform.rotation);
                float faced = cam.transform.eulerAngles.y;
                try
                {
                    var look = TwoPixels.Player.PersistentPlayer.Instance.CameraInteractTransform;
                    var move = Matrix4x4.TRS(arrive, turn, Vector3.one) * Matrix4x4.TRS(-before, Quaternion.identity, Vector3.one);
                    TwoPixels.Helper.PlayerTeleport.Warp(body, look, move);
                    _facing = Mathf.Repeat(faced + turn.eulerAngles.y, 360f);
                    _facingAt = Time.unscaledTime + 0.15f;
                }
                catch (System.Exception e) { Plugin.Logger.LogWarning("Door portals: carrying failed: " + e.Message); return; }
                Plugin.Logger.LogInfo($"Door portals: carried the player through {p.gameObject.name} to {to.gameObject.name}, ({before.x:0.00}, {before.z:0.00}) -> ({arrive.x:0.00}, {arrive.z:0.00}), turned {turn.eulerAngles.y:0}");
                return;
            }
        }
    }

    internal static readonly HashSet<string> Shown = new();

    static bool Approaching(Portal p)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var eye = p.transform.InverseTransformPoint(cam.transform.position);
        return eye.z > -0.1f && eye.z < 2.5f && Mathf.Abs(eye.x) < 1.5f;
    }

    static void SetLeafSolid(DoorInteractable leaf, bool solid)
    {
        if (leaf == null) return;
        foreach (var c in leaf.GetComponentsInChildren<Collider>(true)) if (c.enabled != solid) c.enabled = solid;
    }

    static void Show(string roomId)
    {
        if (string.IsNullOrEmpty(roomId) || !Shown.Add(roomId)) return;
        try
        {
            var room = GameBridge.Rooms?.FindRoom(roomId);
            if (room != null && room.IsHidden)
            {
                room.SetHidden(false);
                Plugin.Logger.LogInfo($"Door portals: showing {roomId} through a portal");
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("Door portals show: " + e.Message); }
    }

    internal static bool Shows(TwoPixels.Room.RoomObject room)
    {
        try { return room != null && Shown.Contains(room.RoomId); } catch { return false; }
    }

    const float FarReach = 1000f;
    static float _reach;

    static float Away(Portal p)
    {
        var cam = Camera.main;
        return cam == null || p == null ? float.MaxValue : Vector3.Distance(cam.transform.position, p.transform.position);
    }

    static void Reach(Portal p)
    {
        try
        {
            if (_reach <= 0f) return;
            float want = Mathf.Min(Away(p), Away(p.linkedPortal)) <= _reach ? FarReach : _reach;
            if (p.activationRadius != want) p.activationRadius = want;
        }
        catch (System.Exception e) { Plugin.LogOnce("Door portals reach: " + e.Message); }
    }

    static readonly Dictionary<System.IntPtr, float> MayShut = new();
    static readonly HashSet<System.IntPtr> Refused = new();

    internal static readonly List<string> Doing = new();

    static Portal PortalOf(DoorInteractable door)
    {
        foreach (var d in Doorways)
            foreach (var p in new[] { d.Inner, d.Outer })
                if (p != null && p.door != null && p.door.Pointer == door.Pointer) return p;
        return null;
    }

    static void LetShut(Portal p)
    {
        if (p == null) return;
        float until = Time.unscaledTime + 3f;
        if (p.door != null) MayShut[p.door.Pointer] = until;
        var other = p.linkedPortal;
        if (other != null && other.door != null) MayShut[other.door.Pointer] = until;
    }

    internal static bool AllowClose(DoorInteractable door)
    {
        if (door == null) return true;
        var p = PortalOf(door);
        if (p == null || _reach <= 0f || !Safe(() => door.IsOpen)) return true;
        if (MayShut.TryGetValue(door.Pointer, out var until) && Time.unscaledTime < until) return true;
        float near = Mathf.Min(Away(p), Away(p.linkedPortal));
        if (near > _reach) return true;
        if (Refused.Add(door.Pointer))
            Plugin.Logger.LogInfo($"Door portals: kept {p.gameObject.name} open, asked to shut by [{string.Join(" > ", Doing)}], you're {near:0.0} m away, " +
                                  $"partner open {Safe(() => p.linkedPortal.door.IsOpen)}, opened by navigation {Safe(() => door.OpenedByNavigation)}, locked {Safe(() => door.IsLocked)}, partner locked {Safe(() => p.linkedPortal.door.IsLocked)}");
        return false;
    }

    static void Keep()
    {
        var shownBefore = Shown.Count;
        Shown.Clear();
        if (Entrances.Count > 0 && InStartRoom) Show("Playroom");
        foreach (var d in Doorways)
        {
            if (d.Inner == null || d.Outer == null) continue;
            Reach(d.Inner);
            Reach(d.Outer);
            bool inner = Safe(() => d.Inner.IsActive), outer = Safe(() => d.Outer.IsActive);
            SetLeafSolid(d.Outer.door, !(inner && Approaching(d.Inner)));
            SetLeafSolid(d.Inner.door, !(outer && Approaching(d.Outer)));
            if (inner) Show(d.Inner.door.leadsToRoomId);
            if (outer) Show(d.Outer.door.leadsToRoomId);
            foreach (var p in new[] { d.Inner, d.Outer })
            {
                if (p == null) continue;
                try { if (p.backdropCollider != null && p.backdropCollider.enabled) p.backdropCollider.enabled = false; } catch { }
                bool active = Safe(() => p.IsActive);
                bool anchored = Anchored.Contains(p.Pointer);
                if (active == anchored) continue;
                try
                {
                    p.SetResidencyAnchorRegistered(active);
                    if (active) Anchored.Add(p.Pointer); else Anchored.Remove(p.Pointer);
                    Plugin.Logger.LogInfo($"Door portals: {p.gameObject.name} {(active ? "anchored" : "released")} the room it shows");
                }
                catch (System.Exception e) { Plugin.LogOnce("Door portals anchor: " + e.Message); }
            }
        }
    }

    static Portal Template()
    {
        foreach (var p in GameBridge.FindAll<Portal>()) if (p != null && p.gameObject.name == "PortalDoor_01") return p;
        return null;
    }

    static bool FindLeaves()
    {
        int found = 0;
        foreach (var leaf in GameBridge.FindAll<DoorInteractable>())
        {
            if (leaf == null || !leaf.gameObject.scene.IsValid()) continue;
            string path = leaf.transform.parent?.parent?.parent?.name + "/" + leaf.transform.parent?.parent?.name + "/" + leaf.transform.parent?.name + "/" + leaf.name;
            foreach (var d in Doorways)
                if (d.Leaf == null && path == d.Path && leaf.transform.position.y < 5f && Mathf.Abs(leaf.transform.position.x) > 15f) { d.Leaf = leaf; found++; }
        }
        return found == Doorways.Length;
    }

    public static bool Apply(int[] to)
    {
        Reset();
        var template = Template();
        if (template == null) { Plugin.Logger.LogWarning("Door portals: the Waiting Area portal to copy isn't loaded"); return false; }
        if (!FindLeaves())
        {
            foreach (var d in Doorways) if (d.Leaf == null) Plugin.Logger.LogWarning("Door portals: couldn't find the door to the " + d.Room);
            return false;
        }
        _reach = template.activationRadius;
        Plugin.Logger.LogInfo($"Door portals: the game's portal range is {_reach:0.0} m");
        foreach (var d in Doorways)
        {
            if (!Used(d, to)) continue;
            HideLeaf(d.Leaf);
            d.Inner = Make(template, d, true);
            d.Outer = Make(template, d, false);
        }
        _checkAt = Time.unscaledTime + 3f;
        foreach (var d in Doorways)
        {
            if (d.Inner == null) continue;
            try { d.RoomId = d.Leaf.leadsToRoomId; } catch { }
            CopyLock(d.Leaf, d.Inner.door);
        }
        for (int i = 0; i < Doorways.Length; i++)
        {
            if (to[i] < 0) continue;
            var a = Doorways[i];
            var b = Doorways[to[i]];
            Link(a.Inner, b.Outer);
            Link(b.Outer, a.Inner);
            try { a.Inner.door.leadsToRoomId = b.RoomId; b.Outer.door.leadsToRoomId = "Playroom"; } catch (System.Exception e) { Plugin.Logger.LogWarning("Door portals: room link failed: " + e.Message); }
            Plugin.Logger.LogInfo($"Door portals: the Playroom's {a.Room} door now opens into the {b.Room}");
        }
        return true;
    }

    static bool Used(Doorway d, int[] to)
    {
        int i = System.Array.IndexOf(Doorways, d);
        return to[i] >= 0 || System.Array.IndexOf(to, i) >= 0;
    }

    public static readonly Dictionary<string, string> Entrances = new();
    static bool _applied;
    static float _nextTry;

    static System.IntPtr _loadedRooms;
    static float _roomLogAt = -1f;

    public static void Loaded()
    {
        Reset();
        _loadedRooms = GameBridge.Rooms != null ? GameBridge.Rooms.Pointer : System.IntPtr.Zero;
        _roomLogAt = Time.unscaledTime + 6f;
    }

    static bool InStartRoom => Safe(() => GameBridge.Rooms.PlayerRoom != null && GameBridge.Rooms.PlayerRoom.RoomId == "Cleanroom");

    static void LogRooms()
    {
        if (_roomLogAt < 0f || Time.unscaledTime < _roomLogAt || GameBridge.Rooms == null) return;
        _roomLogAt = -1f;
        var sb = new System.Text.StringBuilder();
        foreach (var r in GameBridge.Rooms._hubRooms) if (r != null) sb.Append(' ').Append(r.RoomId);
        Plugin.Logger.LogInfo($"Rooms the game hides behind closed doors:{sb}; always shown: {string.Join(" ", (string[])GameBridge.Rooms.alwaysVisibleRoomIds)}");
    }

    static void AutoApply()
    {
        try { LogRooms(); } catch (System.Exception e) { Plugin.LogOnce("Room list: " + e.Message); }
        if (Entrances.Count > 0 && (GameBridge.Rooms == null || GameBridge.Rooms.Pointer != _loadedRooms)) return;
        if (_applied || Entrances.Count == 0 || !GameBridge.InGame || Time.unscaledTime < _nextTry) return;
        _nextTry = Time.unscaledTime + 2f;
        var to = new int[Doorways.Length];
        for (int i = 0; i < to.Length; i++)
        {
            to[i] = -1;
            if (!Entrances.TryGetValue(Doorways[i].Room, out var dest)) continue;
            to[i] = System.Array.FindIndex(Doorways, x => x.Room == dest);
        }
        if (Apply(to)) _applied = true;
    }

    static void CopyLock(DoorInteractable from, DoorInteractable to)
    {
        if (from == null || to == null) return;
        try
        {
            to.requiresUnlock = from.requiresUnlock;
            to.unlockStatisticName = from.unlockStatisticName;
            to.requiredValue = from.requiredValue;
            to.lockedDescriptionLocaTable = from.lockedDescriptionLocaTable;
            to.lockedDescriptionLocaKey = from.lockedDescriptionLocaKey;
            to.lockedSound = from.lockedSound;
            to.startsDayCycleOnOpen = from.startsDayCycleOnOpen;
            Plugin.Logger.LogInfo($"Door portals: copied lock from {from.leadsToRoomId} door (needs {from.unlockStatisticName} = {from.requiredValue}, locked {from.requiresUnlock})");
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Door portals: lock copy failed: " + e.Message); }
    }

    internal static void BeforeOpen(DoorInteractable door)
    {
        if (door == null) return;
        if (Safe(() => door.IsOpen))
        {
            var open = PortalOf(door);
            if (open == null) return;
            Plugin.Logger.LogInfo($"Door portals: {open.gameObject.name} was used while open, letting it shut");
            LetShut(open);
            return;
        }
        var opening = PortalOf(door);
        if (opening != null)
        {
            Refused.Remove(door.Pointer);
            MayShut.Remove(door.Pointer);
            var far = opening.linkedPortal?.door;
            if (far != null) { Refused.Remove(far.Pointer); MayShut.Remove(far.Pointer); }
        }
        DoorInteractable partner = null;
        foreach (var d in Doorways)
            foreach (var p in new[] { d.Inner, d.Outer })
            {
                if (p == null || p.door == null || p.door.Pointer != door.Pointer) continue;
                try { partner = p.linkedPortal?.door; } catch { }
            }
        if (!Owns(door)) return;
        foreach (var d in Doorways)
            foreach (var p in new[] { d.Inner, d.Outer })
            {
                var other = p?.door;
                if (other == null || other.Pointer == door.Pointer || (partner != null && other.Pointer == partner.Pointer)) continue;
                if (!Safe(() => other.IsOpen)) continue;
                try { LetShut(p); other.SnapClosed(); Plugin.Logger.LogInfo($"Door portals: shut {p.gameObject.name} so another portal door can open"); }
                catch (System.Exception e) { Plugin.LogOnce("Door portals shut: " + e.Message); }
            }
    }

    static bool Owns(DoorInteractable door)
    {
        foreach (var d in Doorways)
            foreach (var p in new[] { d.Inner, d.Outer })
                if (p != null && p.door != null && p.door.Pointer == door.Pointer) return true;
        return false;
    }

    static void Link(Portal from, Portal to)
    {
        try { from.Link(to); } catch (System.Exception e) { Plugin.Logger.LogWarning("Door portals: link failed: " + e.Message); }
        try { from.linkedPortal = to; } catch { }
    }

    const float WallHalf = 0.15f, Stand = 0.05f, SleeveDepth = 0.4f;
    static readonly List<Renderer> HiddenRenderers = new();
    static readonly List<Collider> HiddenColliders = new();

    static void HideLeaf(DoorInteractable leaf)
    {
        foreach (var r in leaf.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; HiddenRenderers.Add(r); }
        foreach (var c in leaf.GetComponentsInChildren<Collider>(true)) if (c.enabled) { c.enabled = false; HiddenColliders.Add(c); }
    }

    static void ShowLeaves()
    {
        foreach (var r in HiddenRenderers) if (r != null) r.enabled = true;
        foreach (var c in HiddenColliders) if (c != null) c.enabled = true;
        HiddenRenderers.Clear();
        HiddenColliders.Clear();
    }

    static Portal Make(Portal template, Doorway d, bool playroomSide)
    {
        var leafBounds = Bounds(d.Leaf.gameObject);
        var center = leafBounds.center;
        float side = playroomSide ? d.PlayroomSide : -d.PlayroomSide;
        var forward = new Vector3(side, 0f, 0f);
        var floor = d.Leaf.transform.position.y;
        var pos = new Vector3(center.x + side * (WallHalf + Stand), floor, center.z);
        var go = Object.Instantiate(template.gameObject, pos, Quaternion.LookRotation(forward, Vector3.up));
        go.name = $"AP_Portal_{d.Room.Replace(' ', '_')}_{(playroomSide ? "Playroom" : "Room")}";
        go.transform.localScale = new Vector3(Width / 0.98f, Height / 2.28f, 1f);
        Made.Add(go);
        var p = go.GetComponent<Portal>();
        var root = go.GetComponent<MeshRenderer>();
        if (root != null) root.enabled = false;
        foreach (var c in go.GetComponents<BoxCollider>()) if (!c.isTrigger) c.enabled = false;
        var sleeve = go.transform.Find("PortalSleeve");
        if (sleeve != null) sleeve.localScale = new Vector3(1f, 1f, SleeveDepth);
        Plugin.Logger.LogInfo($"Door portals: made {go.name} at ({pos.x:0.00}, {pos.y:0.00}, {pos.z:0.00}) facing {forward}, own door {(p.door != null ? p.door.name : "none")}");
        return p;
    }

    static Bounds Bounds(GameObject go)
    {
        var b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

}

[HarmonyLib.HarmonyPatch(typeof(TwoPixels.Room.RoomService), nameof(TwoPixels.Room.RoomService.IsAnyDoorOpenInto))]
static class DoorPortalsRoomOpenPatch
{
    static void Postfix(TwoPixels.Room.RoomObject room, ref bool __result)
    {
        if (!__result && DoorPortals.Shows(room)) __result = true;
    }
}

[HarmonyLib.HarmonyPatch(typeof(DoorInteractable), nameof(DoorInteractable.Interact))]
static class DoorPortalsInteractPatch
{
    static void Prefix(DoorInteractable __instance)
    {
        DoorPortals.Doing.Add("Interact");
        try { DoorPortals.BeforeOpen(__instance); } catch { }
    }
    static void Postfix() => DoorPortals.Doing.Remove("Interact");
}

[HarmonyLib.HarmonyPatch(typeof(Portal), nameof(Portal.RequestClose))]
static class DoorPortalsRequestPatch
{
    static void Prefix() => DoorPortals.Doing.Add("Portal.RequestClose");
    static void Postfix() => DoorPortals.Doing.Remove("Portal.RequestClose");
}

[HarmonyLib.HarmonyPatch(typeof(Portal), nameof(Portal.ReceiveMirroredOpenState))]
static class DoorPortalsMirrorPatch
{
    static void Prefix() => DoorPortals.Doing.Add("ReceiveMirroredOpenState");
    static void Postfix() => DoorPortals.Doing.Remove("ReceiveMirroredOpenState");
}

[HarmonyLib.HarmonyPatch(typeof(Portal), nameof(Portal.ClaimOpenPair))]
static class DoorPortalsClaimPatch
{
    static void Prefix() => DoorPortals.Doing.Add("ClaimOpenPair");
    static void Postfix() => DoorPortals.Doing.Remove("ClaimOpenPair");
}

[HarmonyLib.HarmonyPatch(typeof(DoorInteractable), nameof(DoorInteractable.RequestClose))]
static class DoorPortalsClosePatch
{
    static bool Prefix(DoorInteractable __instance)
    {
        try { return DoorPortals.AllowClose(__instance); } catch { return true; }
    }
}
