using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // Fix for crash when scene loading is skipped during new game creation in QuickSlotsPlus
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

        // Dynamically find the target method of the QuickSlotsPlus mod so that our mod compiles,
        // even if the user doesn't have this mod or it's a different version
        public static MethodBase GetTargetMethod()
        {
            Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:TargetMethod started");
            // Look for the LabelUtil class in the QuickSlotsPlus assembly
            System.Type labelUtilType = AccessTools.TypeByName("QuickSlotsPlus.Utility.LabelUtil");
            if (labelUtilType != null)
            {
                Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:TargetMethod labelUtilType found");
                // Find the DrawLabels method that causes the engine crash
                return AccessTools.Method(labelUtilType, "DrawLabels");
            }
            Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:TargetMethod labelUtilType not found");
            return null; // If the QuickSlotsPlus mod is not present, the patch will simply be ignored
        }

        public static bool Prefix()
        {
            if (!Initializer.Config.PreventQuickSlotsPlusCrashPatch) return true;

            //Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix started");

            // 1. LOADING SCREEN PROTECTION: If loading is still in progress — block hard
            if (!uGUI_SceneLoading.IsLoadingScreenFinished)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Loading screen active, blocking.");
                return false;
            }

            // 2. FIRST FRAME APPEARANCE PROTECTION: If the player or the pod doesn't exist yet
            if (Player.main == null || EscapePod.main == null)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Player or EscapePod not exist yet, blocking.");
                return false;
            }

            // 3. CRITICAL STEP: INTRODUCE MEMORY STABILIZATION DELAY
            // Remember the exact time when the player physically woke up in the pod
            if (spawnTime < 0f)
            {
                // Use Time.unscaledTime, since at game start Time.time may be paused
                spawnTime = Time.unscaledTime;
                Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Player emerged! Initializing memory stabilization cooldown at unscaledTime: {spawnTime}");
            }

            // Calculate how many seconds have passed since the player appeared
            float secondsSinceSpawn = Time.unscaledTime - spawnTime;
            float min_dt = 3f;

            // PENETRATING BUFFER: During the first min_dt seconds after appearing in the pod,
            // CATEGORICALLY FORBID QuickSlotsPlus from launching memory scans!
            if (secondsSinceSpawn < min_dt)
            {
                Debug.LogWarning($"[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Memory stabilization in progress ({secondsSinceSpawn:F1}s / {min_dt:F1}s). Safely blocked dangerous FindObjectsOfType call.");
                return false;
            }

            // After min_dt seconds, when all of SeaToSea mods and the map have loaded and memory is stable:
            //Debug.LogWarning("[GPS-SHIELD] PreventQuickSlotsPlusCrashPatch:Prefix Memory stabilized. Allowing QuickSlotsPlus to scan prefabs safely.");
            return true;
        }
    }
}
