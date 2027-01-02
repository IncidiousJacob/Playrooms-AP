using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace PlayroomsAP;

[BepInPlugin(Guid, "Playrooms Archipelago", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "ap.playrooms";
    public const string Version = "0.5.5";
    internal static ManualLogSource Logger;
    internal static ConfigEntry<string> Server, Slot, Password;
    internal static ConfigEntry<bool> ShowWindow, GlowEnabled;
    internal static ConfigEntry<float> GlowRange, GlowStrength;
    internal static Plugin Instance;
    internal static Harmony Harmony;
    static bool _gameplayPatched;

    internal static ConfigEntry<string> OnlyHooks;
    static readonly System.Type[] StartupHooks =
    {
        typeof(HookSkillsInit), typeof(HookRoomsInit), typeof(HookRewardsInit),
        typeof(HookStatusInit), typeof(HookRoomsUpdate), typeof(HookSkillsSeen), typeof(HookLoaded),
    };

    static bool Allowed(System.Type t)
    {
        var only = OnlyHooks?.Value;
        if (string.IsNullOrWhiteSpace(only)) return true;
        return System.Array.IndexOf(only.Split(','), t.Name) >= 0;
    }

    static readonly System.Collections.Generic.HashSet<System.Type> _patched = new();
    static bool _menuPatched;

    internal static void PatchMenu()
    {
        if (_menuPatched) return;
        _menuPatched = true;
        foreach (var cls in new[]
        {
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.UserInterfaces.MainMenuCanvas>.NativeClassPtr,
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.BackroomCleaner.GameManager>.NativeClassPtr,
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.Utilities.TwoPixelsEasyAutoSaveHelper>.NativeClassPtr,
        })
        {
            if (cls != System.IntPtr.Zero) Il2CppInterop.Runtime.IL2CPP.il2cpp_runtime_class_init(cls);
        }
        PatchClass(typeof(MenuPatches));
        PatchClass(typeof(Christmas.StartPatch));
    }

    internal static void PatchClass(System.Type t)
    {
        lock (_patched) if (!_patched.Add(t)) return;
        if (!Allowed(t)) { Crumb("skip " + t.Name); return; }
        Crumb("patch " + t.Name);
        try
        {
            foreach (var mb in ShareGuard.Targets(t))
            {
                var n = ShareGuard.ShareCount(mb);
                Crumb($"   target {mb.DeclaringType?.Name}.{mb.Name} shared={n}");
                if (n > 1)
                {
                    Logger.LogWarning($"Not hooking {t.Name}: {mb.DeclaringType?.Name}.{mb.Name} shares native code with {n - 1} other methods.");
                    Crumb("SHARED-SKIP " + t.Name);
                    return;
                }
            }
        }
        catch (System.Exception e) { Crumb($"target check failed for {t.Name}: {e.Message}"); }
        try { Harmony.CreateClassProcessor(t).Patch(); Crumb("ok " + t.Name); }
        catch (System.Exception e) { Logger.LogError($"Patch {t.Name} failed: {e}"); }
    }

    internal static void PatchGameplay()
    {
        if (_gameplayPatched) return;
        _gameplayPatched = true;
        PatchMenu();
        foreach (var cls in new[]
        {
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.Interactables.PurchaseInteractable>.NativeClassPtr,
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.Services.Skill.SkillService>.NativeClassPtr,
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.Services.Statistic.StatisticService>.NativeClassPtr,
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.Services.ProgressionReward.ProgressionRewardService>.NativeClassPtr,
            Il2CppInterop.Runtime.Il2CppClassPointerStore<TwoPixels.Enemy.EnemyService>.NativeClassPtr,
        })
        {
            if (cls != System.IntPtr.Zero) Il2CppInterop.Runtime.IL2CPP.il2cpp_runtime_class_init(cls);
        }
        foreach (var t in typeof(Plugin).Assembly.GetTypes())
        {
            if (System.Array.IndexOf(StartupHooks, t) >= 0) continue;
            if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            PatchClass(t);
        }
    }

    static readonly System.Collections.Generic.HashSet<string> _once = new();
    internal static void LogOnce(string msg) { lock (_once) if (_once.Add("log:" + msg)) Logger.LogWarning(msg); }
    internal static void CrumbOnce(string step) { lock (_once) if (_once.Add(step)) Crumb(step); }

    internal static void Crumb(string step)
    {
        try { System.IO.File.AppendAllText(System.IO.Path.Combine(Paths.BepInExRootPath, "playroomsap_crumbs.txt"), System.DateTime.Now.ToString("HH:mm:ss.fff ") + step + System.Environment.NewLine); }
        catch { }
    }

    public override void Load()
    {
        Logger = Log;
        Instance = this;

        try
        {
            var path = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "playroomsap.log");
            if (System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length > 2_000_000) System.IO.File.Delete(path);
            System.IO.File.AppendAllText(path, $"\n===== session {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} v{Version} =====\n");
            Log.LogEvent += (_, e) =>
            {
                try { lock (path) System.IO.File.AppendAllText(path, $"{System.DateTime.Now:HH:mm:ss} [{e.Level}] {e.Data}\n"); }
                catch { }
            };
        }
        catch { }
        Server = Config.Bind("Archipelago", "Server", "archipelago.gg:38281", "Server address and port");
        Slot = Config.Bind("Archipelago", "Slot", "", "Your slot (player) name");
        Password = Config.Bind("Archipelago", "Password", "", "Room password, if any");
        Performance.Bind(Config);
        GlowEnabled = Config.Bind("Visual", "CollectableGlow", true, "Collectables that are still checks glow when you are near them.");
        GlowRange = Config.Bind("Visual", "GlowRange", 8f, "How close (in metres) you need to be for a collectable to glow.");
        GlowStrength = Config.Bind("Visual", "GlowStrength", 2f, "Brightness of the glow.");
        ShowWindow = Config.Bind("UI", "ConnectionWindow", true, "Show the in-game connection window (F8 toggles it). Turn off if it causes problems.");
        OnlyHooks = Config.Bind("Debug", "OnlyHooks", "", "Comma-separated hook class names to enable (empty = all). For troubleshooting.");
        var autoQuit = Config.Bind("Debug", "AutoQuitSeconds", 0, "Testing only: exit the game after this many seconds (0 = off).");
        if (autoQuit.Value > 0)
        {
            var secs = autoQuit.Value;
            new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(secs * 1000);
                Crumb("autoquit");
                System.Environment.Exit(0);
            }) { IsBackground = true }.Start();
        }
        Harmony = new Harmony(Guid);
        foreach (var t in StartupHooks) PatchClass(t);
        Crumb("loaded");
        Logger.LogInfo($"Playrooms AP loaded. Connection settings: {Config.ConfigFilePath}");
    }
}

