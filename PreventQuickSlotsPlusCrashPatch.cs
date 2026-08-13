using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // Фикс на crash при пропуске кат сцены во время создания новой игры в QuickSlotsPlus
    // Fix issue with:
    //========== OUTPUTTING STACK TRACE ==================
    //0x00007FFABED3A330 (UnityPlayer) UnityMain
    //0x00007FFABF03C229 (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFABF09DC44 (UnityPlayer) PAL_Thread_YieldExecution
    //0x000001D850DECD0A (Mono JIT Code) (wrapper managed-to-native) UnityEngine.Object:FindObjectsOfType(System.Type)
    //0x000001D858BFE0F3 (Mono JIT Code) UnityEngine.Object:FindObjectOfType(System.Type)
    //0x000001D858BFE073 (Mono JIT Code) UnityEngine.Object:FindObjectOfType<T_REF>()
    //0x000001D8EB1FE803 (Mono JIT Code) QuickSlotsPlus.Utility.LabelUtil:GetTextPrefab()
    //0x000001D8EB1FE44B (Mono JIT Code) QuickSlotsPlus.Utility.LabelUtil:DrawLabels(uGUI_QuickSlots)
    //0x000001D8EB1FE38B (Mono JIT Code) QuickSlotsPlus.Patches.uGUI_QuickSlots_Init_Patch:Postfix(uGUI_QuickSlots)
    //0x000001D853444BA3 (Mono JIT Code) (wrapper dynamic-method) uGUI_QuickSlots:DMD<uGUI_QuickSlots::Init>(uGUI_QuickSlots, IQuickSlots)
    //0x000001D86776B693 (Mono JIT Code) uGUI_QuickSlots:Update()
    //0x000001D87E6A5DF0 (Mono JIT Code) (wrapper runtime-invoke) object:runtime_invoke_void__this__(object, intptr, intptr, intptr)
    //0x00007FFB1532BFB0 (mono-2.0-bdwgc) mono_get_runtime_build_info
    //0x00007FFB152B2142 (mono-2.0-bdwgc) mono_perfcounters_init
    //0x00007FFB152BB13F (mono-2.0-bdwgc) mono_runtime_invoke
    //0x00007FFABF03FBBD (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFABF03D13A (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFABF020F69 (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFABF02101D (UnityPlayer) PAL_Thread_YieldExecution
    //0x00007FFABEDDAFD0 (UnityPlayer) UnityMain
    //0x00007FFABEF19B37 (UnityPlayer) UnityMain
    //0x00007FFABEF19BD9 (UnityPlayer) UnityMain
    //0x00007FFABEF1BBD2 (UnityPlayer) UnityMain
    //0x00007FFABECE39A5 (UnityPlayer) PAL_Thread_SupportsThreads
    //0x00007FFABECE241A (UnityPlayer) PAL_Thread_SupportsThreads
    //0x00007FFABECE6451 (UnityPlayer) PAL_Thread_SupportsThreads
    //0x00007FFABECE9D9B (UnityPlayer) UnityMain
    //ERROR: SymGetSymFromAddr64, GetLastError: 'Attempt to access invalid address.' (Address: 00007FF66D1C11F2)
    //0x00007FF66D1C11F2 (Subnautica) (function-name not available)
    //0x00007FFBD5B2E957 (KERNEL32) BaseThreadInitThunk
    //0x00007FFBD7E47C1C (ntdll) RtlUserThreadStart
    //========== END OF STACKTRACE ===========
    public static class PreventQuickSlotsPlusCrashPatch
    {
        private static float spawnTime = -1f;

        // Динамически ищем целевой метод мода QuickSlotsPlus, чтобы наш мод скомпилировался,
        // даже если у пользователя нет этого мода или он другой версии
        public static MethodBase GetTargetMethod()
        {
            Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:TargetMethod started");
            // Ищем класс LabelUtil в сборке QuickSlotsPlus
            System.Type labelUtilType = AccessTools.TypeByName("QuickSlotsPlus.Utility.LabelUtil");
            if (labelUtilType != null)
            {
                Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:TargetMethod labelUtilType found");
                // Находим метод DrawLabels, который вызывает падение движка
                return AccessTools.Method(labelUtilType, "DrawLabels");
            }
            Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:TargetMethod labelUtilType not found");
            return null; // Если мода QuickSlotsPlus нет, патч просто проигнорируется
        }

        public static bool Prefix()
        {
            if (!Initializer.Config.PreventQuickSlotsPlusCrashPatch) return true;

            //Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix started");

            // 1. ЗАЩИТА ЭКРАНА ЗАГРУЗКИ: Если загрузка ещё идёт — жестко блокируем
            if (!uGUI_SceneLoading.IsLoadingScreenFinished)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Loading screen active, blocking.");
                return false;
            }

            // 2. ЗАЩИТА ПЕРВОГО КАДРА ПОЯВЛЕНИЯ: Если игрока или капсулы ещё нет
            if (Player.main == null || EscapePod.main == null)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Player or EscapePod not exist yet, blocking.");
                return false;
            }

            // 3. КРИТИЧЕСКИЙ ШАГ: ВВОДИМ ЗАДЕРЖКУ СТАБИЛИЗАЦИИ ПАМЯТИ
            // Запоминаем точное время, когда игрок физически очнулся в капсуле
            if (spawnTime < 0f)
            {
                // Используем Time.unscaledTime, так как при старте игры Time.time может стоять на паузе
                spawnTime = Time.unscaledTime;
                Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Player emerged! Initializing memory stabilization cooldown at unscaledTime: {spawnTime}");
            }

            // Вычисляем, сколько секунд прошло с момента появления игрока
            float secondsSinceSpawn = Time.unscaledTime - spawnTime;
            float min_dt = 3f;

            // БРОНЕБОЙНЫЙ БУФЕР: В течение первых min_dt секунд после появления в капсуле
            // КАТЕГОРИЧЕСКИ ЗАПРЕЩАЕМ QuickSlotsPlus запускать сканирование памяти!
            if (secondsSinceSpawn < min_dt)
            {
                Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Memory stabilization in progress ({secondsSinceSpawn:F1}s / {min_dt:F1}s). Safely blocked dangerous FindObjectsOfType call.");
                return false;
            }

            // Спустя min_dt секунд, когда все моды Рейки и карта прогрузились и память стабильна:
            //Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Memory stabilized. Allowing QuickSlotsPlus to scan prefabs safely.");
            return true;
        }
    }
}
