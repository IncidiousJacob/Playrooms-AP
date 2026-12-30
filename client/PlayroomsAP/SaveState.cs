using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace PlayroomsAP;

public class TimedBuff
{
    public string Id;
    public string Name;
    public float Remaining;
    public int Day = -1;
    public bool UntilDayEnd;
}

public class SaveState
{
    public Dictionary<string, int> PurchaseChecks = new();
    public Dictionary<string, int> SkillChecks = new();
    public Dictionary<string, int> Received = new();
    public HashSet<string> Rewards = new();
    public int AppliedItemIndex;
    public int ConsumedCount = -1;
    public int ConsumedAtSave = -1;
    public bool GoalSent;
    public Dictionary<string, int> RainbowSpots = new();
    public HashSet<string> RainbowFound = new();
    public HashSet<string> NoCheckToasts = new();
    public List<TimedBuff> Buffs = new();

    public static SaveState Current = new();
    static string _path;

    public static void Load(string seed, string slot)
    {
        var dir = Path.Combine(BepInEx.Paths.ConfigPath, "PlayroomsAP");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, $"{seed}_{slot}.json");
        Current = File.Exists(_path) ? JsonConvert.DeserializeObject<SaveState>(File.ReadAllText(_path)) : new SaveState();
    }

    public static void LoadGuest(string json)
    {
        var dir = Path.Combine(BepInEx.Paths.ConfigPath, "PlayroomsAP");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "guest.json");
        Current = JsonConvert.DeserializeObject<SaveState>(json) ?? new SaveState();
        Save();
    }

    public static void Unload() { _path = null; Current = new SaveState(); }

    public static void Save()
    {
        if (_path != null) File.WriteAllText(_path, JsonConvert.SerializeObject(Current, Formatting.Indented));
    }

    public int Get(Dictionary<string, int> d, string k) => d.TryGetValue(k, out var v) ? v : 0;
    public void Inc(Dictionary<string, int> d, string k) { d[k] = Get(d, k) + 1; Save(); }
}
