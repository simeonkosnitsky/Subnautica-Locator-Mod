using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // ПАТЧ СТАБИЛЬНОСТИ ДЛЯ SMLHELPER (Убирает взрыв ArgumentException при спавне)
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
                // Если мода нет, возвращаем null.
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

                // 1. Проверяем текущее состояние конечного автомата корутины
                FieldInfo stateField = instanceType.GetField("<>1__state", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                                       ?? instanceType.GetField("state", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                int currentState = stateField != null ? (int)stateField.GetValue(__instance) : -1;

                // Нас интересует шаг сразу ПОСЛЕ завершения асинхронного yield return GetPrefabAsync(task).
                // Обычно в Mono-компиляторе это состояние 1. Если поле состояния отсутствует, сканируем task напрямую.
                if (currentState == 1 || stateField == null)
                {
                    FieldInfo taskField = null;
                    FieldInfo logStringField = null;

                    // 2. Сканируем поля скрытого класса, чтобы найти контейнер результата 'task' и имя лога 'stringToLog'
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

                    // 3. ЕСЛИ КОНТЕЙНЕР РЕЗУЛЬТАТА НАЙДЕН
                    if (taskField != null)
                    {
                        TaskResult<GameObject> taskInstance = taskField.GetValue(__instance) as TaskResult<GameObject>;

                        if (taskInstance != null)
                        {
                            // Читаем реальный GameObject, который SMLHelper достал из базы данных игры!
                            GameObject resolvedPrefab = taskInstance.Get();

                            // Тот самый триггер: если база вернула NULL (префаб потерян/не существует)
                            if (resolvedPrefab == null)
                            {
                                // Вытаскиваем строковое имя потерянного объекта для красивого и честного лога
                                string missingPrefabName = (logStringField?.GetValue(__instance) as string) ?? "Unknown_Asset";

                                //Debug.LogError($"PreventEntitySpawnerCrashPatch.Prefix: taskField.Name: {taskField.Name} logStringField.Name: {logStringField.Name} ...");

                                // ВЫВОДИМ ОФИЦИАЛЬНЫЙ СУПЕР-ЛОГ СТАБИЛЬНОСТИ
                                Debug.LogError($"PreventEntitySpawnerCrashPatch.Prefix: EntitySpawner dynamic check failed: Prefab for '{missingPrefabName}' is completely NULL in PrefabDatabase! Safely aborting coroutine execution to prevent a hard crash.");

                                // Говорим Unity, что корутина завершила работу, предотвращая вызов сломанного Instantiate и GetComponent()
                                __result = false;
                                return false; // Прерываем сломанный шаг MoveNext() на корню!
                            }
                        }
                    }
                }
            }

            // Если префаб успешно нашелся (resolvedPrefab != null), или это другой шаг корутины —
            // патч возвращает true, позволяя SMLHelper выполнить оригинальный, нативный спавн!
            return true;
        }
    }
}
