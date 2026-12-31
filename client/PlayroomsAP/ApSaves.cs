using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Newtonsoft.Json;
using TwoPixels.BackroomCleaner;
using TwoPixels.UserInterfaces;
using TwoPixels.Utilities;
using TwoPixels.Windows95;
using UnityEngine;

namespace PlayroomsAP;

public static class ApSaves
{
    public const int FirstSlot = 10000;
    const int OldFirstSlot = 100;

    public class Entry { public int Slot; public int Mode = -1; }
    class Data { public Dictionary<string, Entry> Saves = new(); public int Last = -1; }

    static Data _data;
    static string Path => System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "PlayroomsAP", "saves.json");

    static Data D
    {
        get
        {
            if (_data != null) return _data;
            try { _data = File.Exists(Path) ? JsonConvert.DeserializeObject<Data>(File.ReadAllText(Path)) : null; }
            catch (Exception e) { Plugin.Logger.LogWarning("saves.json: " + e.Message); }
            return _data ??= new Data();
        }
    }

    static void Save()
    {
        try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)); File.WriteAllText(Path, JsonConvert.SerializeObject(D, Formatting.Indented)); }
        catch (Exception e) { Plugin.Logger.LogWarning("saves.json: " + e.Message); }
    }

    const int NormalGuestSlot = 19999;
    public static int GuestSlot => Christmas.On ? Christmas.GuestSlot : NormalGuestSlot;
    public static bool IsGuestSlot(int slot) => slot is NormalGuestSlot or Christmas.GuestSlot;
    static readonly Entry GuestEntry = new() { Slot = NormalGuestSlot };

    public static string Key => ApClient.Connected && !ApClient.Remote ? $"{ApClient.Seed}_{ApClient.SlotName}" : null;
    public static Entry Current => ApClient.Remote ? GuestEntry : Key != null && D.Saves.TryGetValue(Key, out var e) ? e : null;
    public static string OwnerOf(int slot) => D.Saves.FirstOrDefault(kv => kv.Value.Slot == slot).Key;
    public static int LastSlot => D.Last;

    static TwoPixelsEasyAutoSaveHelper Helper { get { try { return TwoPixelsEasyAutoSaveHelper.Instance; } catch { return null; } } }

    public static int ActiveSlot { get { var h = Helper; try { return h != null && h.HasActiveSlot ? h.ActiveSlot : -1; } catch { return -1; } } }
    public static bool OnApSlot => ActiveSlot >= FirstSlot;
    public static bool Exists(int slot) { try { return TwoPixelsEasyAutoSaveHelper.SlotExists(slot); } catch { return false; } }

    public static float PlayTime(int slot)
    {
        try { var m = TwoPixelsEasyAutoSaveHelper.GetSlotMeta(slot); return m != null ? m.PlayTimeSeconds : 0; } catch { return 0; }
    }

    public static int VanillaSlotCount { get { try { return GameManager.Instance.SaveSlotAmount; } catch { return 3; } } }

    static float _nextMenuCheck;
    static bool _atMenu = true;
    static Windows95MainMenu _view;

    public static bool AtMenu
    {
        get
        {
            if (Time.unscaledTime < _nextMenuCheck) return _atMenu;
            _nextMenuCheck = Time.unscaledTime + 0.5f;
            try
            {
                _view = UnityEngine.Object.FindObjectOfType<Windows95MainMenu>();
                _atMenu = _view != null && _view.gameObject.activeInHierarchy;
            }
            catch { _atMenu = false; }
            return _atMenu;
        }
    }

    public static bool OnMatchingSave => ApClient.Connected && !AtMenu && Current != null && Current.Slot == ActiveSlot;

    public static void Guard()
    {
        if (AtMenu) return;
        int active = ActiveSlot;
        if (active < 0 || IsGuestSlot(active)) return;
        if (D.Last != (active >= FirstSlot ? active : -1)) { D.Last = active >= FirstSlot ? active : -1; Save(); }
        if (!ApClient.Connected) return;
        if (active < FirstSlot)
        {
            Drop("Archipelago disconnected: this is a normal save. Use the Archipelago button on the main menu.");
            return;
        }
        var cur = Current;
        if (cur == null || cur.Slot != active)
        {
            var owner = OwnerOf(active);
            Drop(owner == null
                ? "Archipelago disconnected: this AP save isn't linked to the connected seed."
                : "Archipelago disconnected: this AP save belongs to a different seed or slot.");
        }
    }

    static void Drop(string why)
    {
        Plugin.Logger.LogWarning(why);
        ApClient.Disconnect();
        ApClient.Status = why;
        GameBridge.Notify(why);
    }

    public static int Expect = -1;
    static bool _allowVanillaStart;

    static MainMenuCanvas Canvas { get { try { return UnityEngine.Object.FindObjectOfType<MainMenuCanvas>(); } catch { return null; } } }

    static string PathOf(int slot) => TwoPixelsEasyAutoSaveHelper.GetSlotSettings(slot).FullPath;

    public static bool SaveBlocked
    {
        get
        {
            try
            {
                var p = typeof(TwoPixelsEasyAutoSaveHelper).GetProperty("CheckpointsBlocked");
                return (bool)p.GetValue(p.GetMethod.IsStatic ? null : Helper);
            }
            catch { return false; }
        }
    }

    public static void SaveNow()
    {
        var m = typeof(TwoPixelsEasyAutoSaveHelper).GetMethod("SaveGame", Type.EmptyTypes);
        m.Invoke(m.IsStatic ? null : Helper, null);
    }

    public static DateTime SavedAt { get { try { return File.GetLastWriteTimeUtc(PathOf(ActiveSlot)); } catch { return DateTime.MinValue; } } }
    public static byte[] ReadActive() => File.ReadAllBytes(PathOf(ActiveSlot));

    public static void WriteActive(byte[] save)
    {
        string to = PathOf(ActiveSlot);
        var now = File.Exists(to) ? File.ReadAllBytes(to) : Array.Empty<byte>();
        if (now.AsSpan().SequenceEqual(save)) return;
        File.WriteAllBytes(to, save);
        Plugin.Logger.LogInfo($"Multiplayer: put the shared save ({save.Length} bytes) in slot {ActiveSlot}");
    }

    public static void RestoreLast() => Helper.RestoreLastSave();

    public static void PlayGuest(byte[] save, int mode)
    {
        string to = PathOf(GuestSlot);
        try { File.Delete(to + ".bac"); } catch { }
        File.WriteAllBytes(to, save);
        GuestEntry.Slot = GuestSlot;
        GuestEntry.Mode = mode;
        if (Christmas.On) Christmas.DeleteGuestProfile();
        Plugin.Logger.LogInfo($"Multiplayer: wrote the host's save ({save.Length} bytes) to slot {GuestSlot}");
        Start(GuestSlot, false, mode);
    }

    public static bool InGuestWorld => !AtMenu && IsGuestSlot(ActiveSlot);

    public static void LeaveGuestWorld()
    {
        if (!InGuestWorld) return;
        try { GameManager.Instance.ReturnToMainMenu(); }
        catch (Exception e) { Plugin.Logger.LogError("Multiplayer: return to menu: " + e); }
    }

    public static void DeleteGuestSave()
    {
        try
        {
            bool had = false;
            foreach (int slot in new[] { NormalGuestSlot, Christmas.GuestSlot })
            {
                string p = PathOf(slot);
                if (!File.Exists(p)) continue;
                had = true;
                foreach (var f in new[] { p, p + ".bac" }) if (File.Exists(f)) File.Delete(f);
                if (slot == Christmas.GuestSlot) Christmas.DeleteGuestProfile();
            }
            if (had) Plugin.Logger.LogInfo("Multiplayer: removed the borrowed copy of the host's save");
        }
        catch (Exception e) { Plugin.LogOnce("Guest save cleanup: " + e.Message); }
    }

    static int NewSlot()
    {
        int s = Christmas.On ? Christmas.FirstSlot : FirstSlot;
        var used = new HashSet<int>(D.Saves.Values.Select(v => v.Slot));
        while (used.Contains(s) || Exists(s)) s++;
        return s;
    }

    static Entry Claim()
    {
        var key = Key;
        if (key == null) return null;
        if (!D.Saves.TryGetValue(key, out var e)) { e = new Entry { Slot = NewSlot() }; D.Saves[key] = e; Save(); }
        return e;
    }

    public static void PlayExisting()
    {
        var e = Current;
        if (e == null || !Exists(e.Slot)) { GameBridge.Notify("No AP save for this seed yet."); return; }
        int mode = e.Mode;
        if (mode < 0) { try { mode = (int)GameManager.Instance.GetSlotMode(e.Slot); } catch { mode = 0; } }
        Start(e.Slot, false, mode);
    }

    public static void StartNew()
    {
        var e = Claim();
        if (e == null) return;
        _resetOnActivate = e.Slot;
        Plugin.Logger.LogInfo($"New AP save in slot {e.Slot} for {Key}");
        var c = Canvas;
        if (c == null) { GameBridge.Notify("Main menu not found."); return; }
        Expect = e.Slot;
        try { c.OpenModePicker(e.Slot); }
        catch (Exception ex) { Expect = -1; Plugin.Logger.LogError("Mode picker: " + ex); }
    }

    public static void Import(int vanillaSlot)
    {
        var e = Claim();
        if (e == null) return;
        try
        {
            string from = TwoPixelsEasyAutoSaveHelper.GetSlotSettings(vanillaSlot).FullPath, to = TwoPixelsEasyAutoSaveHelper.GetSlotSettings(e.Slot).FullPath;
            Plugin.Logger.LogInfo($"Copying save slot {vanillaSlot + 1} ({from}) to AP save {e.Slot} ({to}) for {Key}");
            File.Copy(from, to, true);
            try { e.Mode = (int)GameManager.Instance.GetSlotMode(vanillaSlot); } catch { }
            Save();
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogError("Import failed: " + ex);
            GameBridge.Notify("Couldn't copy that save: " + ex.Message);
            return;
        }
        Start(e.Slot, false, e.Mode < 0 ? 0 : e.Mode);
    }

    static void Start(int slot, bool fresh, int mode)
    {
        var c = Canvas;
        if (c == null) { GameBridge.Notify("Main menu not found."); return; }
        Expect = slot;
        ApGui.HideFromMenu();
        Plugin.Logger.LogInfo($"Starting AP save {slot} (fresh={fresh}, mode={mode})");
        Widen(slot);
        try { c.StartGame(slot, fresh, (GameModeType)mode); }
        catch (Exception ex) { Expect = -1; Plugin.Logger.LogError("StartGame: " + ex); }
    }

    static int _origAmount = -1;
    static bool _activating;
    static float _activatingSince;

    public static readonly System.Reflection.MethodInfo ActivateSaveFile = typeof(GameManager).GetMethod("ActivateSaveFile");

    public static void Widen(int slot)
    {
        if (ActivateSaveFile != null) return;
        try
        {
            var gm = GameManager.Instance;
            if (_origAmount < 0) _origAmount = gm.saveSlotAmount;
            if (gm.saveSlotAmount <= slot) gm.saveSlotAmount = slot + 1;
            _activating = true;
            _activatingSince = Time.unscaledTime;
        }
        catch (Exception e) { Plugin.Logger.LogError("Widen slots: " + e); }
    }

    static int _resetOnActivate = -1;

    public static void Activated(int slot)
    {
        _activating = false;
        if (slot >= FirstSlot && slot == _resetOnActivate && ApClient.Connected)
        {
            SaveState.Current = new SaveState();
            SaveState.Save();
            Plugin.Logger.LogInfo("Fresh AP save: mod progress for this seed reset");
        }
        _resetOnActivate = -1;
    }

    public static void RestoreAmount()
    {
        if (_origAmount < 0) return;
        if (_activating && Time.unscaledTime - _activatingSince < 120f) return;
        _activating = false;
        try { GameManager.Instance.saveSlotAmount = _origAmount; } catch { }
        _origAmount = -1;
    }

    public static int SavedMode(int slot)
    {
        if (slot < FirstSlot) return -1;
        if (IsGuestSlot(slot)) return GuestEntry.Mode;
        var key = OwnerOf(slot);
        return key != null ? D.Saves[key].Mode : -1;
    }

    public static void RecordMode(int slot, int mode)
    {
        var key = OwnerOf(slot);
        if (key == null || D.Saves[key].Mode == mode) return;
        D.Saves[key].Mode = mode;
        Save();
    }

    public static bool HandleContinue()
    {
        int last = D.Last;
        if (last < FirstSlot || !Exists(last)) return false;
        if (!ApClient.Connected)
        {
            ApClient.Status = "Connecting...";
            ApClient.Connect(Plugin.Server.Value, Plugin.Slot.Value, Plugin.Password.Value);
        }
        if (!ApClient.Connected)
        {
            GameBridge.Notify("Archipelago: " + ApClient.Status);
            ApGui.ShowFromMenu();
            return true;
        }
        var cur = Current;
        if (cur == null || cur.Slot != last)
        {
            GameBridge.Notify("Your last AP save belongs to a different seed or slot. Pick a save in the Archipelago window.");
            ApGui.ShowFromMenu();
            return true;
        }
        PlayExisting();
        return true;
    }

    public static bool BlockVanilla(int slot)
    {
        if (slot >= FirstSlot || !ApClient.Connected || _allowVanillaStart) return false;
        Plugin.Logger.LogInfo($"Blocked loading normal save {slot} while connected");
        try
        {
            var v = _view ?? UnityEngine.Object.FindObjectOfType<Windows95MainMenu>();
            v.Ask("Archipelago",
                "You're connected to Archipelago. Disconnect before playing a normal save.",
                "Disconnect",
                DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(new Action(() => { ApClient.Disconnect(); })),
                "Cancel");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Block dialog: " + e.Message); GameBridge.Notify("Disconnect from Archipelago (F8) before playing a normal save."); }
        return true;
    }

    static GameObject _button;

    public static void EnsureMenuButton()
    {
        if (!AtMenu || _view == null) return;
        if (_button != null) return;
        try
        {
            var load = _view.LoadButton;
            if (load == null) return;
            _button = UnityEngine.Object.Instantiate(load.gameObject, load.transform.parent);
            _button.name = "ArchipelagoButton";
            _button.transform.SetSiblingIndex(load.transform.GetSiblingIndex() + 1);
            foreach (var l in _button.GetComponentsInChildren<Win95LocalizedLabel>(true)) UnityEngine.Object.DestroyImmediate(l);
            foreach (var t in _button.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) t.text = "Archipelago";
            var b = _button.GetComponent<UnityEngine.UI.Button>();
            b.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            b.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(new Action(ApGui.ShowFromMenu)));
            Plugin.Logger.LogInfo("Added the Archipelago button to the main menu");
        }
        catch (Exception e) { Plugin.LogOnce("Menu button: " + e); }
    }

    static bool _migrated;

    public static void Migrate()
    {
        if (_migrated) return;
        _migrated = true;
        bool changed = false;
        foreach (var kv in D.Saves.ToList())
        {
            int old = kv.Value.Slot;
            if (old >= FirstSlot) continue;
            int target = FirstSlot + (old - OldFirstSlot);
            while (D.Saves.Values.Any(v => v.Slot == target) || Exists(target)) target++;
            try
            {
                string from = TwoPixelsEasyAutoSaveHelper.GetSlotSettings(old).FullPath;
                string to = TwoPixelsEasyAutoSaveHelper.GetSlotSettings(target).FullPath;
                foreach (var suffix in new[] { "", ".bac" })
                {
                    if (!File.Exists(from + suffix)) continue;
                    File.Copy(from + suffix, to + suffix, false);
                    var parked = from + suffix + ".ap-moved";
                    if (File.Exists(parked)) File.Delete(parked);
                    File.Move(from + suffix, parked);
                }
                Plugin.Logger.LogInfo($"Moved AP save {kv.Key} from slot {old} to {target}");
                if (D.Last == old) D.Last = target;
                kv.Value.Slot = target;
                changed = true;
            }
            catch (Exception e) { Plugin.Logger.LogError($"Could not move AP save {kv.Key} from slot {old}: {e.Message}"); }
        }
        if (D.Last >= OldFirstSlot && D.Last < FirstSlot) { D.Last = -1; changed = true; }
        if (changed) Save();
    }

    public static void LogSlotPaths()
    {
        try { Plugin.CrumbOnce($"save files: slot0={TwoPixelsEasyAutoSaveHelper.GetSlotSettings(0).FullPath} slot{FirstSlot}={TwoPixelsEasyAutoSaveHelper.GetSlotSettings(FirstSlot).FullPath}"); }
        catch (Exception e) { Plugin.CrumbOnce("save files: " + e.Message); }
    }
}

