using HarmonyLib;
using SMLHelper.V2.Json;
using SMLHelper.V2.Options;
using SMLHelper.V2.Options.Attributes;
using System.Collections.Generic;

namespace Locator
{
    // The attribute instructs SMLHelper to automatically create an Initializer.Config.json file inside your mod folder
    [Menu("Locator.Cfg.LocatorMenuName")]
    public class LocatorConfig : ConfigFile
    {
        [Toggle(LabelLanguageId = "Locator.Cfg.EnableLocator", Id = "Locator:LocatorSupportPatch")]
        public bool LocatorSupportPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableZeroGarbageFix", TooltipLanguageId = "Locator.Cfg.EnableZeroGarbageFixTooltip", Id = "Locator:PreventPrefabSpawnGarbageCachePatch")]
        public bool PreventPrefabSpawnGarbageCachePatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableForceDeconstructAlienContainment", TooltipLanguageId = "Locator.Cfg.EnableForceDeconstructAlienContainmentTooltip", Id = "Locator:ForceDeconstructBaseModulesWithAltPatch")]
        public bool ForceDeconstructBaseModulesWithAltPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableRepairPropellerHandFix", Id = "Locator:FixSeamothPropellerHandPatch")]
        public bool FixSeamothPropellerHandPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableQuickSlotsPlusCrashFix", Id = "Locator:PreventQuickSlotsPlusCrashPatch")]
        public bool PreventQuickSlotsPlusCrashPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableSubnauticaMapCrashFix", Id = "Locator:PreventSubnauticaMapCrashPatch")]
        public bool PreventSubnauticaMapCrashPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableSeaToSeaMoraleSystemCrashFix", Id = "Locator:PreventWaterBarAwakeCrashPatch")]
        public bool PreventWaterBarAwakeCrashPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableSubnauticaMonitorLauncherCrashFix", Id = "Locator:PreventMonitorLauncherCrashPatch")]
        public bool PreventMonitorLauncherCrashPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableSMLHelperNoPrefabFoundFix", TooltipLanguageId = "Locator.Cfg.EnableSMLHelperNoPrefabFoundFixTooltip", Id = "Locator:PreventEntitySpawnerCrashPatch")]
        public bool PreventEntitySpawnerCrashPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableMuteSeaToSeaDIAlterraWarnings", Id = "Locator:MuteDIAlterraAssemblyWarningPatch")]
        public bool MuteDIAlterraAssemblyWarningPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableExtendSubnauticaMapBounds", TooltipLanguageId = "Locator.Cfg.EnableExtendSubnauticaMapBoundsTooltip", Id = "Locator:EnableExtendSubnauticaMapBounds")]
        public bool EnableExtendSubnauticaMapBounds = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableDebugTools", TooltipLanguageId = "Locator.Cfg.EnableDebugToolsTooltip", Id = "Locator:EnableDebugTools")]
        public bool EnableDebugTools = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.EnableMoraleFixedValuePatch", Id = "Locator:EnableMoraleSystemFixPatch")]
        public bool EnableMoraleSystemFixPatch = true;

        [Toggle(LabelLanguageId = "Locator.Cfg.ToggleFixedMoraleInRealtime", Id = "Locator:EnableFixedMorale")]
        public bool EnableFixedMorale = false;

        [Slider(LabelLanguageId = "Locator.Cfg.FixedMoraleValue", Min = 0f, Max = 100f, DefaultValue = 60f, Id = "Locator:FixedMoraleValue")]
        public float FixedMoraleValue = 60f;

        public float LocatorSearchRadius = 100f;

        public ScannerMode CurrentScannerMode = ScannerMode.ScannerMode0;

        public string LastSelectedSearchType;

        public List<string> SavedSearchTypes;

        public Dictionary<string, int> NoteColors;
    }

    public static class LocatorConfigConstants
    {
        // The getter assembles and returns a completely new array each time
        public static string[] ModeLabels => new string[]
        {
            Lang.Get("Locator.Cfg.LocatorModeShowStatistics"),
            Lang.Get("Locator.Cfg.LocatorModeShowAdvancedStatistics"),
            Lang.Get("Locator.Cfg.LocatorModeShow_3D_Markers")
        };

        public static string[] BaseSavedSearchTypes => new string[]
        {
            Lang.Get("Locator.Cfg.LocatorSearchTypeUnexplored"),
            Lang.Get("Locator.Cfg.LocatorSearchTypeUnexploredPlus")
        };

        public static int SavedSearchTypesReserved => BaseSavedSearchTypes.Length;
    }


    // Patching the internal OnToggleChange method of the ModOptions class
    [HarmonyPatch(typeof(ModOptions), "OnToggleChange")]
    public static class ModOptions_OnToggleChange_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(string id, bool value)
        {
            if (id == "Locator:EnableFixedMorale")
            {
                if (Initializer.Config.EnableMoraleSystemFixPatch && Initializer.Config.EnableFixedMorale && uGUI_SceneLoading.IsLoadingScreenFinished && Player.main != null && EscapePod.main != null)
                {
                    MoraleSystem_Fix_Patch.ForceApplyFixedMorale(Initializer.Config.FixedMoraleValue);
                }
            }

            if (id == "Locator:LocatorSupportPatch" ||
                id == "Locator:PreventPrefabSpawnGarbageCachePatch" ||
                id == "Locator:ForceDeconstructBaseModulesWithAltPatch" ||
                id == "Locator:FixSeamothPropellerHandPatch" ||
                id == "Locator:PreventQuickSlotsPlusCrashPatch" ||
                id == "Locator:PreventSubnauticaMapCrashPatch" ||
                id == "Locator:PreventWaterBarAwakeCrashPatch" ||
                id == "Locator:PreventMonitorLauncherCrashPatch" ||
                id == "Locator:PreventEntitySpawnerCrashPatch" ||
                id == "Locator:MuteDIAlterraAssemblyWarningPatch" ||
                id == "Locator:EnableExtendSubnauticaMapBounds" ||
                id == "Locator:EnableDebugTools" ||
                id == "Locator:EnableMoraleSystemFixPatch")
            {
                ErrorMessage.AddMessage("<size=28><b><color=#ff0000ff>[ATTENTION]</color></b></size> " +
                    $"<size=24>{Lang.Get("Locator.Msg.EnableMods")}</size>");
            }
        }
    }

    // Patching the internal OnSliderChange method of the ModOptions class
    [HarmonyPatch(typeof(ModOptions), "OnSliderChange")]
    public static class ModOptions_OnSliderChange_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(string id, float value)
        {
            if (id == "Locator:FixedMoraleValue")
            {
                if (Initializer.Config.EnableMoraleSystemFixPatch && Initializer.Config.EnableFixedMorale && uGUI_SceneLoading.IsLoadingScreenFinished && Player.main != null && EscapePod.main != null)
                {
                    MoraleSystem_Fix_Patch.ForceApplyFixedMorale(Initializer.Config.FixedMoraleValue);
                }
            }
        }
    }
}
