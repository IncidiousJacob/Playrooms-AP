using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using TwoPixels.Windows95;
using UnityEngine;
using UnityEngine.UI;

namespace PlayroomsAP;

public static class ArchipelagoExe
{
    const string Title = "archipelago.exe";
    static Windows95Desktop _desktop;
    static Windows95Window _window;
    static Win95ListRow _icon, _start;
    static TextMeshProUGUI _left, _right, _header;
    static Win95Meter _meter;
    static Sprite _sprite;
    static int _tab;
    static float _nextRefresh, _nextTry;
    static bool _failed;

    static string[] Tabs => ScareHints.InSeed
        ? new[] { "Goal", "Rooms", "Equipment", "Skills", "Scares" }
        : new[] { "Goal", Christmas.On ? "Mall" : "Rooms", "Equipment", "Skills" };
    static readonly List<Button> _pageButtons = new();

    static readonly (string key, string room)[] Keys =
    {
        ("door_key_playroom_right_2", "Waiting Area"), ("door_key_playroom_right_1", "Backroom"),
        ("door_key_playroom_left_1", "Poolroom"), ("door_key_playroom_left_2", "School"),
        ("door_key_playroom_right_3", "Office"), ("door_key_playroom_left_3", "Hotel"),
    };
    static readonly Dictionary<string, string> RoomIds = new()
    {
        ["Playroom"] = "Playroom", ["RoomWaitingArea"] = "Waiting Area", ["Backroom"] = "Backroom",
        ["Poolroom"] = "Poolroom", ["Room_School"] = "School", ["Room_Office"] = "Office", ["Room_Hotel"] = "Hotel",
    };
    static readonly (string re, string name)[] Tools =
    {
        ("tool:tool_flashlight", "Flashlight"), ("tool:tool_shovel", "Push Broom"), ("tool:tool_handvac", "Hand Vacuum"),
        ("tool:tool_scanner", "Scanner"), ("tool:tool_vacuum", "Ball Vacuum"), ("tool:tool_robot_station", "Charging Station"),
        ("tool:tool_robot", "Robot Vacuum"), ("reward:ProgressionReward_Gift", "Coffee Machine"),
        ("reward:ProgressionReward_FruitBasket", "Fruit Basket"), ("reward:ProgressionReward_Sprint", "Sprint"),
        ("reward:ProgressionReward_Crouch", "Crouch"), ("ballie", "Ballie"), ("rainbowscanner", "Rainbow Scanner Mod"),
    };

    public static void Reset()
    {
        _desktop = null;
        _window = null;
        _icon = _start = null;
        _left = _right = _header = null;
        _meter = null;
        _failed = false;
    }

    public static void Tick()
    {
        float now = Time.unscaledTime;
        if (_window == null || _icon == null)
        {
            if (now < _nextTry) return;
            _nextTry = now + (_failed ? 30f : 2f);
            if (_icon != null) Object.Destroy(_icon.gameObject);
            if (_start != null) Object.Destroy(_start.gameObject);
            if (_window != null) Object.Destroy(_window.gameObject);
            _window = null; _icon = _start = null;
            TryInstall();
            return;
        }
        if (now >= _nextTry)
        {
            _nextTry = now + 1f;
            if (!_icon.gameObject.activeSelf)
            {
                _icon.gameObject.SetActive(true);
                Plugin.Logger.LogInfo("archipelago.exe: the desktop hid the icon, showing it again");
            }
            if (_start != null && !_start.gameObject.activeSelf) _start.gameObject.SetActive(true);
        }
        if (_window.IsOpen && now >= _nextRefresh)
        {
            _nextRefresh = now + 1f;
            Refresh();
        }
    }

