using System.Collections.Generic;
using System.Globalization;
using TwoPixels.Collectables;
using TwoPixels.Hotel;
using UnityEngine;

namespace PlayroomsAP;

public static class HotelItems
{
    static readonly Vector3 SculptureSpot = new(1.85f, 0f, 3.08f), TableSpot = new(-2.04f, 0.9f, -1.37f), FloorSpot = new(1.5f, 0.05f, 1.12f);

    sealed class Item
    {
        public string Id, Key;
        public CollectablePickup Pickup;
        public HotelRoomCueAnchor Anchor;
        public string OldKey;
        public Vector3 OldPos;
        public Quaternion OldRot;
        public bool OldUpside, OldHang, Moved, Checked;
    }

    static readonly Dictionary<string, string> Rooms = new();
    static readonly List<Item> Items = new();
    static float _next;

    public static void Configure(Dictionary<string, string> rooms)
    {
        PutAllBack();
        Rooms.Clear();
        if (rooms != null) foreach (var kv in rooms) Rooms[kv.Key] = kv.Value;
        _next = 0f;
    }

    public static void Tick()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        if (Rooms.Count == 0 || !GameBridge.InGame) return;
        if (!ApSaves.OnMatchingSave) { PutAllBack(); return; }
        Items.RemoveAll(i => i.Pickup == null || i.Anchor == null);
        if (Items.Count < Rooms.Count)
        {
            _next = Time.unscaledTime + 3f;
            Find();
        }
        foreach (var i in Items)
        {
            if (!i.Moved) Move(i);
            else if (!i.Checked && i.Id != "sculpture") CheckTable(i);
        }
    }

    static void Find()
    {
        foreach (var p in GameBridge.FindAll<CollectablePickup>())
        {
            if (p == null || p.definition == null || !p.gameObject.scene.IsValid()) continue;
            string id = p.definition.CollectableId;
            if (id == null || !Rooms.TryGetValue(id, out var key) || Items.Exists(i => i.Id == id)) continue;
            var a = p.GetComponent<HotelRoomCueAnchor>();
            if (a == null) { Plugin.LogOnce($"Hotel items: {id} has no anchor, it stays where it is"); continue; }
            Items.Add(new Item
            {
                Id = id, Key = key, Pickup = p, Anchor = a, OldKey = a.roomKey, OldPos = a.localPosition, OldRot = a.localRotation,
                OldUpside = a.allowUpsideDown, OldHang = a.hangUpsideDown,
            });
        }
    }

    static float Side(string key) => (key[key.Length - 1] - '0') % 2 == 1 ? 1f : -1f;

    static Vector3 Local(string key, Vector3 spot) => new(spot.x * Side(key), spot.y, spot.z);

    static void Move(Item i)
    {
        i.Moved = true;

        if (i.Id == "sculpture") Set(i, SculptureSpot, Quaternion.Euler(0f, Side(i.Key) > 0f ? 270f : 90f, 0f), true, false);
        else Set(i, TableSpot, Quaternion.identity, i.OldUpside, i.OldHang);
        Plugin.Logger.LogInfo($"Hotel items: {i.Id} moved from room {i.OldKey} to room {i.Key}, now at {At(i)}");
    }

    static void Set(Item i, Vector3 spot, Quaternion rot, bool upside, bool hang)
    {
        i.Anchor.Configure(i.Key, Local(i.Key, spot), rot, upside);
        i.Anchor.hangUpsideDown = hang;
        i.Anchor.Apply();
    }

    static string At(Item i)
    {
        var p = i.Pickup.transform.position;
        return string.Format(CultureInfo.InvariantCulture, "({0:0.0}, {1:0.0}, {2:0.0})", p.x, p.y, p.z);
    }

    static void CheckTable(Item i)
    {
        if (GameBridge.Rooms?.PlayerRoom?.RoomId != "Room_Hotel") return;
        if (HotelRooms.Active == null || !HotelRooms.Active.TryGetSlot(i.Key, out var slot) || slot == null || slot.UpsideDown) return;
        i.Checked = true;
        var frame = slot.UprightFrame;
        var top = frame.MultiplyPoint3x4(Local(i.Key, new Vector3(TableSpot.x, 1.5f, TableSpot.z)));
        var up = frame.MultiplyVector(Vector3.up);
        float surface = -1f;
        foreach (var h in Physics.RaycastAll(top, -up, 1.6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider == null || h.collider.transform.IsChildOf(i.Pickup.transform)) continue;
            if (h.collider.GetComponentInParent<TwoPixels.Ball.Ball>() != null) continue;
            surface = Mathf.Max(surface, 1.5f - h.distance);
        }
        bool ok = surface > 0.75f && surface < 1.05f;
        Plugin.Logger.LogInfo($"Hotel items: {i.Id} in room {i.Key} has a surface at {surface.ToString("0.00", CultureInfo.InvariantCulture)} m{(ok ? "" : ", putting it on the floor")}");
        if (!ok) Set(i, FloorSpot, Quaternion.identity, true, false);
    }

    static void PutAllBack()
    {
        foreach (var i in Items)
        {
            try
            {
                if (!i.Moved || i.Pickup == null || i.Anchor == null) continue;
                i.Anchor.Configure(i.OldKey, i.OldPos, i.OldRot, i.OldUpside);
                i.Anchor.hangUpsideDown = i.OldHang;
                i.Anchor.Apply();
            }
            catch (System.Exception e) { Plugin.LogOnce("Hotel items, putting back: " + e.Message); }
        }
        Items.Clear();
    }
}
