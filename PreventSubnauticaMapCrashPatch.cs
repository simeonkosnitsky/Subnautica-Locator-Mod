using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // Фикс на crash при запуске игры связанный с SubnauticaMap
    //========== OUTPUTTING STACK TRACE ==================
    //0x00007FFAAF0EA330 (UnityPlayer) UnityMain
    //0x00007FFAAF3EC229 (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFAAF44DC44 (UnityPlayer) PAL_Thread_YieldExecution
    //0x0000028216C7DC2A (Mono JIT Code) (wrapper managed-to-native) UnityEngine.Object:FindObjectsOfType (System.Type)
    //0x00000281A07BB4F3 (Mono JIT Code) UnityEngine.Object:FindObjectsOfType<T_REF> ()
    //0x0000028211AE867B (Mono JIT Code) SubnauticaMap.Controller:ScanResources (TechType)
    //0x0000028211AE8503 (Mono JIT Code) SubnauticaMap.Controller:<Update>b__71_0 (TechType)
    //0x0000028211AE849F (Mono JIT Code) SystemExtensions:ForEach<TechType> (System.Collections.Generic.IEnumerable`1<TechType>,System.Action`1<TechType>)
    //0x000002818CFC435B (Mono JIT Code) SubnauticaMap.Controller:Update ()
    //0x00000281A07ABD50 (Mono JIT Code) (wrapper runtime-invoke) object:runtime_invoke_void__this__ (object,intptr,intptr,intptr)
    //0x00007FFA90E7BFB0 (mono-2.0-bdwgc) mono_get_runtime_build_info
    //0x00007FFA90E02142 (mono-2.0-bdwgc) mono_perfcounters_init
    //0x00007FFA90E0B13F (mono-2.0-bdwgc) mono_runtime_invoke
    //0x00007FFAAF3EFBBD (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFAAF3ED13A (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFAAF3D0F69 (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFAAF3D101D (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFAAF18AFD0 (UnityPlayer) UnityMain
    //0x00007FFAAF2C9B37 (UnityPlayer) UnityMain
    //0x00007FFAAF2C9BD9 (UnityPlayer) UnityMain
    //0x00007FFAAF2CBBD2 (UnityPlayer) UnityMain
    //0x00007FFAAF0939A5 (UnityPlayer) PAL_Thread_SupportsThreads
    //0x00007FFAAF09241A (UnityPlayer) PAL_Thread_SupportsThreads
    //0x00007FFAAF096451 (UnityPlayer) PAL_Thread_SupportsThreads
    //0x00007FFAAF099D9B (UnityPlayer) UnityMain
    //ERROR: SymGetSymFromAddr64, GetLastError: 'Attempt to access invalid address.' (Address: 00007FF66D1C11F2)
    //0x00007FF66D1C11F2 (Subnautica) (function-name not available)
    //0x00007FFBD5B2E957 (KERNEL32) BaseThreadInitThunk
    //0x00007FFBD7E47C1C (ntdll) RtlUserThreadStart
    //========== END OF STACKTRACE ===========
    public static class PreventSubnauticaMapCrashPatch
    {
        private static float spawnTime = -1f;

        // Динамически ищем целевой метод мода SubnauticaMap,
        // чтобы наш Locator не падал, если карту когда-то удалят
        public static MethodBase GetTargetMethod()
        {
            Type mapControllerType = AccessTools.TypeByName("SubnauticaMap.Controller");
            if (mapControllerType != null)
            {
                // Находим метод Update, который каждую секунду спамит перебором памяти
                return AccessTools.Method(mapControllerType, "Update");
            }
            return null;
        }

        public static bool Prefix()
        {
            if (!Initializer.Config.PreventSubnauticaMapCrashPatch) return true;

            //Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix started");

            // 1. ЗАЩИТА ЭКРАНА ЗАГРУЗКИ: Если загрузка ещё идёт — жестко блокируем
            if (!uGUI_SceneLoading.IsLoadingScreenFinished)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Loading screen active, blocking.");
                return false;
            }

            // 2. ЗАЩИТА ПЕРВОГО КАДРА ПОЯВЛЕНИЯ: Если игрока или капсулы ещё нет
            if (Player.main == null || EscapePod.main == null)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Player or EscapePod not exist yet, blocking.");
                return false;
            }

            // 3. КРИТИЧЕСКИЙ ШАГ: ВВОДИМ ЗАДЕРЖКУ СТАБИЛИЗАЦИИ ПАМЯТИ
            // Запоминаем точное время, когда игрок физически очнулся в капсуле
            if (spawnTime < 0f)
            {
                // Используем Time.unscaledTime, так как при старте игры Time.time может стоять на паузе
                spawnTime = Time.unscaledTime;
                Debug.LogWarning($"[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Player emerged! Initializing memory stabilization cooldown at unscaledTime: {spawnTime}");
            }

            // Вычисляем, сколько секунд прошло с момента появления игрока
            float secondsSinceSpawn = Time.unscaledTime - spawnTime;
            float min_dt = 3f;

            // БРОНЕБОЙНЫЙ БУФЕР: В течение первых min_dt секунд после появления в капсуле
            // КАТЕГОРИЧЕСКИ ЗАПРЕЩАЕМ QuickSlotsPlus запускать сканирование памяти!
            if (secondsSinceSpawn < min_dt)
            {
                Debug.LogWarning($"[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Memory stabilization in progress ({secondsSinceSpawn:F1}s / {min_dt:F1}s). Safely blocked dangerous FindObjectsOfType call.");
                return false;
            }

            // Спустя min_dt секунд, когда все моды Рейки и карта прогрузились и память стабильна:
            //Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Memory stabilized. Allowing QuickSlotsPlus to scan prefabs safely.");
            return true;
        }
    }
}
