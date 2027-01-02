using System.Collections.Generic;

namespace PlayroomsAP;

public static class ItemHandler
{
    public static bool ApplyingDeath;

    public static bool Granting;
    static bool _recovering;

    static bool _dirty = true;
    static int _seenCount = -1;

    public static void OnReceived() { _dirty = true; ApplyPending(); }

    public static void ApplyPending()
    {
        if (!GameBridge.InGame || !ApClient.Connected || !ApSaves.OnMatchingSave) return;
        ApClient.ApItem[] all;
        try { all = ApClient.ReceivedItems.ToArray(); }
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
                if (i >= st.ConsumedCount && _recovering && gameRef.StartsWith("trap:"))
                    Plugin.Logger.LogInfo($"Death: not repeating {all[i].ItemName}, it already went off");
                else if (i >= st.ConsumedCount)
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
                if (kind is not ("key" or "tool" or "skill" or "vent" or "clock" or "advent" or "repairkit" or ColorLock.Kind or LetterLock.Kind or "candy" or Christmas.ResetRef or Christmas.GingerbreadRef)) continue;
                if (kv.Value <= had) continue;
                st.Received[kv.Key] = kv.Value;
                switch (kind)
                {
                    case "candy": if (!ApClient.Remote) Christmas.GiveCandy(int.Parse(arg) * (kv.Value - had)); break;
                    case LetterLock.Kind: if (had == 0) LetterLock.Received(arg); break;
                    case ColorLock.Kind: if (had == 0) ColorLock.Received(arg); break;
                    case "key": GameBridge.SetStatistic(arg, 1); GameBridge.RefreshDoors(); break;
                    case "tool": GameBridge.EnsurePurchase(arg, kv.Value); break;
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
            case "cash" or "pickup" when ApClient.Remote: return;
            case "cash": GameBridge.GrantCash(int.Parse(arg)); break;
            case "balls": GameBridge.GrantBonusBalls(int.Parse(arg)); break;
            case "buff": Buffs.Track(GameBridge.ApplyBuff(arg), name); break;
            case "trap":
                if (ApClient.Remote) return;
                if (arg == "lights_out") Multiplayer.ToAllGuests(arg);
                else if (Multiplayer.TrapHitsGuest(arg, name)) return;
                GameBridge.Trap(arg);
                break;
            case "pickup": GameBridge.BallPickUp(int.Parse(arg)); break;
            default: return;
        }
        Plugin.Logger.LogInfo($"Applied {name}");
    }

    static float _recoverAt = -1f;

    public static void OnGameSaved()
    {
        if (!ApClient.Connected || !ApSaves.OnMatchingSave) return;
        var st = SaveState.Current;
        if (st.ConsumedCount < 0) return;
        st.ConsumedAtSave = st.ConsumedCount;
        SaveState.Save();
        Plugin.Crumb($"autosave: {st.ConsumedAtSave} one-shot items in the save");
    }

    public static void OnDeathReload()
    {
        PuppetTrap.Reset();
        WorldSync.OnReload();
        _recoverAt = UnityEngine.Time.unscaledTime + 4f;
        Plugin.Logger.LogInfo("Death: the game went back to its last save, items will be re-synced");
    }

    public static void Tick()
    {
        if (_recoverAt < 0 || UnityEngine.Time.unscaledTime < _recoverAt || !GameBridge.InGame) return;
        _recoverAt = -1f;
        if (!ApClient.Connected || !ApSaves.OnMatchingSave) return;
        RecoverAfterDeath();
    }

    static void RecoverAfterDeath()
    {
        var st = SaveState.Current;
        int before = st.ConsumedCount;
        if (st.ConsumedAtSave >= 0 && st.ConsumedAtSave < st.ConsumedCount) st.ConsumedCount = st.ConsumedAtSave;
        var permanent = new List<string>();
        foreach (var k in st.Received.Keys)
        {
            var kind = k.Split(':')[0];
            if (kind is "key" or "tool" or "skill" or "vent" or "clock") permanent.Add(k);
        }
        foreach (var k in permanent) st.Received.Remove(k);
        _dirty = true;
        _seenCount = -1;
        Plugin.Logger.LogInfo($"Death: re-syncing {permanent.Count} kinds of permanent item and one-shot items {st.ConsumedCount}..{before}");
        _recovering = true;
        try { ApplyPending(); }
        finally { _recovering = false; }
        GameBridge.Notify("Re-synced the items you received from the multiworld.");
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
                if (parts[0] == "tool") GameBridge.EnsurePurchase(parts[1], kv.Value);
            }
            GameBridge.ReevaluateRewards();
        }
        finally { Granting = false; }
        _dirty = true;
    }
}