    static void TryInstall()
    {
        if (!ApClient.Connected) return;
        Windows95Desktop desk = null;
        foreach (var d in Object.FindObjectsOfType<Windows95Desktop>(true)) { desk = d; break; }
        if (desk == null) { Plugin.LogOnce("archipelago.exe: waiting for the desktop"); return; }

        Windows95Window tw = null;
        Win95ListRow ti = null, ts = null;
        foreach (var (w, i, st) in new[]
                 {
                     (desk.statsWindow, desk.statsIcon, desk.startItemStats),
                     (desk.mailWindow, desk.mailIcon, desk.startItemMail),
                     (desk.skillsWindow, desk.skillsIcon, desk.startItemSkills),
                     (desk.shopWindow, desk.shopIcon, desk.startItemShop),
                     (desk.ballsweeperWindow, desk.ballsweeperIcon, desk.startItemBallsweeper),
                 })
        {
            if (w == null || i == null) continue;
            tw = w; ti = i; ts = st;
            break;
        }
        if (tw == null || desk.windowLayer == null)
        {
            Plugin.LogOnce("archipelago.exe: no program on the desktop to copy yet");
            return;
        }
        try
        {
            _desktop = desk;
            var icon = Sprite();
            var templateSprite = tw.Icon;

            var kit = new Win95RuntimeKit(tw, desk.windowLayer);
            _window = Win95RuntimeKit.CloneWindow(tw, "ArchipelagoWindow", Title, icon, new Vector2(560f, 520f));
            _window.SetRuntimeIdentity(Title, icon);
            var client = _window.Client;
            for (int i = client.childCount - 1; i >= 0; i--)
                Object.Destroy(client.GetChild(i).gameObject);
            foreach (var c in _window.GetComponentsInChildren<Windows95StatisticsWindow>(true)) Object.Destroy(c);
            foreach (var c in _window.GetComponentsInChildren<Windows95MailWindow>(true)) Object.Destroy(c);
            foreach (var c in _window.GetComponentsInChildren<Windows95SkillsWindow>(true)) Object.Destroy(c);
            foreach (var c in _window.GetComponentsInChildren<Windows95ShopWindow>(true)) Object.Destroy(c);
            foreach (var c in _window.GetComponentsInChildren<Windows95BallsweeperWindow>(true)) Object.Destroy(c);
            Build(kit, client);

            _icon = Clone(ti, "ArchipelagoIcon", templateSprite, icon);
            _start = ts != null ? Clone(ts, "StartItemArchipelago", templateSprite, icon) : null;

            try { desk.SetupProgram(_window, _icon, _start); }
            catch (System.Exception e)
            {
                Plugin.LogOnce("archipelago.exe SetupProgram: " + e.Message);
                desk.HookWindow(_window);
                desk.HookIcon(_icon, _window);
                if (_start != null) desk.HookStartItem(_start, (System.Action)(() => desk.OpenWindow(_window)));
            }
            try { desk.MoveIconBottomLeft(_icon); desk.OnIconLayoutChanged(); }
            catch (System.Exception e) { Plugin.LogOnce("archipelago.exe icon place: " + e.Message); }
            _window.SetOpen(false);

            var pos = _icon.GetComponent<RectTransform>().anchoredPosition;
            Plugin.Logger.LogInfo($"archipelago.exe installed from '{tw.name}' (icon at {pos}, template icon at {ti.GetComponent<RectTransform>().anchoredPosition}, client {client.rect.size})");
        }
        catch (System.Exception e)
        {
            _failed = true;
            Plugin.Logger.LogError("archipelago.exe: " + e);
            return;
        }
        _failed = false;
    }

    static Win95ListRow Clone(Win95ListRow template, string name, Sprite oldSprite, Sprite sprite)
    {
        var go = Object.Instantiate(template.gameObject, template.transform.parent);
        go.name = name;
        foreach (var l in go.GetComponentsInChildren<Win95LocalizedLabel>(true)) Object.DestroyImmediate(l);
        var row = go.GetComponent<Win95ListRow>();
        foreach (var img in go.GetComponentsInChildren<Image>(true))
            if (img.sprite != null && oldSprite != null && img.sprite.Pointer == oldSprite.Pointer) img.sprite = sprite;
        foreach (var t in go.GetComponentsInChildren<TextMeshProUGUI>(true)) t.text = Title;
        go.SetActive(true);
        return row;
    }

