using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // STABILITY PATCH FOR SMLHELPER (Removes the ArgumentException crash on spawn)
    // Fix issue with:
    // [SMLHelper/Error] no prefab found for GunPoolBarrier; process for Coordinated Spawn canceled.
    // ArgumentException: The Object you want to instantiate is null.
    //  at UnityEngine.Object.Instantiate(UnityEngine.Object original, UnityEngine.Vector3 position, UnityEngine.Quaternion rotation, System.Boolean awake) [0x0004b] in <11d76d5f2da344218c391ad1f20978b4>:0
    //  at UnityEngine.Object.Instantiate(UnityEngine.Object original, UnityEngine.Transform parent, UnityEngine.Vector3 position, UnityEngine.Quaternion rotation, System.Boolean awake) [0x0000d] in <11d76d5f2da344218c391ad1f20978b4>:0
    //  at UnityEngine.Object.Instantiate[T] (T original, UnityEngine.Transform parent, UnityEngine.Vector3 position, UnityEngine.Quaternion rotation, System.Boolean awake)[0x00001] in <11d76d5f2da344218c391ad1f20978b4>:0
    //  at EditorModifications.Instantiate (UnityEngine.GameObject prefab, UnityEngine.Transform parent, UnityEngine.Vector3 localPos, UnityEngine.Quaternion localRot, System.Boolean awake)[0x00000] in <3d78c751fabd4ca1b9ee3b3023b4a4d3>:0
    //  at UWE.Utils.InstantiateDeactivated (UnityEngine.GameObject prefab, UnityEngine.Vector3 localPosition, UnityEngine.Quaternion localRotation)[0x00000] in <3d78c751fabd4ca1b9ee3b3023b4a4d3>:0
    //  at SMLHelper.V2.MonoBehaviours.EntitySpawner+<SpawnAsync>d__2.MoveNext ()[0x000ef] in <21ae6a9b90624ee6a507253882306786>:0
    //  at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress)[0x00027] in <11d76d5f2da344218c391ad1f20978b4>:0
    // +
    //NullReferenceException: Object reference not set to an instance of an object
    //  at SMLHelper.V2.MonoBehaviours.EntitySpawner+<SpawnAsync>d__2.MoveNext () [0x000f9] in <21ae6a9b90624ee6a507253882306786>:0
    //  at UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress) [0x00027] in <11d76d5f2da344218c391ad1f20978b4>:0
    // Debug.LogError("[GPS-SHIELD] PreventEntitySpawnerCrashPatch:TargetMethod started.");
    public static class PreventEntitySpawnerCrashPatch
    {
        public static MethodBase GetTargetMethod()
        {
            System.Type seaToSeaModType = AccessTools.TypeByName("ReikaKalseki.SeaToSea.SeaToSeaMod");
            if (seaToSeaModType == null)
            {
                // If the mod is not present, return null.
                return null;
            }

            Type parentType = AccessTools.TypeByName("SMLHelper.V2.MonoBehaviours.EntitySpawner");
            if (parentType != null)
            {
                Type nestedType = AccessTools.Inner(parentType, "<SpawnAsync>d__2");
                if (nestedType != null)
                {
                    return AccessTools.Method(nestedType, "MoveNext");
                }
            }
            return null;
        }

        public static bool Prefix(object __instance, ref bool __result)
        {
            if (!Initializer.Config.PreventEntitySpawnerCrashPatch) return true;

            if (__instance != null)
            {
                Type instanceType = __instance.GetType();
                FieldInfo[] allFields = instanceType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                // 1. Check the current state of the coroutine state machine
                FieldInfo stateField = instanceType.GetField("<>1__state", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                                       ?? instanceType.GetField("state", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                int currentState = stateField != null ? (int)stateField.GetValue(__instance) : -1;

                // We are interested in the step immediately AFTER the completion of the async yield return GetPrefabAsync(task).
                // Usually in the Mono compiler this is state 1. If the state field is missing, we scan task directly.
                if (currentState == 1 || stateField == null)
                {
                    FieldInfo taskField = null;
                    FieldInfo logStringField = null;

                    // 2. Scan the fields of the hidden class to find the result container 'task' and the log name 'stringToLog'
                    foreach (var field in allFields)
                    {
                        if (field.FieldType == typeof(TaskResult<GameObject>))
                        {
                            taskField = field;
                        }
                        if (field.FieldType == typeof(string))
                        {
                            logStringField = field;
                        }
                    }

                    // 3. IF THE RESULT CONTAINER IS FOUND
                    if (taskField != null)
                    {
                        TaskResult<GameObject> taskInstance = taskField.GetValue(__instance) as TaskResult<GameObject>;

                        if (taskInstance != null)
                        {
                            // Read the actual GameObject that SMLHelper retrieved from the game's database!
                            GameObject resolvedPrefab = taskInstance.Get();

                            // That very trigger: if the database returned NULL (prefab is lost/doesn't exist)
                            if (resolvedPrefab == null)
                            {
                                // Extract the string name of the lost object for a clean and honest log
                                string missingPrefabName = (logStringField?.GetValue(__instance) as string) ?? "Unknown_Asset";

                                //Debug.LogError($"PreventEntitySpawnerCrashPatch.Prefix: taskField.Name: {taskField.Name} logStringField.Name: {logStringField.Name} ...");

                                // OUTPUT THE OFFICIAL STABILITY SUPER-LOG
                                Debug.LogError($"PreventEntitySpawnerCrashPatch.Prefix: EntitySpawner dynamic check failed: Prefab for '{missingPrefabName}' is completely NULL in PrefabDatabase! Safely aborting coroutine execution to prevent a hard crash.");

                                // Tell Unity that the coroutine has finished, preventing the call of the broken Instantiate and GetComponent()
                                __result = false;
                                return false; // Abort the broken MoveNext() step at the root!
                            }
                        }
                    }
                }
            }

            // If the prefab was successfully found (resolvedPrefab != null), or it's another step of the coroutine —
            // the patch returns true, allowing SMLHelper to perform the original, native spawn!
            return true;
        }
    }
}