public static class ApDriver
{
    static float _nextPoll, _nextConnect, _loadAt = -1, _nextMaps;
    static bool _announced, _wasConnected;
    static System.IntPtr _roomsSeen;

    static void WatchForLoad(float now)
    {
        var rooms = GameBridge.Rooms;
        if (rooms != null && rooms.Pointer != _roomsSeen) { _roomsSeen = rooms.Pointer; _loadAt = now + 3f; }
        if (ApClient.Connected != _wasConnected) { _wasConnected = ApClient.Connected; if (_wasConnected && rooms != null) _loadAt = now + 1f; }
        if (_loadAt >= 0 && now >= _loadAt && GameBridge.InGame)
        {
            _loadAt = -1;
            Plugin.Crumb("save loaded");
            GameBridge.RebuildMaps();
            GameBridge.EnforceGameMode();
            GameBridge.ApplySkillPriceScale();
            GameBridge.ApplyPalette();
            Equipment.Reset();
            RainbowHunt.Reset();
            ArchipelagoExe.Reset();
            HotelLocks.Reset();
            SchoolLocks.Reset();
            AreaLocks.Reset();
            Lexi.Reset();
            Performance.Reset();
            SusanneTrap.Reset();
            PuppetTrap.Reset();
            ElfTrap.Reset();
            DoorPortals.Loaded();
            GameBridge.ReapplySkillTemplates();
            if (ApClient.Connected) { ItemHandler.ResyncAfterLoad(); ItemHandler.ApplyPending(); }
            _nextMaps = now + 15f;
        }

        if (_loadAt < 0 && GameBridge.InGame && now >= _nextMaps) { _nextMaps = now + 15f; GameBridge.RebuildMaps(); }
    }

