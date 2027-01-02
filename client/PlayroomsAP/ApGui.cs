using System;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace PlayroomsAP;

public class ApGui : MonoBehaviour
{
    public ApGui(IntPtr ptr) : base(ptr) { }

    static bool _registered;
    static GameObject _host;
    public static bool Visible = true;

    string _server, _slot, _password;
    bool _cursorWasLocked;
    float _hideAt = -1;

    [HideFromIl2Cpp] public static void Create()
    {
        if (_host != null || !Plugin.ShowWindow.Value) return;
        try
        {
            if (!_registered) { Plugin.Crumb("gui: register"); ClassInjector.RegisterTypeInIl2Cpp<ApGui>(); _registered = true; }
            Plugin.Crumb("gui: create");
            _host = new GameObject("PlayroomsAP_GUI");
            DontDestroyOnLoad(_host);
            _host.hideFlags = HideFlags.HideAndDontSave;
            _host.AddComponent<ApGui>();
            Plugin.Crumb("gui: ok");
            Toasts.Add("Playrooms Archipelago " + Plugin.Version, "Press F8 for the connection window");
        }
        catch (Exception e) { Plugin.Logger.LogError("Connection window failed: " + e); }
    }

    void Start()
    {
        _server = Plugin.Server.Value;
        _slot = Plugin.Slot.Value;
        _password = Plugin.Password.Value;
        Visible = !ApClient.Connected;
    }

    static bool _openFromMenu, _closeFromMenu;
    public static void ShowFromMenu() { _openFromMenu = true; }
    public static void HideFromMenu() { _closeFromMenu = true; }

    void Update()
    {
        try { Plugin.PatchMenu(); } catch (Exception e) { Plugin.LogOnce("Menu hooks: " + e.Message); }
        try { if (ApSaves.AtMenu) { ApSaves.Migrate(); ApSaves.RestoreAmount(); ApSaves.EnsureMenuButton(); ApSaves.LogSlotPaths(); ApClient.ProcessMainThreadQueue(); } } catch (Exception e) { Plugin.LogOnce("Menu: " + e.Message); }
        if (_openFromMenu) { _openFromMenu = false; SetVisible(true); }
        if (_closeFromMenu) { _closeFromMenu = false; SetVisible(false); }
        if (_hideAt >= 0 && Time.unscaledTime >= _hideAt) { _hideAt = -1; SetVisible(false); }
        try { Multiplayer.Tick(); } catch (Exception e) { Plugin.LogOnce("Multiplayer: " + e.Message); }
        try { Glow.Update(); } catch (Exception e) { Plugin.LogOnce("Glow: " + e.Message); }
    }