    static Sprite Sprite()
    {
        if (_sprite != null) return _sprite;
        using var s = typeof(ArchipelagoExe).Assembly.GetManifestResourceStream("ArchipelagoIcon.png");
        var bytes = new byte[s.Length];
        s.Read(bytes, 0, bytes.Length);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "ArchipelagoIcon", filterMode = FilterMode.Bilinear };
        ImageConversion.LoadImage(tex, bytes);
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
        _sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        _sprite.name = "ArchipelagoIcon";
        _sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _sprite;
    }

    static void Build(Win95RuntimeKit kit, RectTransform client)
    {
        var Tabs = ArchipelagoExe.Tabs;
        if (_tab >= Tabs.Length) _tab = 0;
        var size = client.rect.size;
        float w = size.x > 50 ? size.x : 544f, h = size.y > 50 ? size.y : 400f;
        const float pad = 8f, tabH = 24f;
        float tabW = (w - pad * 2 - 6f * (Tabs.Length - 1)) / Tabs.Length;
        for (int i = 0; i < Tabs.Length; i++)
        {
            int tab = i;
            var b = kit.Button(client, "Tab" + Tabs[i], pad + i * (tabW + 6f), pad, tabW, tabH, Tabs[i], out TextMeshProUGUI _);
            b.onClick.AddListener((UnityEngine.Events.UnityAction)(() => { _tab = tab; Refresh(); }));
        }
        float top = pad + tabH + 8f;
        _header = kit.Text(client, "Header", pad, top, w - pad * 2, 40f, "", 16f, TextAlignmentOptions.TopLeft, Color.black);
        _meter = kit.Meter(client, "Progress", pad, top + 42f, w - pad * 2, 20f);
        _pageButtons.Clear();
        for (int i = 0; i < 2; i++)
        {
            int by = i == 0 ? -1 : 1;
            var b = kit.Button(client, by < 0 ? "PageBack" : "PageNext", w - pad - 148f + i * 76f, top + 8f, 72f, tabH, by < 0 ? "< Back" : "Next >", out TextMeshProUGUI _);
            b.onClick.AddListener((UnityEngine.Events.UnityAction)(() => { ScareHints.Turn(by); Refresh(); }));
            _pageButtons.Add(b);
        }
        float bodyTop = top + 70f, bodyH = h - bodyTop - pad;
        kit.Field(client, "Body", pad, bodyTop, w - pad * 2, bodyH);
        float colW = (w - pad * 2 - 24f) / 2f;
        _left = kit.Text(client, "Left", pad + 8f, bodyTop + 6f, colW, bodyH - 12f, "", 13f, TextAlignmentOptions.TopLeft, Color.black);
        _right = kit.Text(client, "Right", pad + 16f + colW, bodyTop + 6f, colW, bodyH - 12f, "", 13f, TextAlignmentOptions.TopLeft, Color.black);
        foreach (var t in new[] { _header, _left, _right }) { t.richText = true; t.enableWordWrapping = true; t.overflowMode = TextOverflowModes.Truncate; }
    }

    static (Dictionary<string, int> counts, int total) Received()
    {
        var counts = new Dictionary<string, int>();
        int total = 0;
        try
        {
            foreach (var it in ApClient.ReceivedItems)
            {
                total++;
                if (!ApClient.Items.TryGetValue(it.ItemId, out var r)) continue;
                counts[r] = counts.TryGetValue(r, out var n) ? n + 1 : 1;
            }
        }
        catch { }
        return (counts, total);
    }

    static bool InSeed(string re) => ApClient.Items.ContainsValue(re);
    static int Count(Dictionary<string, int> c, string re) => c.TryGetValue(re, out var n) ? n : 0;
    static string Got(bool yes) => yes ? "<color=#007A00>received</color>" : "<color=#9A0000>not yet</color>";

    static void Refresh()
    {
        if (_header == null) return;
        try
        {
            var (counts, total) = Received();
            _meter.gameObject.SetActive(_tab == 0);
            _left.fontSize = _right.fontSize = _tab >= 3 ? 11f : 13f;
            foreach (var b in _pageButtons) if (b != null) b.gameObject.SetActive(_tab == 4);
            switch (_tab)
            {
                case 0: if (Christmas.On) Christmas.GoalTab(_header, _meter, _left, _right, counts, total, CheckedCount()); else GoalTab(counts, total); break;
                case 1: if (Christmas.On) Christmas.MallTab(_header, _left, _right, counts); else RoomsTab(counts); break;
                case 2: EquipmentTab(counts); break;
                case 4: ScareHints.Show(_header, _left, _right); break;
                default: SkillsTab(counts); break;
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("archipelago.exe refresh: " + e.Message); }
    }

    static void GoalTab(Dictionary<string, int> counts, int total)
    {
        var st = SaveState.Current;
        string name;
        int cur, max;
        switch (ApClient.Goal)
        {
            case 0: name = "Fill the final ball pit"; cur = LocationTracker.FullPits; max = 8; break;
            case 1: name = "Fill every ball pit"; cur = LocationTracker.FullPits; max = 8; break;
            case 2: name = $"Fill {ApClient.PitsRequired} ball pits"; cur = LocationTracker.FullPits; max = ApClient.PitsRequired; break;
            case RainbowHunt.GoalId: name = $"Rainbow Hunt: find {RainbowHunt.Required} Rainbow Balls"; cur = RainbowHunt.Found(); max = RainbowHunt.Required; break;
            default: name = "Collect balls from the rooms"; cur = GameBridge.BallsTakenFromRooms(); max = ApClient.GoalBalls; break;
        }
        max = Mathf.Max(1, max);
        _header.text = $"<b>{name}</b>\n{Mathf.Min(cur, max)} / {max}" + (st.GoalSent ? "   <color=#007A00><b>Goal complete!</b></color>" : "");
        _meter.SetFraction(Mathf.Clamp01((float)cur / max));

        var l = new StringBuilder();
        l.AppendLine($"Slot: <b>{ApClient.SlotName}</b>");
        l.AppendLine($"Items received: {total}");
        l.AppendLine($"Locations checked: {CheckedCount()} / {ApClient.Locations.Count}");
        if (Ballie.InSeed) l.AppendLine($"Ballie: {Got(Ballie.Received)}" + (Ballie.RequiredForGoal ? " (needed for goal)" : ""));
        if (ColorLock.InSeed) l.AppendLine(ColorLock.Summary());
        if (LetterLock.InSeed) l.AppendLine(LetterLock.Summary());
        if (ApClient.Goal == RainbowHunt.GoalId && InSeed("rainbowscanner"))
            l.AppendLine($"Rainbow Scanner Mod: {Got(Count(counts, "rainbowscanner") > 0)}");
        _left.text = l.ToString();

        var r = new StringBuilder();
        if (ApClient.Goal == RainbowHunt.GoalId)
        {
            r.AppendLine("<b>Rainbow Balls</b>");
            foreach (var (id, room) in RoomIds)
            {
                bool found = st.RainbowFound.Contains(id) || ApClient.IsChecked(RainbowHunt.Ref(id));
                r.AppendLine($"{room}: " + (found ? "<color=#007A00>found</color>" : "-"));
            }
        }
        int schoolKeys = ApClient.Items.Values.Count(v => v.StartsWith("schoolkey:"));
        if (schoolKeys > 0)
        {
            r.AppendLine();
            r.AppendLine("<b>Classrooms</b>");
            foreach (var (obj, label) in new[] { ("Classroom_1", "Near Entrance"), ("Classroom_3", "Near Ball Vent"), ("Classroom_2", "Projector") })
            {
                bool key = SchoolLocks.HasKey(obj);
                bool clean = ApClient.IsChecked("schoolroom:" + obj);
                r.AppendLine($"{label}: {Got(key)}" + (clean ? " (cleaned)" : ""));
            }
        }
        _right.text = r.ToString();
    }

    static int CheckedCount()
    {
        int n = 0;
        foreach (var re in ApClient.Locations.Keys) if (ApClient.IsChecked(re)) n++;
        return n;
    }

    static void RoomsTab(Dictionary<string, int> counts)
    {
        _header.text = "<b>Room access</b>\nKeys received from the multiworld";
        var clean = new Dictionary<string, int>();
        foreach (var (id, got, tot) in GameBridge.RoomProgress())
            if (RoomIds.TryGetValue(id, out var nm) && tot > 0) clean[nm] = (int)(100L * got / tot);
        string Pct(string room) => clean.TryGetValue(room, out var p) ? $"  ({p}% cleaned)" : "";

        var l = new StringBuilder();
        l.AppendLine($"Playroom: <color=#007A00>open</color>{Pct("Playroom")}");
        foreach (var (key, room) in Keys)
        {
            string door = DoorPortals.Entrances.FirstOrDefault(kv => kv.Value == room).Key ?? room;
            var re = "key:" + Keys.First(k => k.room == door).key;
            if (!InSeed(re)) continue;
            l.AppendLine($"{room}: {Got(Count(counts, re) > 0)}{Pct(room)}");
        }
        _left.text = l.ToString();
        var r = new StringBuilder();
        int hotelKeys = ApClient.Items.Values.Count(v => v.StartsWith("hotelkey:"));
        if (hotelKeys > 0)
        {
            int held = HotelLocks.KeysHeld();
            r.AppendLine($"<b>Hotel room keys</b>: {held} / {hotelKeys}");
            int cleaned = ApClient.Locations.Keys.Count(k => k.StartsWith("hotelroom:") && ApClient.IsChecked(k));
            r.AppendLine($"Hotel rooms cleaned: {cleaned} / {hotelKeys}");
        }
        _right.text = r.ToString();
    }

    static void EquipmentTab(Dictionary<string, int> counts)
    {
        _header.text = "<b>Equipment</b>\nTools and upgrades received from the multiworld";
        var l = new StringBuilder();
        foreach (var (re, name) in Tools)
        {
            if (!InSeed(re)) continue;
            int n = Count(counts, re);
            l.AppendLine(n > 1 ? $"{name}: <color=#007A00>x{n}</color>" : $"{name}: {Got(n > 0)}");
        }
        _left.text = l.ToString();

        var r = new StringBuilder();
        foreach (var (prefix, label) in new[] { ("vent:", "Ball Vents"), ("clock:", "Day Clocks"), ("find:", "Furniture") })
        {
            var all = ApClient.Items.Values.Where(v => v.StartsWith(prefix)).Distinct().ToList();
            if (all.Count == 0) continue;
            r.AppendLine($"{label}: {all.Count(v => Count(counts, v) > 0)} / {all.Count}");
        }
        _right.text = r.ToString();
    }

    static void SkillsTab(Dictionary<string, int> counts)
    {
        _header.text = "<b>Skills</b>\nLevels received from the multiworld";
        var rows = new List<string>();
        foreach (var kv in ApClient.Items.OrderBy(k => k.Key))
        {
            if (!kv.Value.StartsWith("skill:")) continue;
            var id = kv.Value.Substring(6);
            if (ApClient.IsVanillaSkill(id)) continue;
            string name;
            try { name = ApClient.Session.Items.GetItemName(kv.Key) ?? id; } catch { name = id; }
            int n = Count(counts, kv.Value);
            int max = SkillCosts.Levels.TryGetValue(id, out var lv) ? lv.Length : 0;
            string lvl = max > 0 ? $"{n}/{max}" : n.ToString();
            rows.Add(n > 0 ? $"{name}: <color=#007A00>{lvl}</color>" : $"<color=#777777>{name}: {lvl}</color>");
        }
        int half = (rows.Count + 1) / 2;
        _left.text = string.Join("\n", rows.Take(half));
        _right.text = string.Join("\n", rows.Skip(half));
    }
}
