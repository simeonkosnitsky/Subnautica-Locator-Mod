using HarmonyLib;
using QModManager.API.ModLoading;
using SMLHelper.V2.Handlers;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    [QModCore]
    public class Initializer
    {
        public static LocatorConfig Config;

        // ЭТАП 0: СВЕРХРАННИЙ ПЕРЕХВАТ (Имя метода строго PrePatch)
        [QModPrePatch]
        public static void PrePatch()
        {
            try
            {
                Debug.LogWarning("[GPS-PRE-PATCH] EMERGENCY TIMELINE ALTERATION: QModPrePatch hook invoked successfully!");

                Lang.Preload();

                // 1. Регистрируем ваш класс конфигурации.
                // SMLHelper прочитает атрибут [Menu] над вашим LocatorConfig, построит интерфейс и прикрепит подсказки (Tooltip)
                Config = OptionsPanelHandler.Main.RegisterModOptions<LocatorConfig>();

                var preHarmony = new Harmony("Simeon.PlayerGpsScanner.PreLoadCore");

                preHarmony.CreateClassProcessor(typeof(ModOptions_OnToggleChange_Patch)).Patch();
                UnityEngine.Debug.LogWarning("[GPS-PRE-PATCH]: ModOptions_OnToggleChange_Patch dynamically injected.");

                preHarmony.CreateClassProcessor(typeof(ModOptions_OnSliderChange_Patch)).Patch();
                UnityEngine.Debug.LogWarning("[GPS-PRE-PATCH]: ModOptions_OnSliderChange_Patch dynamically injected.");

                if (Config.MuteDIAlterraAssemblyWarningPatch)
                {
                    ManualPatch(typeof(MuteDIAlterraAssemblyWarningPatch), preHarmony, "PRE-PATCH");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-PRE-PATCH] Failed to deploy early PrePatch shield: " + ex.ToString());
            }
        }

        // ЭТАП 1: КЛАССИЧЕСКАЯ АВТОМАТИЧЕСКАЯ ЗАГРУЗКА (Имя метода строго Patch)
        [QModPatch]
        public static void Patch()
        {
            try
            {
                Debug.LogWarning("[GPS-PATCH] QModPatch dynamic engine engaged! Auto-loading all locator and stability patches...");

                if (Config == null)
                {
                    Debug.LogError("[GPS-PATCH] Error: Config is null, stoping QModPatch");
                    return;
                }

                LocalizationManager.Initialize();

                var mainHarmony = new Harmony("Simeon.PlayerGpsScanner.MainCore");

                if (Config.LocatorSupportPatch)
                {
                    mainHarmony.CreateClassProcessor(typeof(LocatorSupportPatch)).Patch();
                    mainHarmony.CreateClassProcessor(typeof(Language_Get_Patch)).Patch();
                    mainHarmony.CreateClassProcessor(typeof(uGUI_PDA_OpenTab_Patch)).Patch();
                    mainHarmony.CreateClassProcessor(typeof(uGUI_PDA_OnClosePDA_Patch)).Patch();
                    UnityEngine.Debug.LogWarning("[GPS-PATCH]: LocatorSupportPatch dynamically injected.");
                }

                if (Config.PreventPrefabSpawnGarbageCachePatch)
                {
                    if (ManualPatch(typeof(PreventPrefabSpawnGarbageCachePatch), mainHarmony))
                    {
                        mainHarmony.CreateClassProcessor(typeof(UniqueIdentifierAwakeSpyPatch)).Patch();
                        UnityEngine.Debug.LogWarning("[GPS-PATCH]: UniqueIdentifierAwakeSpyPatch dynamically injected.");
                    }
                }

                if (Config.ForceDeconstructBaseModulesWithAltPatch)
                {
                    mainHarmony.CreateClassProcessor(typeof(ForceDeconstructBaseModulesWithAltPatch)).Patch();
                    UnityEngine.Debug.LogWarning("[GPS-PATCH]: ForceDeconstructBaseModulesWithAltPatch dynamically injected.");
                }

                if (Config.FixSeamothPropellerHandPatch)
                {
                    mainHarmony.CreateClassProcessor(typeof(FixSeamothPropellerHandPatch)).Patch();
                    UnityEngine.Debug.LogWarning("[GPS-PATCH]: FixSeamothPropellerHandPatch dynamically injected.");
                }

                if (Config.PreventQuickSlotsPlusCrashPatch)
                {
                    ManualPatch(typeof(PreventQuickSlotsPlusCrashPatch), mainHarmony);
                }

                if (Config.PreventSubnauticaMapCrashPatch)
                {
                    ManualPatch(typeof(PreventSubnauticaMapCrashPatch), mainHarmony);
                }

                if (Config.PreventWaterBarAwakeCrashPatch)
                {
                    ManualPatch(typeof(PreventWaterBarAwakeCrashPatch), mainHarmony);
                }


                if (Config.PreventMonitorLauncherCrashPatch)
                {
                    ManualPatch(typeof(PreventMonitorLauncherCrashPatch), mainHarmony);
                }

                if (Config.PreventEntitySpawnerCrashPatch)
                {
                    ManualPatch(typeof(PreventEntitySpawnerCrashPatch), mainHarmony);
                }

                if (Config.EnableDebugTools)
                {
                    //mainHarmony.CreateClassProcessor(typeof(PreventDragonIndustriesDuplicationPatch)).Patch();
                    //mainHarmony.CreateClassProcessor(typeof(Protobuf_Serialize_Spy_Patch)).Patch();

                    mainHarmony.CreateClassProcessor(typeof(ZeroCoordinatesScannerPatch)).Patch();
                    mainHarmony.CreateClassProcessor(typeof(Protobuf_GlobalSaveShield_Patch)).Patch();
                    UnityEngine.Debug.LogWarning("[GPS-PATCH]: ZeroCoordinatesScannerPatch dynamically injected.");
                }

                if (Config.EnableMoraleSystemFixPatch)
                {
                    if (MoraleSystem_Fix_Patch.InjectPatchIfModPresent(mainHarmony))
                    {
                        UnityEngine.Debug.LogWarning("[GPS-PATCH]: MoraleSystemFixPatch dynamically injected.");
                    }
                }

                Debug.LogWarning("[GPS-PATCH] All stability engines and Locator features fully loaded automatically!");
            }
            catch (Exception ex)
            {
                Debug.LogError("[GPS-PATCH] Fatal error during main patch initialization: " + ex.ToString());
                ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.MainPatchError"), ex.ToString()));
            }
        }

        public static bool ManualPatch(Type targetClass, Harmony harmony, string patch_type = "PATCH")
        {
            if (targetClass == null) return false;

            // Получаем имя класса для красивого логирования
            string className = targetClass.Name;

            // Ищем метод получения цели патча
            MethodInfo getTargetMethod = AccessTools.Method(targetClass, "GetTargetMethod");
            if (getTargetMethod == null)
            {
                Debug.LogWarning($"[GPS-{patch_type}]: ERROR: GetTargetMethod not found. {className} skipped.");
                return false;
            }

            // Вызываем GetTargetMethod, чтобы узнать, что именно мы патчим
            MethodBase target = null;
            try
            {
                target = (MethodBase)getTargetMethod.Invoke(null, null);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GPS-{patch_type}]: ERROR: Exception while executing GetTargetMethod in {className}: {ex.Message}");
                return false;
            }

            // Если целевой мод/метод отсутствует — безопасно пропускаем
            if (target == null)
            {
                Debug.LogWarning($"[GPS-{patch_type}]: GetTargetMethod return null. {className} skipped.");
                return false;
            }

            // Ищем префикс и постфикс (если их нет, AccessTools вернет null, это нормально)
            MethodInfo prefixMethod = AccessTools.Method(targetClass, "Prefix");
            MethodInfo postfixMethod = AccessTools.Method(targetClass, "Postfix");

            // Превращаем их в структуры, понятные Harmony
            HarmonyMethod prefix = prefixMethod != null ? new HarmonyMethod(prefixMethod) : null;
            HarmonyMethod postfix = postfixMethod != null ? new HarmonyMethod(postfixMethod) : null;

            if (prefix == null && postfix == null)
            {
                Debug.LogError($"[GPS-{patch_type}]: ERROR: prefix == null && postfix == null in {className}");
                return false;
            }

            // Регистрируем патч в Harmony
            harmony.Patch(target, prefix: prefix, postfix: postfix);

            Debug.LogWarning($"[GPS-{patch_type}]: {className} dynamically injected.");

            return true;
        }
    }
}
