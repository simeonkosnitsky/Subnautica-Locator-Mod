using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // Убираем назойливые сообщения "Could not find valid mod assembly" что реализованы в tryGetModDLL в ReikaKalseki.DIAlterra.SNUtil
    // и по факту не являются проблемой, но выгледят как Exception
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
                // Ищем метод 'log', который принимает string, Assembly и int
                return AccessTools.Method(snUtilType, "log", new System.Type[] { typeof(string), typeof(Assembly), typeof(int) });
            }
            return null;
        }

        public static bool Prefix(string s, Assembly a, int indent)
        {
            // Debug.LogWarning($"[GPS-SHIELD] MuteDIAlterraAssemblyWarningPatch: s: {s}");
            //Если Рейка пытается записать в лог предупреждение о потере сборки из - за QMods путей:
            if (!string.IsNullOrEmpty(s) && s.Contains("Could not find valid mod assembly"))
            {
                // Мягко пишем отладочное сообщение в лог нашего собственного мода
                Debug.LogWarning("[GPS-SHIELD] MuteDIAlterraAssemblyWarningPatch: Muted DIAlterra 'Could not find valid mod assembly' warning.");

                // КРИТИЧЕСКИЙ ШАГ: Возвращаем false!
                // Мы полностью отменяем выполнение оригинального метода SNUtil.log для этой строки.
                return false;
            }

            // Для всех остальных важных логов игры и критических ошибок мода Sea to Sea —
            // возвращаем true, позволяя Рейке штатно писать данные в файлы логов
            return true;
        }
    }
}