    public static void Tick()
    {
        Plugin.PatchGameplay();
        ApClient.ProcessMainThreadQueue();
        var now = Time.unscaledTime;
        try { WatchForLoad(now); } catch (System.Exception e) { Plugin.Logger.LogError(e); }
        try { HotelItems.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Hotel items: " + e.Message); }
        try { DoorPortals.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Door portals: " + e.Message); }
        try { ItemHandler.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Item re-sync: " + e.Message); }
        try { SusanneTrap.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Susanne Trap: " + e.Message); }
        try { ColorLock.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Randomize Colors: " + e); }
        try { LetterLock.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Randomize Letters: " + e); }
        try { ScarePacing.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Scare pacing: " + e.Message); }
        try { Scares.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Scare Trap: " + e.Message); }
        try { PuppetTrap.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Weeping Puppet Trap: " + e.Message); }
        try { GameOverDismissedPatch.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Going back to the save: " + e.Message); }
        try { ElfTrap.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Elf Trap: " + e.Message); }
        try { Performance.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Performance: " + e.Message); }
        try { ApSaves.Guard(); } catch (System.Exception e) { Plugin.LogOnce("Save guard: " + e.Message); }
        if (ApSaves.AtMenu)
        {
            try { Christmas.AtMenu(); } catch (System.Exception e) { Plugin.LogOnce("Christmas, menu: " + e.Message); }
            return;
        }
        if (!ApClient.Connected)
        {
            if (ApClient.UserDisconnected || !ApSaves.OnApSlot || ApSaves.IsGuestSlot(ApSaves.ActiveSlot)) return;
            if (string.IsNullOrWhiteSpace(Plugin.Slot.Value))
            {
                if (!_announced) { GameBridge.Notify("Archipelago: press F8 to open the connection window."); _announced = true; }
                return;
            }
            if (now < _nextConnect) return;
            _nextConnect = now + 15f;
            ApClient.Connect(Plugin.Server.Value, Plugin.Slot.Value, Plugin.Password.Value);
            GameBridge.Notify("Archipelago: " + ApClient.Status);
            return;
        }
        if (!GameBridge.InGame || !ApSaves.OnMatchingSave) return;
        try { Ballie.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Ballie: " + e.Message); }
        try { Equipment.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Equipment: " + e.Message); }
        try { RainbowHunt.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Ball Hunt: " + e.Message); }
        try { ArchipelagoExe.Tick(); } catch (System.Exception e) { Plugin.LogOnce("archipelago.exe: " + e.Message); }
        try { HotelLocks.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Hotel locks: " + e.Message); }
        try { CozyDeathPatches.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Cozy DeathLink: " + e.Message); }
        try { Lexi.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Lexi: " + e.Message); }
        try { AreaLocks.Tick(); } catch (System.Exception e) { Plugin.LogOnce("Area locks: " + e.Message); }
        try { SchoolLocks.Tick(); } catch (System.Exception e) { Plugin.LogOnce("School locks: " + e.Message); }
        try { Buffs.Update(); } catch (System.Exception e) { Plugin.LogOnce("Buffs: " + e.Message); }
        if (now < _nextPoll) return;
        _nextPoll = now + 1f;
        ItemHandler.ApplyPending();
        LocationTracker.Poll();
        GameBridge.ClampSkillLevels();
        GameBridge.ApplyPalette();
    }
}
