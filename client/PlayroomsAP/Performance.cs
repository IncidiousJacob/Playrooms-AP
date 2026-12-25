using BepInEx.Configuration;
using HarmonyLib;
using TwoPixels.LightSystem;
using UnityEngine;

namespace PlayroomsAP;

public static class Performance
{
    public static ConfigEntry<bool> LowVramLighting, RenderAtSetResolution, NoVolumetricFog, LowerShadows, HalfTextures;
    public static ConfigEntry<int> LightmapBudgetMB;
    public const float FlashlightBrightness = 0.9f;

    static LightmapScenarioSwitcher _switcher;
    static float _nextCheck;
    static bool _resolutionDone, _texturesDone, _logged;
    static int _fogDoneFrame = -1;

    public static void Bind(ConfigFile cfg)
    {
        LowVramLighting = cfg.Bind("Performance", "LowVramLighting", false,
            "Cap the video memory the game keeps for lightmaps (LightmapBudgetMB) and drop old lightmaps right after " +
            "each lighting change, such as the lights going out at night.");
        LightmapBudgetMB = cfg.Bind("Performance", "LightmapBudgetMB", 768,
            "With LowVramLighting on: how much video memory (MB) lightmaps may use. The game's own default is a quarter of your VRAM.");
        RenderAtSetResolution = cfg.Bind("Performance", "RenderAtSetResolution", false,
            "Use exclusive fullscreen at the game's resolution, so it doesn't allocate buffers at your monitor's full resolution.");
        NoVolumetricFog = cfg.Bind("Performance", "NoVolumetricFog", false, "Turn off volumetric fog.");
        LowerShadows = cfg.Bind("Performance", "LowerShadows", false, "Use the lowest shadow resolution for every light.");
        HalfTextures = cfg.Bind("Performance", "HalfTextures", false, "Load textures at half size.");
    }

    public static void Reset()
    {
        _switcher = null;
        _fogDoneFrame = -1;
        _logged = false;
    }

    public static void Tick()
    {
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 5f;

        if (HalfTextures.Value && !_texturesDone)
        {
            _texturesDone = true;
            QualitySettings.globalTextureMipmapLimit = 1;
            Plugin.Logger.LogInfo("Performance: textures at half size");
        }
        if (RenderAtSetResolution.Value && !_resolutionDone && Screen.fullScreenMode == FullScreenMode.FullScreenWindow)
        {
            _resolutionDone = true;
            Screen.SetResolution(Screen.width, Screen.height, FullScreenMode.ExclusiveFullScreen);
            Plugin.Logger.LogInfo($"Performance: exclusive fullscreen at {Screen.width}x{Screen.height}");
        }
        if (!GameBridge.InGame) return;

        if (LowVramLighting.Value)
        {
            if (_switcher == null)
            {
                foreach (var s in GameBridge.FindAll<LightmapScenarioSwitcher>()) { _switcher = s; break; }
            }
            if (_switcher != null && _switcher.vramBudgetOverrideMB != LightmapBudgetMB.Value)
            {
                _switcher.vramBudgetOverrideMB = LightmapBudgetMB.Value;
                _switcher.TrimToBudget();
                Plugin.Logger.LogInfo($"Performance: lightmap budget {LightmapBudgetMB.Value} MB, {_switcher.ResidentBytes / 1048576} MB resident");
            }
        }
        if ((NoVolumetricFog.Value || LowerShadows.Value) && _fogDoneFrame < 0)
        {
            _fogDoneFrame = Time.frameCount;
            ApplyFogAndShadows();
        }
        if (!_logged)
        {
            _logged = true;
            Plugin.Logger.LogInfo($"Performance: LowVramLighting {LowVramLighting.Value}, RenderAtSetResolution {RenderAtSetResolution.Value}, " +
                                  $"NoVolumetricFog {NoVolumetricFog.Value}, LowerShadows {LowerShadows.Value}, HalfTextures {HalfTextures.Value}");
        }
    }

    static void ApplyFogAndShadows()
    {
        int fogs = 0, lights = 0;
        if (NoVolumetricFog.Value)
        {
            foreach (var v in GameBridge.FindAll<UnityEngine.Rendering.Volume>())
            {
                try
                {
                    var prof = v.sharedProfile;
                    if (prof == null) continue;
                    UnityEngine.Rendering.HighDefinition.Fog fog = null;
                    if (!prof.TryGet(out fog) || fog == null) continue;
                    fog.enableVolumetricFog.overrideState = true;
                    fog.enableVolumetricFog.value = false;
                    fogs++;
                }
                catch (System.Exception e) { Plugin.LogOnce("Performance fog: " + e.Message); }
            }
        }
        if (LowerShadows.Value)
        {
            foreach (var l in GameBridge.FindAll<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>())
            {
                try
                {
                    l.SetShadowResolutionOverride(false);
                    l.SetShadowResolutionLevel(0);
                    lights++;
                }
                catch (System.Exception e) { Plugin.LogOnce("Performance shadows: " + e.Message); }
            }
        }
        Plugin.Logger.LogInfo($"Performance: volumetric fog off in {fogs} volumes, low shadows on {lights} lights");
    }

    [HarmonyPatch(typeof(LightmapScenarioSwitcher), nameof(LightmapScenarioSwitcher.SwitchTo), new[] { typeof(string) })]
    static class SwitchPatch
    {
        static void Postfix(LightmapScenarioSwitcher __instance, string scenarioName, bool __result)
        {
            try
            {
                if (!__result) return;
                if (LowVramLighting.Value)
                {
                    __instance.vramBudgetOverrideMB = LightmapBudgetMB.Value;
                    __instance.TrimToBudget();
                }
                Plugin.Logger.LogInfo($"Lighting: switched to {scenarioName}, lightmaps {__instance.ResidentBytes / 1048576} MB resident");
            }
            catch (System.Exception e) { Plugin.LogOnce("Lighting switch: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(TwoPixels.Player.FlashlightBehaviour), "GetAttribute")]
    static class FlashlightPatch
    {
        static void Postfix(object[] __args, ref float __result)
        {
            try
            {
                if (__args != null && __args.Length > 0 && __args[0] != null && __args[0].ToString() == "FlashlightIntensity")
                    __result *= FlashlightBrightness;
            }
            catch { }
        }
    }
}