[HarmonyPatch]
static class MenuPatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.OnPlayClicked))]
    static bool Play()
    {
        try
        {
            if (ApSaves.HandleContinue()) return false;
            return !ApSaves.BlockVanilla(0);
        }
        catch (Exception e) { Plugin.Logger.LogError(e); return true; }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.OnNewGameButtonClicked))]
    static bool NewGame() => !ApSaves.BlockVanilla(0);

    [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.OnLoadButtonClicked))]
    static bool LoadGame() => !ApSaves.BlockVanilla(0);

    [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.OnSlotPicked))]
    static bool Picked(int slot) => !ApSaves.BlockVanilla(slot);

    [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.StartFromSlotWindow))]
    static bool FromWindow(int slot, GameModeType mode)
    {
        if (ApSaves.BlockVanilla(slot)) return false;
        if (slot >= ApSaves.FirstSlot) { ApSaves.Widen(slot); ApSaves.RecordMode(slot, (int)mode); }
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(MainMenuCanvas), nameof(MainMenuCanvas.StartGame))]
    static bool StartGame(int slot, bool freshStart, GameModeType mode)
    {
        if (ApSaves.BlockVanilla(slot)) return false;
        if (slot >= ApSaves.FirstSlot) { ApSaves.Expect = slot; ApSaves.Widen(slot); ApSaves.RecordMode(slot, (int)mode); }
        else ApSaves.Expect = -1;
        return true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameManager), nameof(GameManager.ActivateSlot))]
    static void ManagerActivated(int slot)
    {
        Plugin.Logger.LogInfo($"Game activated save slot {slot} (helper now on {ApSaves.ActiveSlot}, mode {GameMode.Current})");
        ApSaves.Activated(slot);
        int m = ApSaves.SavedMode(slot);
        if (m >= 0 && m != (int)GameModeType.Hardcore && (int)GameMode.Current != m)
        {
            Plugin.Logger.LogInfo($"Game mode {GameMode.Current} -> {(GameModeType)m} (from the AP save)");
            GameMode.Current = (GameModeType)m;
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameManager), nameof(GameManager.GetSlotMode))]
    static void SlotMode(int slot, ref GameModeType __result)
    {
        int m = ApSaves.SavedMode(slot);
        if (m >= 0) __result = (GameModeType)m;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.ActivateSlot))]
    static bool ManagerActivate(GameManager __instance, ref int slot, bool freshStart, GameModeType mode)
    {
        if (ApSaves.Expect >= ApSaves.FirstSlot && slot != ApSaves.Expect)
        {
            Plugin.Logger.LogWarning($"GameManager.ActivateSlot got {slot}, expected AP save {ApSaves.Expect}; using the AP save");
            slot = ApSaves.Expect;
        }
        if (slot >= ApSaves.FirstSlot && ApSaves.ActivateSaveFile != null)
        {
            Plugin.Logger.LogInfo($"Opening AP save {slot} directly (fresh={freshStart}, mode={mode})");
            try { ApSaves.ActivateSaveFile.Invoke(__instance, new object[] { slot, freshStart, mode }); }
            catch (Exception e) { Plugin.Logger.LogError("ActivateSaveFile: " + (e.InnerException ?? e)); }
            return false;
        }
        if (slot >= ApSaves.FirstSlot) ApSaves.Widen(slot);
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(TwoPixelsEasyAutoSaveHelper), nameof(TwoPixelsEasyAutoSaveHelper.ActivateSlot))]
    static void HelperActivate(ref int slot)
    {
        if (ApSaves.Expect >= ApSaves.FirstSlot && slot != ApSaves.Expect)
        {
            Plugin.Logger.LogWarning($"Save helper ActivateSlot got {slot}, expected AP save {ApSaves.Expect}; using the AP save");
            slot = ApSaves.Expect;
        }
        Plugin.Logger.LogInfo($"Activating save slot {slot}");
        ApSaves.Expect = -1;
    }
}
