using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    // ЧАСТЬ 1: перехват UWE.PrefabDatabase::TryGetPrefab который спавнит клоны в 0 0 0
    //[GPS-SPY] ====================================================
    //[GPS-SPY] UNIQUEIDENTIFIER.AWAKE() SUCCESSFULLY INTERCEPTED GHOST!
    //[GPS-SPY] ASSET GHOST NAME: 'bloodoil(Clone)' | INSTANCE ID: -900738
    //[GPS-SPY] PARENT IN HIERARCHY: 'None (Root)'
    //[GPS-SPY] CREATION CALL STACK(LOOK FOR SEA TO SEA METHODS HERE) :
    //   [1] Locator.PreventDragonIndustriesDuplicationPatch::Postfix()
    //   [2] UniqueIdentifier::DMD<UniqueIdentifier::Awake>()
    //   [3] UnityEngine.Object::Internal_CloneSingle()
    //   [4] UnityEngine.Object::Instantiate()
    //   [5] ReikaKalseki.DIAlterra.ObjectUtil::clone()
    //   [6] ReikaKalseki.DIAlterra.ObjectUtil::createWorldObject()
    //   [7] ReikaKalseki.DIAlterra.ObjectUtil::createWorldObject()
    //   [8] ReikaKalseki.Ecocean.GlowOil::GetGameObject()
    //   [9] ReikaKalseki.Ecocean.GlowOilNatural::GetGameObject()
    //   [10] SMLHelper.V2.Assets.ModPrefab::GetGameObjectInternal()
    //   [11] SMLHelper.V2.Patchers.PrefabDatabasePatcher::GetPrefabForFilename_Prefix()
    //   [12] UWE.PrefabDatabase::DMD<UWE.PrefabDatabase::GetPrefabForFilename>()
    //   [13] UWE.PrefabDatabase::TryGetPrefab()
    //   [14] CraftData::GetPrefabForTechType()
    //   [15] ReikaKalseki.DIAlterra.ObjectUtil::lookupPrefab()
    //   [16] ReikaKalseki.SeaToSea.LifeformScanningSystem+LifeformEntry::.ctor()
    //   [17] ReikaKalseki.SeaToSea.LifeformScanningSystem::getRequiredLifeforms()
    //   [18] ReikaKalseki.SeaToSea.LifeformScanningSystem::onObjectSeen()
    //   [19] ReikaKalseki.SeaToSea.C2CHooks::onHandSend()
    //   [20] GUIHand::DMD<GUIHand::Send>()
    //   [21] GUIHand::OnUpdate()
    //   [22] ManagedUpdate::Execute()
    //   [23] ManagedUpdate::Update()
    //[GPS - SPY] ====================================================
    public static class PreventPrefabSpawnGarbageCachePatch
    {
        private static readonly Dictionary<string, GameObject> stringPrefabCache = new Dictionary<string, GameObject>();
        private static GameObject cacheStorageContainer = null;

        // Временный список для сбора ВСЕХ физических клонов, рожденных Рейкой во время нашегоPrefix
        private static readonly List<GameObject> objectsToClean = new List<GameObject>();

        public static bool isInternalCall = false;

        public static MethodBase GetTargetMethod()
        {
            System.Type prefabDatabaseType = AccessTools.TypeByName("UWE.PrefabDatabase");
            if (prefabDatabaseType != null)
            {
                return AccessTools.Method(prefabDatabaseType, "TryGetPrefab", new Type[] { typeof(string), typeof(GameObject).MakeByRefType() });
            }
            return null;
        }

        private static Transform GetCacheStorage()
        {
            if (cacheStorageContainer == null)
            {
                cacheStorageContainer = new GameObject("[GPS_Cache_Storage]");
                UnityEngine.Object.DontDestroyOnLoad(cacheStorageContainer);
                cacheStorageContainer.transform.position = new Vector3(-9999f, -9999f, -9999f);
                cacheStorageContainer.SetActive(false);
            }
            return cacheStorageContainer.transform;
        }

        public static bool Prefix(string classId, ref GameObject prefab, ref bool __result)
        {
            if (!Initializer.Config.PreventPrefabSpawnGarbageCachePatch) return true;

            // Если это наш собственный рекурсивный запрос префаба — пропускаем наружу
            if (isInternalCall) return true;

            // Щит экрана загрузки
            if (!uGUI_SceneLoading.IsLoadingScreenFinished || uGUI.main == null) return true;
            if (string.IsNullOrEmpty(classId)) return true;

            // 1. СТРАТЕГИЯ СВЕРХБЫСТРОГО КЭША: Если объект уже изолирован, мгновенно отдаем и глушим вызов
            if (stringPrefabCache.TryGetValue(classId, out GameObject cachedPrefab) && cachedPrefab != null)
            {
                prefab = cachedPrefab;
                __result = true;
                return false; // Полный стоп-кран для всех последующих кадров игры!
            }

            // 2. СТРАТЕГИЯ УПРЕЖДАЮЩЕГО ПЕРЕХВАТА (Первый запуск):
            // Ловим виновников свалки
            //if (classId.Contains("bloodoil") || classId.Contains("GlowOil") || classId.Contains("Peeper") || classId.Contains("Natural"))
            {
                try
                {
                    // Очищаем список смертников перед началом рекурсии
                    objectsToClean.Clear();

                    Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: virtualization initiated for '{classId}'. Triggering deep database call...");

                    // Насильно вызываем TryGetPrefab. Сюда зайдет SMLHelper, вызовет код Рейки,
                    // а наша ловушка в UniqueIdentifier.Awake соберет ВСЕ рожденные физические объекты в список objectsToClean!
                    GameObject rawGarbagePrefab = null;
                    GameObject virtualClone = null;

                    isInternalCall = true;
                    bool success = UWE.PrefabDatabase.TryGetPrefab(classId, out rawGarbagePrefab);
                    isInternalCall = false;

                    if (rawGarbagePrefab != null)
                    {
                        Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: rawGarbagePrefab: {GetObjectDetails(rawGarbagePrefab, classId)}");
                    }

                    int n = 0;
                    foreach (GameObject go in objectsToClean)
                    {
                        if (go != null && go != rawGarbagePrefab)
                        {
                            if (rawGarbagePrefab != null && (go.transform?.root?.gameObject == rawGarbagePrefab || go.transform?.parent?.gameObject == rawGarbagePrefab))
                            {
                                continue;
                            }
                            Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: objectsToClean go[{n}]: {GetObjectDetails(go, "unknown")}");
                            n++;
                        }
                    }

                    if (n == 0)
                    {
                        prefab = rawGarbagePrefab;
                        if (prefab != null)
                        {
                            stringPrefabCache[classId] = prefab;
                            Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: Dual-Shield System Success! Return original prefab ({GetObjectDetails(prefab, classId)})");
                            __result = true;
                        }
                        else
                        {
                            Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: Dual-Shield System Success! original prefab not found for '{classId}'");
                        }
                    }
                    else
                    {
                        if (rawGarbagePrefab != null)
                        {
                            RegisterGarbageAsset(rawGarbagePrefab);

                            // Шаг А: Создаем ОДИН чистый виртуальный слепок для нашего RAM-словаря
                            virtualClone = UnityEngine.Object.Instantiate(rawGarbagePrefab);
                            virtualClone.name = rawGarbagePrefab.name?.Replace("(Clone)(Clone)", "(Clone)");
                            virtualClone.transform.SetParent(GetCacheStorage(), false);

                            // Сохраняем в глобальный кэш
                            stringPrefabCache[classId] = virtualClone;

                            // Подставляем наш чистый RAM-кэш наружу в out-параметр оригинальной игры
                            prefab = virtualClone;
                            __result = true;
                        }

                        // Шаг Б: МГНОВЕННОЕ ВЫЖИГАНИЕ ВСЕГО СПИСКА МУСОРА!
                        n = 0;
                        foreach (GameObject go in objectsToClean)
                        {
                            if (go != null && go != virtualClone)
                            {
                                string details = GetObjectDetails(go, classId);
                                UnityEngine.Object.DestroyImmediate(go);
                                Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: Erased rogue asset instance {n} : ({details}) successfully.");
                                n++;
                            }
                        }

                        if (virtualClone != null)
                        {
                            Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: Dual-Shield System Success! Isolated in RAM prefab clone ({GetObjectDetails(virtualClone, classId)}) with total erased rogues {n}");
                        }
                        else
                        {
                            Debug.LogWarning($"[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: Dual-Shield System Success! original prefab not found for '{classId}' with total erased rogues {n}");
                        }
                    }

                    objectsToClean.Clear();
                    // ВЕЛИКИЙ СТОП-КРАН: Запрещаем выполнение оригинального метода SMLHelper!
                    // Вся внешняя цепочка обрывается, и мусор больше никогда не вернется.
                    return false;
                }
                catch (Exception ex)
                {
                    Debug.LogError("[GPS-SHIELD] PreventPrefabSpawnGarbageCachePatch: virtualization failed: " + ex.Message);
                }
                finally
                {
                    objectsToClean.Clear();
                    isInternalCall = false;
                }
            }

            return true;
        }

        // ВНУТРЕННИЙ МЕТОД ДЛЯ НАШЕЙ МЫШЕЛОВКИ AWAKE
        public static void RegisterGarbageAsset(GameObject go)
        {
            if (go != null && !objectsToClean.Contains(go))
            {
                objectsToClean.Add(go);
            }
        }

        public static string GetObjectDetails(GameObject go, string classId)
        {
            string details = "";
            if (go != null)
            {
                details = $"name: '{go.name}' id: {go.GetInstanceID()} pos: {go.transform?.position.x} {go.transform?.position.y} {go.transform?.position.z} classId: '{classId}'";
            }
            return details;
        }
    }

    // ЧАСТЬ 2: СЕТЬ-ЛОВУШКА В AWAKE (Ловит абсолютно все скрытые Instantiate)
    [HarmonyPatch(typeof(UniqueIdentifier), "Awake")]
    public static class UniqueIdentifierAwakeSpyPatch
    {
        [HarmonyPostfix]
        public static void Postfix(UniqueIdentifier __instance)
        {
            if (!Initializer.Config.PreventPrefabSpawnGarbageCachePatch) return;
            if (__instance == null || __instance.gameObject == null) return;

            // Проверяем, взведен ли наш флаг внутренней изоляции префикса
            if (PreventPrefabSpawnGarbageCachePatch.isInternalCall)
            {
                GameObject go = __instance.gameObject;

                //Vector3 pos = go.transform.position;
                // Проверяем расширенную зону 10 метров во все стороны вокруг Vector3.zero
                //bool isAtZero = Mathf.Abs(pos.x) < 10f && Mathf.Abs(pos.y) < 10f && Mathf.Abs(pos.z) < 10f;

                //if (isAtZero)
                {
                    // Раскручиваем стек вызовов, чтобы на 1000% подтвердить, что этот объект
                    // родился именно внутри нашего метода упреждающего префикса!
                    System.Diagnostics.StackTrace stackTrace = new System.Diagnostics.StackTrace(false);
                    string stackString = stackTrace.ToString();

                    if (stackString.Contains("PreventPrefabSpawnGarbageCachePatch"))
                    {
                        PreventPrefabSpawnGarbageCachePatch.RegisterGarbageAsset(go);
                    }
                }
            }
        }
    }
}
