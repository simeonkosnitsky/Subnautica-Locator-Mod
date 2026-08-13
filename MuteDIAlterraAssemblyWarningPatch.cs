using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // Removes the annoying "Could not find valid mod assembly" messages that are implemented in tryGetModDLL in ReikaKalseki.DIAlterra.SNUtil
    // and in fact are not a problem, but look like an Exception
    // Fix issue with:
    //DRAGON INDUSTRIES - ALTERRA DIVISION: Could not find valid mod assembly: Void log(System.String, System.Reflection.Assembly, Int32) in ReikaKalseki.DIAlterra.SNUtil
    //Void apply() in ReikaKalseki.DIAlterra.HarmonySystem
    //Void Load() in ReikaKalseki.DIAlterra.DIMod
    //System.Object InternalInvoke(System.Object, System.Object[], System.Exception ByRef) in System.Reflection.MonoMethod
    //System.Object Invoke(System.Object, System.Reflection.BindingFlags, System.Reflection.Binder, System.Object[], System.Globalization.CultureInfo) in System.Reflection.MonoMethod
    //System.Object Invoke(System.Object, System.Object[]) in System.Reflection.MethodBase
    //Boolean TryInvoke() in QModManager.Patching.QModPatchMethod
    //Void InitializeMods(System.Collections.Generic.List`1[QModManager.Patching.QMod], QModManager.Patching.PatchingOrder) in QModManager.API.ModLoading.Initializer
    //Void PreInitializeQMods() in QModInstaller.BepInEx.Plugins.QMMLoader
    //Void Awake() in QModInstaller.BepInEx.Plugins.QMMLoader
    //UnityEngine.Component Internal_AddComponentWithType(System.Type) in UnityEngine.GameObject
    //UnityEngine.Component AddComponent(System.Type) in UnityEngine.GameObject
    //Void Start() in BepInEx.Bootstrap.Chainloader
    //Void Awake() in SystemsSpawner
    public static class MuteDIAlterraAssemblyWarningPatch
    {
        public static MethodBase GetTargetMethod()
        {
            System.Type snUtilType = AccessTools.TypeByName("ReikaKalseki.DIAlterra.SNUtil");
            if (snUtilType != null)
            {
                // Look for the 'log' method, which takes string, Assembly and int
                return AccessTools.Method(snUtilType, "log", new System.Type[] { typeof(string), typeof(Assembly), typeof(int) });
            }
            return null;
        }

        public static bool Prefix(string s, Assembly a, int indent)
        {
            // Debug.LogWarning($"[GPS-SHIELD] MuteDIAlterraAssemblyWarningPatch: s: {s}");
            // If SeaToSea mod tries to log a warning about a missing assembly due to QMods paths:
            if (!string.IsNullOrEmpty(s) && s.Contains("Could not find valid mod assembly"))
            {
                // Softly write a debug message to our own mod's log
                Debug.LogWarning("[GPS-SHIELD] MuteDIAlterraAssemblyWarningPatch: Muted DIAlterra 'Could not find valid mod assembly' warning.");

                // CRITICAL STEP: Return false!
                // We completely cancel the execution of the original SNUtil.log method for this string.
                return false;
            }

            // For all other important game logs and critical Sea to Sea mod errors —
            // return true, allowing SeaToSea mod to normally write data to log files
            return true;
        }
    }
}
