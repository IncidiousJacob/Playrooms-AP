using UnityEngine;

namespace PlayroomsAP;

static class Buffs
{
    static float _saveAt;

    public static void Track(string id, string name)
    {
        if (string.IsNullOrEmpty(id) || ApClient.BuffMode == 2) return;
        var b = new TimedBuff { Id = id, Name = name, Remaining = ApClient.BuffSeconds, Day = CurrentDay(), UntilDayEnd = ApClient.BuffMode == 1 };
        if (ApClient.BuffMode == 3)
        {
            float secs = GameBridge.SkillBuffSeconds(name.StartsWith("Coffee"));
            if (float.IsPositiveInfinity(secs)) b.UntilDayEnd = true;
            else b.Remaining = secs;
        }
        SaveState.Current.Buffs.Add(b);
        SaveState.Save();
        Plugin.Logger.LogInfo(b.UntilDayEnd ? $"{name} ({id}) wears off at the end of day {b.Day}" : $"{name} ({id}) wears off in {b.Remaining:0}s");
    }

    static int CurrentDay()
    {
        try { return GameBridge.DayTime != null ? GameBridge.DayTime.CurrentDay : -1; } catch { return -1; }
    }

    public static void ClearKey()
    {
        if (!GameBridge.InGame || ApSaves.AtMenu || !ApClient.Connected || !ApSaves.OnMatchingSave) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        var status = GameBridge.Status;
        if (status == null) return;

        var ids = new System.Collections.Generic.HashSet<string>();
        foreach (var b in SaveState.Current.Buffs) ids.Add(b.Id);
        var active = status.Status?.StatusEffects;
        if (active != null)
            for (int i = 0; i < active.Count; i++)
            {
                var e = active[i];
                if (e == null) continue;
                string kind = e.EffectId ?? "", id = e.EffectUniqueId ?? "";
                if (kind.Contains("CoffeeBoost") || kind.Contains("FruitBoost")) ids.Add(id);
            }

        int before = active?.Count ?? 0;
        foreach (var s in GameBridge.FindAll<TwoPixels.Coffee.CoffeeStation>())
            try { s.EndBoost(); } catch (System.Exception e) { Plugin.LogOnce("Clear buffs, coffee: " + e.Message); }
        foreach (var s in GameBridge.FindAll<TwoPixels.Coffee.FruitBasketStation>())
            try { s.EndBoost(); } catch (System.Exception e) { Plugin.LogOnce("Clear buffs, fruit: " + e.Message); }
        foreach (var id in ids)
        {
            if (string.IsNullOrEmpty(id) || status.Status?.GetStatusEffectByUniqueId(id) == null) continue;
            try { status.RemoveStatusEffect(id); } catch (System.Exception e) { Plugin.LogOnce("Clear buffs: " + e.Message); }
        }
        int cleared = before - (active?.Count ?? 0);

        if (SaveState.Current.Buffs.Count > 0)
        {
            SaveState.Current.Buffs.Clear();
            SaveState.Save();
        }
        Plugin.Logger.LogInfo($"O pressed: {cleared} coffee and fruit buffs cleared ({before} effects before)");
        GameBridge.Notify(cleared > 0 ? "Coffee and fruit buffs cleared." : "You have no coffee or fruit buffs.");
    }

    public static void Update()
    {
        var list = SaveState.Current.Buffs;
        if (list.Count == 0) return;
        float dt = Time.deltaTime;
        int day = CurrentDay();
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var b = list[i];
            bool done = b.UntilDayEnd
                ? day >= 0 && b.Day >= 0 && day != b.Day
                : (b.Remaining -= dt) <= 0f;
            if (b.UntilDayEnd && b.Day < 0) b.Day = day;
            if (!done) continue;
            try { GameBridge.Status?.RemoveStatusEffect(b.Id); } catch (System.Exception e) { Plugin.LogOnce("RemoveStatusEffect: " + e.Message); }
            Plugin.Logger.LogInfo($"{b.Name} ({b.Id}) wore off");
            list.RemoveAt(i);
            SaveState.Save();
        }
        if (Time.unscaledTime >= _saveAt) { _saveAt = Time.unscaledTime + 10f; SaveState.Save(); }
    }
}
