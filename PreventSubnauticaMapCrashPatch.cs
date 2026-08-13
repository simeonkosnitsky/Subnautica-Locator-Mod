using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // Fix for the crash at game startup related to SubnauticaMap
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

        // Dynamically find the target method of the SubnauticaMap mod,
        // so that our Locator doesn't crash if the map is ever removed
        public static MethodBase GetTargetMethod()
        {
            Type mapControllerType = AccessTools.TypeByName("SubnauticaMap.Controller");
            if (mapControllerType != null)
            {
                // Find the Update method, which spams memory iteration every second
                return AccessTools.Method(mapControllerType, "Update");
            }
            return null;
        }

        public static bool Prefix()
        {
            if (!Initializer.Config.PreventSubnauticaMapCrashPatch) return true;

            //Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix started");

            // 1. LOADING SCREEN PROTECTION: If loading is still in progress — hard block
            if (!uGUI_SceneLoading.IsLoadingScreenFinished)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Loading screen active, blocking.");
                return false;
            }

            // 2. FIRST FRAME SPAWN PROTECTION: If the player or escape pod doesn't exist yet
            if (Player.main == null || EscapePod.main == null)
            {
                Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Player or EscapePod not exist yet, blocking.");
                return false;
            }

            // 3. CRITICAL STEP: INTRODUCTION OF MEMORY STABILIZATION DELAY
            // Remember the exact time when the player physically woke up in the capsule
            if (spawnTime < 0f)
            {
                // Use Time.unscaledTime, as at game start Time.time may be paused
                spawnTime = Time.unscaledTime;
                Debug.LogWarning($"[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Player emerged! Initializing memory stabilization cooldown at unscaledTime: {spawnTime}");
            }

            // Calculate how many seconds have passed since the player spawned
            float secondsSinceSpawn = Time.unscaledTime - spawnTime;
            float min_dt = 3f;

            // ARMOR-PIERCING BUFFER: During the first min_dt seconds after spawning in the capsule,
            // WE CATEGORICALLY FORBID QuickSlotsPlus from running memory scans!
            if (secondsSinceSpawn < min_dt)
            {
                Debug.LogWarning($"[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Memory stabilization in progress ({secondsSinceSpawn:F1}s / {min_dt:F1}s). Safely blocked dangerous FindObjectsOfType call.");
                return false;
            }

            // After min_dt seconds, when all of SeaToSea mods and the map have loaded and memory is stable:
            //Debug.LogWarning("[GPS-SHIELD] PreventSubnauticaMapCrashPatch:Prefix Memory stabilized. Allowing QuickSlotsPlus to scan prefabs safely.");
            return true;
        }
    }
}
