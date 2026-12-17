using System.Collections.Generic;

namespace PlayroomsAP;

public static class ItemHandler
{
    public static bool ApplyingDeath;
    public static bool Granting;

    static bool _dirty = true;
    static int _seenCount = -1;

    public static void OnReceived() { _dirty = true; ApplyPending(); }

    public static void ApplyPending()
    {
        if (!GameBridge.InGame || !ApClient.Connected || !ApSaves.OnMatchingSave) return;
        Archipelago.MultiClient.Net.Models.ItemInfo[] all;
        try { all = System.Linq.Enumerable.ToArray(ApClient.Session.Items.AllItemsReceived); }
        catch { return; }
        if (!_dirty && all.Length == _seenCount) return;
        _dirty = false;
        _seenCount = all.Length;

        var st = SaveState.Current;
        if (st.ConsumedCount < 0) st.ConsumedCount = st.AppliedItemIndex;
        var counts = new Dictionary<string, int>();
        var names = new Dictionary<string, string>();
        Granting = true;
        try
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (!ApClient.Items.TryGetValue(all[i].ItemId, out var gameRef)) continue;
                counts[gameRef] = (counts.TryGetValue(gameRef, out var c) ? c : 0) + 1;
                names[gameRef] = all[i].ItemName;
                if (i >= st.ConsumedCount)
                {
                    try { ApplyOneShot(gameRef, all[i].ItemName); }
                    catch (System.Exception e) { Plugin.LogOnce($"Item {all[i].ItemName} ({gameRef}) failed and was skipped: {e.Message}"); }
                }
            }
            if (all.Length > st.ConsumedCount) st.ConsumedCount = all.Length;

            foreach (var kv in counts)
            {
                var parts = kv.Key.Split(':');
                string kind = parts[0], arg = parts.Length > 1 ? parts[1] : "";
                int had = st.Get(st.Received, kv.Key);
                if (kind == "reward")
                {
                    if (st.Rewards.Add(arg)) { GameBridge.ReevaluateRewards(); Plugin.Logger.LogInfo($"Applied {names[kv.Key]}"); }
                    continue;
                }
                if (kind == "rainbowscanner")
                {
                    if (st.Get(st.Received, kv.Key) == 0) { st.Received[kv.Key] = 1; Plugin.Logger.LogInfo("Applied Rainbow Scanner Mod"); GameBridge.Notify("Rainbow Scanner Mod installed: the scanner now marks Rainbow Balls in gold."); }
                    continue;
                }
                if (kind == "ballie")
                {
                    if (st.Get(st.Received, kv.Key) == 0) { st.Received[kv.Key] = 1; Plugin.Logger.LogInfo("Applied Ballie"); GameBridge.Notify("Ballie is back on the computer!"); }
                    continue;
                }
                if (kind is not ("key" or "tool" or "skill" or "vent" or "clock")) continue;
                if (kv.Value <= had) continue;
                st.Received[kv.Key] = kv.Value;
                switch (kind)
                {
                    case "key": GameBridge.SetStatistic(arg, 1); GameBridge.RefreshDoors(); break;
                    case "tool": GameBridge.GrantPurchase(arg, kv.Value); break;
                    case "skill": GameBridge.EnsureSkillLevel(arg, kv.Value); break;
                    case "vent": case "clock": GameBridge.Unlock(arg); break;
                }
                Plugin.Logger.LogInfo($"Applied {names[kv.Key]} ({had} -> {kv.Value})");
            }
        }
        catch (System.Exception e) { Plugin.Logger.LogError("Applying items failed: " + e); _dirty = true; }
        finally { Granting = false; }
        SaveState.Save();
    }

    static void ApplyOneShot(string gameRef, string name)
    {
        var parts = gameRef.Split(':');
        string kind = parts[0], arg = parts.Length > 1 ? parts[1] : "";
        switch (kind)
        {
            case "cash": GameBridge.GrantCash(int.Parse(arg)); break;
            case "balls": GameBridge.GrantBonusBalls(int.Parse(arg)); break;
            case "buff": Buffs.Track(GameBridge.ApplyBuff(arg), name); break;
            case "trap": GameBridge.Trap(arg); break;
            case "pickup": GameBridge.BallPickUp(int.Parse(arg)); break;
            default: return;
        }
        Plugin.Logger.LogInfo($"Applied {name}");
    }

    public static void ResyncAfterLoad()
    {
        var st = SaveState.Current;
        Granting = true;
        try
        {
            foreach (var kv in st.Received)
            {
                var parts = kv.Key.Split(':');
                if (parts[0] == "key") { GameBridge.SetStatistic(parts[1], 1); GameBridge.RefreshDoors(); }
                if (parts[0] == "vent" || parts[0] == "clock") GameBridge.Unlock(parts[1]);
                if (parts[0] == "skill") GameBridge.EnsureSkillLevel(parts[1], kv.Value);
            }
            GameBridge.ReevaluateRewards();
        }
        finally { Granting = false; }
        _dirty = true;
    }
}