    [HideFromIl2Cpp] void SetVisible(bool v)
    {
        if (v == Visible) return;
        Visible = v;
        if (!v) _focus = -1;
        if (v) { _cursorWasLocked = Cursor.lockState == CursorLockMode.Locked; }
        else if (_cursorWasLocked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    static readonly System.Collections.Generic.HashSet<string> Broken = new();

    [HideFromIl2Cpp] static T Try<T>(string name, Func<T> f, T fallback)
    {
        if (Broken.Contains(name)) return fallback;
        try { return f(); }
        catch (Exception ex) { Broken.Add(name); Plugin.Crumb($"gui: {name} unavailable ({ex.Message})"); return fallback; }
    }
    [HideFromIl2Cpp] static void Try(string name, Action f) => Try<bool>(name, () => { f(); return true; }, false);

    void OnGUI()
    {
        try { Draw(); }
        catch (Exception ex) { Plugin.CrumbOnce("gui error: " + ex.Message); }
    }

    [HideFromIl2Cpp] void Draw()
    {
        var e = Event.current;
        if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.F8) { SetVisible(!Visible); e.Use(); }
        if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.P && !Visible && !MpVisible) GameBridge.NightKey();
        if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.O && !Visible && !MpVisible) Buffs.ClearKey();
        if (e != null && e.type == EventType.Repaint) DrawToasts();
        if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.F7 && !(Visible && _focus >= 0)) { MpVisible = !MpVisible; Multiplayer.CloseWindow = false; e.Use(); }
        if (MpVisible) DrawMultiplayer();
        if (!Visible) return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        float x = 20, y = 20, w = 360;
        Plugin.CrumbOnce("gui: drawn");
        HandleTyping(e);
        bool menu = ApSaves.AtMenu;
        bool saves = menu && ApClient.Connected && !ApClient.Remote;
        Try("Box", () => GUI.Box(new Rect(x, y, w, saves ? 250 + SavesHeight() : 250), "Archipelago (F8 to hide)"));
        Field(0, "Server:port", ref _server, x, y + 30, w, false);
        Field(1, "Slot name", ref _slot, x, y + 60, w, false);
        Field(2, "Password", ref _password, x, y + 90, w, true);

        if (!ApClient.Connected)
        {
            if (Try("Button", () => GUI.Button(new Rect(x + 10, y + 125, 165, 30), "Connect"), false)) DoConnect();
        }
        else if (Try("Button", () => GUI.Button(new Rect(x + 10, y + 125, 165, 30), "Disconnect"), false)) ApClient.Disconnect();
        if (Try("Button", () => GUI.Button(new Rect(x + 185, y + 125, 165, 30), "Hide"), false)) SetVisible(false);

        var status = ApClient.Connected ? $"Connected as {ApClient.SlotName}" : (ApClient.Status ?? "");
        Try("Label", () => GUI.Label(new Rect(x + 10, y + 165, w - 20, 40), status));
        Try("Label", () => GUI.Label(new Rect(x + 10, y + 205, w - 20, 40),
            menu ? "Connect here, then pick your AP save below." : "Click a box, then type. Tab = next box, Enter = connect, Ctrl+V = paste."));
        if (saves) DrawSaves(x, y + 250, w);
    }

    public static bool MpVisible;

    [HideFromIl2Cpp] void DrawMultiplayer()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        float w = 320, x = Screen.width - w - 20, y = 20;
        var hosts = Multiplayer.Hosts;
        bool idle = Multiplayer.Mode == Multiplayer.Role.None;
        float h = 120 + (idle ? 35 * Mathf.Max(1, hosts.Count) : 0);
        Try("Box", () => GUI.Box(new Rect(x, y, w, h), "Multiplayer (F7 to hide)"));
        if (!Multiplayer.SteamReady)
        {
            Try("Label", () => GUI.Label(new Rect(x + 10, y + 30, w - 20, 40), "Steam isn't running."));
            return;
        }
        if (idle)
        {
            if (Try("Button", () => GUI.Button(new Rect(x + 10, y + 30, w - 20, 30), "Host a game"), false)) Multiplayer.Host();
            float yy = y + 70;
            if (hosts.Count == 0)
                Try("Label", () => GUI.Label(new Rect(x + 10, yy, w - 20, 30), Multiplayer.FriendsPlaying == 0 ? "No Steam friends are in Playrooms." : $"Friends in Playrooms: {Multiplayer.FriendsPlaying}, none hosting."));
            foreach (var hst in hosts)
            {
                var target = hst;
                float by = yy;
                string label = $"Join {target.Name}" + (target.Version != Plugin.Version ? $" (has {target.Version})" : "");
                if (Try("Button", () => GUI.Button(new Rect(x + 10, by, w - 20, 30), label), false)) Multiplayer.Join(target);
                yy += 35;
            }
        }
        else if (Try("Button", () => GUI.Button(new Rect(x + 10, y + 30, w - 20, 30), "Leave"), false)) Multiplayer.Leave();
        else if (MpVisible && Multiplayer.CloseWindow) { Multiplayer.CloseWindow = false; MpVisible = false; }
        var status = Multiplayer.Status;
        Try("Label", () => GUI.Label(new Rect(x + 10, y + h - 45, w - 20, 40), status));
    }

    [HideFromIl2Cpp] static string Hours(float s) => s <= 0 ? "" : $" ({(int)(s / 3600)}h {(int)(s / 60) % 60}m)";

    [HideFromIl2Cpp] float SavesHeight()
    {
        var cur = ApSaves.Current;
        if (cur != null && ApSaves.Exists(cur.Slot)) return 45;
        int n = 0;
        if (!Christmas.On) for (int i = 0; i < ApSaves.VanillaSlotCount; i++) if (ApSaves.Exists(i)) n++;
        return 65 + (n > 0 ? 20 + 35 * n : 0);
    }

    [HideFromIl2Cpp] void DrawSaves(float x, float y, float w)
    {
        var cur = ApSaves.Current;
        if (cur != null && ApSaves.Exists(cur.Slot))
        {
            if (Try("Button", () => GUI.Button(new Rect(x + 10, y, w - 20, 30), "Play AP save" + Hours(ApSaves.PlayTime(cur.Slot))), false)) ApSaves.PlayExisting();
            return;
        }
        Try("Label", () => GUI.Label(new Rect(x + 10, y, w - 20, 22), "No AP save for this seed yet."));
        if (Try("Button", () => GUI.Button(new Rect(x + 10, y + 25, w - 20, 30), "Start new AP save"), false)) ApSaves.StartNew();
        if (Christmas.On) return;
        float yy = y + 65;
        bool header = false;
        for (int i = 0; i < ApSaves.VanillaSlotCount; i++)
        {
            if (!ApSaves.Exists(i)) continue;
            if (!header)
            {
                header = true;
                float hy = yy;
                Try("Label", () => GUI.Label(new Rect(x + 10, hy, w - 20, 22), "Or copy an existing save (the original is kept):"));
                yy += 20;
            }
            int slot = i;
            float by = yy;
            if (Try("Button", () => GUI.Button(new Rect(x + 10, by, w - 20, 30), $"Copy save {slot + 1}" + Hours(ApSaves.PlayTime(slot))), false)) ApSaves.Import(slot);
            yy += 35;
        }
    }

    [HideFromIl2Cpp]
    void DrawToasts()
    {
        float now = Time.unscaledTime;
        Toasts.Update(now);
        if (Toasts.Visible.Count == 0) return;
        float w = 360, h = 52, x = Screen.width - w - 20, y = 20;
        var old = Try("color", () => GUI.color, Color.white);
        foreach (var t in Toasts.Visible)
        {
            float left = Toasts.Duration - (now - t.Shown);
            float a = Mathf.Clamp01(left / Toasts.Fade) * Mathf.Clamp01((now - t.Shown) / 0.2f);
            Try("color", () => GUI.color = new Color(1f, 1f, 1f, a));
            var r = new Rect(x, y, w, h);
            Try("Box", () => GUI.Box(r, ""));
            Try("Box", () => GUI.Box(r, ""));
            Try("Label", () => GUI.Label(new Rect(x + 10, y + 5, w - 20, 20), LetterLock.Hide(t.Title)));
            Try("Label", () => GUI.Label(new Rect(x + 10, y + 25, w - 20, 22), LetterLock.Hide(t.Body)));
            y += h + 6;
        }
        Try("color", () => GUI.color = old);
    }

    int _focus = -1;

    [HideFromIl2Cpp] void Field(int id, string label, ref string value, float x, float y, float w, bool secret)
    {
        value ??= "";
        Try("Label", () => GUI.Label(new Rect(x + 10, y, 90, 22), label));
        bool caret = _focus == id && ((int)(Time.unscaledTime * 2) % 2 == 0);
        string shown = (secret ? new string('*', value.Length) : value) + (caret ? "|" : (_focus == id ? " " : ""));
        if (Try("Button", () => GUI.Button(new Rect(x + 100, y, w - 110, 22), shown), false)) _focus = id;
    }

    [HideFromIl2Cpp] ref string FocusedValue()
    {
        switch (_focus) { case 0: return ref _server; case 1: return ref _slot; default: return ref _password; }
    }

    [HideFromIl2Cpp] void HandleTyping(Event e)
    {
        if (e == null || e.type != EventType.KeyDown || _focus < 0) return;
        ref string v = ref FocusedValue();
        v ??= "";
        var key = e.keyCode;
        if (key == KeyCode.Backspace) { if (v.Length > 0) v = v.Substring(0, v.Length - 1); e.Use(); return; }
        if (key == KeyCode.Tab) { _focus = (_focus + 1) % 3; e.Use(); return; }
        if (key == KeyCode.Return || key == KeyCode.KeypadEnter) { _focus = -1; DoConnect(); e.Use(); return; }
        if (key == KeyCode.Escape) { _focus = -1; e.Use(); return; }
        if (key == KeyCode.V && (e.control || e.command))
        {
            var clip = Try<string>("Clipboard", () => GUIUtility.systemCopyBuffer, null);
            if (string.IsNullOrEmpty(clip)) clip = WinClipboard.Read();
            if (!string.IsNullOrEmpty(clip)) v += clip.Trim();
            e.Use(); return;
        }
        char c = e.character;
        if (c >= ' ' && c != (char)127) { v += c; e.Use(); }
    }

    [HideFromIl2Cpp] void DoConnect()
    {
        if (!ApSaves.AtMenu && !ApSaves.OnApSlot)
        {
            ApClient.Status = "This is a normal save. Use the Archipelago button on the main menu.";
            return;
        }
        Plugin.Server.Value = (_server ?? "").Trim();
        Plugin.Slot.Value = (_slot ?? "").Trim();
        Plugin.Password.Value = _password ?? "";
        Plugin.Instance.Config.Save();
        ApClient.Status = "Connecting...";
        ApClient.Connect(Plugin.Server.Value, Plugin.Slot.Value, Plugin.Password.Value);
        if (ApClient.Connected && !ApSaves.AtMenu)
        {
            var cur = ApSaves.Current;
            if (cur == null || cur.Slot != ApSaves.ActiveSlot)
            {
                ApClient.Disconnect();
                ApClient.Status = "This AP save belongs to a different seed or slot.";
                return;
            }
            _hideAt = Time.unscaledTime + 2f; GameBridge.ApplySkillPriceScale();
        }
    }
}

static class WinClipboard
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool CloseClipboard();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);

    public static string Read()
    {
        if (!OpenClipboard(IntPtr.Zero)) return "";
        try
        {
            var h = GetClipboardData(13);
            if (h == IntPtr.Zero) return "";
            var p = GlobalLock(h);
            try { return System.Runtime.InteropServices.Marshal.PtrToStringUni(p) ?? ""; }
            finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }

}
