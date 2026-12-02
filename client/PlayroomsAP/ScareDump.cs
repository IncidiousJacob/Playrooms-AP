using System.Collections.Generic;
using System.Text;
using TwoPixels.EasterEgg;
using TwoPixels.Enemy;
using UnityEngine;

namespace PlayroomsAP;

static class ScareDump
{
    static int _lastCount = -1;

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (int i = 0; t != null && i < 8; i++, t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }

    static string TypeName(Il2CppSystem.Object o)
    {
        try { return o == null ? "null" : o.GetIl2CppType().Name; } catch { return "?"; }
    }

    public static void Run()
    {
        if (!GameBridge.InGame) return;
        int n = GameBridge.FindAll<HorrorCue>().Count + 1000 * GameBridge.FindAll<EnemyJumpscare>().Count;
        if (n == _lastCount) return;
        _lastCount = n;
        var sb = new StringBuilder();
        try
        {
            var cues = GameBridge.FindAll<HorrorCue>();
            sb.AppendLine($"HorrorCue x{cues.Count}");
            foreach (var c in cues)
            {
                string actions = "";
                try { var a = c.actions; if (a != null) { var l = new List<string>(); foreach (var x in a) l.Add(TypeName(x)); actions = string.Join(",", l); } } catch { }
                string gate = "";
                try { gate = TypeName(c._gate?.Cast<Il2CppSystem.Object>()); } catch { }
                string stat = "", cls = TypeName(c);
                try { stat = c.Statistic; } catch { }
                sb.AppendLine($"CUE id={c.cueId} type={cls} stat={stat} repeat={c.repeatable} counts={SafeBool(() => c.CountsTowardDailyLimit)} fired={SafeBool(() => c.HasFired)} statval={(string.IsNullOrEmpty(stat) ? -1 : GameBridge.GetStatistic(stat))} gate={gate} active={c.gameObject.activeInHierarchy} actions=[{actions}] path={PathOf(c.transform)}");
            }
            foreach (var j in GameBridge.FindAll<EnemyJumpscare>())
            {
                sb.AppendLine($"JUMPSCARE path={PathOf(j.transform)}");
                try { foreach (var v in j.variants) sb.AppendLine($"  VARIANT type={TypeName(v)} name={(v != null ? v.name : "null")}"); } catch (System.Exception e) { sb.AppendLine("  variants: " + e.Message); }
            }
            sb.AppendLine($"SusanneFace x{GameBridge.FindAll<SusanneFace>().Count}, SusanneOffice x{GameBridge.FindAll<SusanneOffice>().Count}, SusanneHallMonitor x{GameBridge.FindAll<SusanneHallMonitor>().Count}");
            foreach (var d in GameBridge.FindAll<HorrorDirector>()) sb.AppendLine($"DIRECTOR path={PathOf(d.transform)}");
        }
        catch (System.Exception e) { sb.AppendLine("ERROR " + e); }
        var path = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "playroomsap_scares.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Plugin.Logger.LogInfo($"Scare survey written to {path}");
    }

    static string SafeBool(System.Func<bool> f) { try { return f().ToString(); } catch { return "?"; } }
}
