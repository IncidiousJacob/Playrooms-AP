using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Runtime;

namespace PlayroomsAP;

static class ShareGuard
{
    static Dictionary<IntPtr, int> _counts;

    static unsafe void Build()
    {
        _counts = new Dictionary<IntPtr, int>();
        uint n = 0;
        var asms = IL2CPP.il2cpp_domain_get_assemblies(IL2CPP.il2cpp_domain_get(), ref n);
        for (uint i = 0; i < n; i++)
        {
            var img = IL2CPP.il2cpp_assembly_get_image(asms[i]);
            var cc = IL2CPP.il2cpp_image_get_class_count(img);
            for (uint j = 0; j < cc; j++)
            {
                var k = IL2CPP.il2cpp_image_get_class(img, j);
                if (k == IntPtr.Zero) continue;
                IntPtr iter = IntPtr.Zero, m;
                while ((m = IL2CPP.il2cpp_class_get_methods(k, ref iter)) != IntPtr.Zero)
                {
                    var code = Marshal.ReadIntPtr(m);
                    if (code == IntPtr.Zero) continue;
                    _counts.TryGetValue(code, out var c);
                    _counts[code] = c + 1;
                }
            }
        }
        Plugin.Crumb($"shareguard: {_counts.Count} native bodies indexed");
    }

    public static IntPtr NativeCode(MethodBase mb)
    {
        var f = Il2CppInterop.Common.Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(mb);
        if (f == null) return IntPtr.Zero;
        var info = (IntPtr)f.GetValue(null);
        return info == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(info);
    }

    public static int ShareCount(MethodBase mb)
    {
        if (_counts == null) { try { Build(); } catch (Exception e) { Plugin.Crumb("shareguard build failed: " + e.Message); _counts = new(); } }
        var code = NativeCode(mb);
        if (code == IntPtr.Zero) return -1;
        return _counts.TryGetValue(code, out var c) ? c : 0;
    }

    public static List<MethodBase> Targets(Type t)
    {
        var list = new List<MethodBase>();
        var flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        var tms = t.GetMethod("TargetMethods", flags);
        if (tms != null) { foreach (var o in (System.Collections.IEnumerable)tms.Invoke(null, null)) list.Add((MethodBase)o); return list; }
        var tm = t.GetMethod("TargetMethod", flags);
        if (tm != null) { list.Add((MethodBase)tm.Invoke(null, null)); return list; }
        var cls = HarmonyMethod.Merge(HarmonyMethodExtensions.GetFromType(t));
        bool any = false;
        foreach (var m in t.GetMethods(flags))
        {
            var own = HarmonyMethodExtensions.GetFromMethod(m);
            if (own.Count == 0) continue;
            var hm = cls.Merge(HarmonyMethod.Merge(own));
            if (hm.declaringType == null || hm.methodName == null) continue;
            any = true; Add(list, hm);
        }
        if (!any && cls.declaringType != null) Add(list, cls);
        return list;
    }

    static void Add(List<MethodBase> list, HarmonyMethod hm)
    {
        MethodBase mb = hm.methodType switch
        {
            MethodType.Getter => AccessTools.PropertyGetter(hm.declaringType, hm.methodName),
            MethodType.Setter => AccessTools.PropertySetter(hm.declaringType, hm.methodName),
            _ => AccessTools.Method(hm.declaringType, hm.methodName, hm.argumentTypes),
        };
        if (mb != null && !list.Contains(mb)) list.Add(mb);
    }
}
