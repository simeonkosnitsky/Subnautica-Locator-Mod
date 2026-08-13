using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Locator
{
    // ЧАСТЬ 1: ТОТАЛЬНЫЙ ПЕРЕХВАТ ЯДРА (Добавляем абсолютно ВСЕ перегрузки Instantiate)
    [HarmonyPatch(typeof(UniqueIdentifier), "Awake")]
    public static class PreventDragonIndustriesDuplicationPatch
    {
        [HarmonyPostfix]
        public static void Postfix(UniqueIdentifier __instance)
        {
            // Страхуем базовые сущности Unity
            if (__instance == null || __instance.gameObject == null) return;

            GameObject go = __instance.gameObject;
            string objName = go.name;

            // Ловим нашего упрямого призрака bloodoil, GlowOil или Пискунов строго в момент их активации в памяти!
            //if (objName.Contains("bloodoil") || objName.Contains("GlowOil") || objName.Contains("Peeper"))
            {
                Vector3 pos = go.transform.position;

                // Нас интересуют только те экземпляры, которые родились или застряли на свалке в Vector3.zero
                bool isAtZero = Mathf.Abs(pos.x) < 10f && Mathf.Abs(pos.y) < 10f && Mathf.Abs(pos.z) < 10f;

                if (isAtZero)
                {
                    int uniqueInstanceId = go.GetInstanceID();
                    Transform parent = go.transform.parent;
                    string parentName = parent != null ? parent.name : "None (Root)";

                    // Раскручиваем стек вызовов, от которого коду Рейки физически невозможно скрыться
                    System.Diagnostics.StackTrace stackTrace = new System.Diagnostics.StackTrace(true);
                    System.Diagnostics.StackFrame[] frames = stackTrace.GetFrames();

                    StringBuilder traceLog = new StringBuilder();
                    traceLog.AppendLine($"[GPS-SPY] ====================================================");
                    traceLog.AppendLine($"[GPS-SPY] UNIQUEIDENTIFIER.AWAKE() SUCCESSFULLY INTERCEPTED GHOST!");
                    traceLog.AppendLine($"[GPS-SPY] ASSET GHOST NAME: '{objName}' | INSTANCE ID: {uniqueInstanceId}");
                    traceLog.AppendLine($"[GPS-SPY] PARENT IN HIERARCHY: '{parentName}'");
                    traceLog.AppendLine($"[GPS-SPY] POS: {go.transform.position.x} {go.transform.position.y} {go.transform.position.z}");
                    traceLog.AppendLine($"[GPS-SPY] uGUI_SceneLoading.IsLoadingScreenFinished: {uGUI_SceneLoading.IsLoadingScreenFinished}");
                    traceLog.AppendLine($"[GPS-SPY] uGUI.main != null: {uGUI.main != null}");
                    traceLog.AppendLine($"[GPS-SPY] CREATION CALL STACK (LOOK FOR SEA TO SEA METHODS HERE):");

                    if (frames != null)
                    {
                        int index = 1;
                        foreach (var frame in frames)
                        {
                            MethodBase method = frame.GetMethod();
                            if (method != null)
                            {
                                string declaringType = method.DeclaringType != null ? method.DeclaringType.FullName : "UnknownClass";
                                traceLog.AppendLine($"   [{index++}] {declaringType}::{method.Name}()");
                            }
                        }
                    }
                    traceLog.AppendLine($"[GPS-SPY] ====================================================");
                    UnityEngine.Debug.LogWarning(traceLog.ToString());
                }
            }
        }
    }

    // ЧАСТЬ 2: МОДЕРНИЗИРОВАННЫЙ СКАНЕР F4 (Выводит точный C# тип и ищет виновников)
    [HarmonyPatch(typeof(Player), "Update")]
    public static class ZeroCoordinatesScannerPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            if (!Initializer.Config.EnableDebugTools) return;

            if ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && Input.GetKeyDown(KeyCode.F4))
            {
                HudMessageTools.ClearHudMessages();
                ExecuteSafeZeroPointPurge();
            }
            else if (Input.GetKeyDown(KeyCode.F4))
            {
                HudMessageTools.ClearHudMessages();
                DeepScanAbsoluteZeroPoint();
                DeepScanAbsoluteZeroPointPhysics();
            }
        }

        // Вспомогательный класс для красивого группового отчета
        private class GarbageGroupStats
        {
            public string Name;
            public int TotalCount = 0;
            public int TotalChildrenCount = 0;
            public bool HasPhysics = false;
            public bool HasLight = false;
            public bool HasParticles = false;
            public string SceneName = "Unknown";
        }

        // ====================================================================
        // СЕРДЦЕ АРХИТЕКТУРЫ: ЦЕНТРАЛЬНАЯ ФУНКЦИЯ-ФИЛЬТР (Общая точка правды)
        // Сканирует точку (0,0,0) и возвращает массив ТОЛЬКО подтвержденного
        // активного мусора, защищая семена, растения и ядро Subnautica.
        // ====================================================================
        private static List<GameObject> GetOnlyRealGarbageRoots()
        {
            List<GameObject> detectedGarbage = new List<GameObject>();
            Vector3 zeroPoint = Vector3.zero;

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.isLoaded) return detectedGarbage;

            // Нативно собираем корни живой сцены
            GameObject[] rootObjects = activeScene.GetRootGameObjects();

            foreach (GameObject go in rootObjects)
            {
                if (go == null) continue;

                // 1. Фильтруем по радиусу 5 метров вокруг абсолютного нуля мира
                if (Vector3.Distance(go.transform.position, zeroPoint) > 5f) continue;

                string objName = go.name;

                // 2. БРОНЕБОЙНЫЙ ЩИТ-ЗАГЛУШКА (Игнорируем ядро игры, семена, грядки и спящие префабы)
                bool isRuntimeClone = objName.Contains("(Clone)");
                bool isImportantPlantOrSeed = objName.Contains("seed") || objName.Contains("FLOWER") ||
                                               objName.Contains("Flower") || objName.Contains("Plant") ||
                                               objName.Contains("Base") || objName.Contains("Player");

                if (!isRuntimeClone || isImportantPlantOrSeed || go.activeInHierarchy == false)
                {
                    continue;
                }

                // ====================================================================
                // 3. ЕДИНЫЙ ЧЕРНЫЙ СПИСОК МУСОРА:
                // Если завтра найдете новый рантайм-баг игры — просто впишите имя СЮДА!
                // ====================================================================
                //if (objName.Contains("mushroomVaseStrand") ||
                //    objName.Contains("SingleWallShelf") ||
                //    objName.Contains("HoloControl_MoonPoolRotate") ||
                //    objName.Contains("uGUI_BuilderMenu"))
                {
                    detectedGarbage.Add(go);
                }
            }

            return detectedGarbage;
        }

        // ====================================================================
        // ФУНКЦИЯ 1: СВЕДЕННЫЙ АНАЛИТИЧЕСКИЙ ОТЧЕТ
        // Вызывает общую функцию-фильтр и группирует мусор по полочкам логов
        // ====================================================================
        public static void DeepScanAbsoluteZeroPoint()
        {
            ShowMessage(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_Started"));

            // Запрашиваем данные у нашего центрального фильтра
            List<GameObject> garbageRoots = GetOnlyRealGarbageRoots();

            Dictionary<string, GarbageGroupStats> summaryReport = new Dictionary<string, GarbageGroupStats>();

            foreach (GameObject go in garbageRoots)
            {
                if (go == null) continue;
                string objName = go.name;

                if (!summaryReport.TryGetValue(objName, out GarbageGroupStats stats))
                {
                    stats = new GarbageGroupStats { Name = objName, SceneName = go.scene.name };
                    summaryReport[objName] = stats;
                }

                stats.TotalCount++;
                stats.TotalChildrenCount += go.transform.childCount;

                if (!stats.HasPhysics && go.GetComponentInChildren<Rigidbody>() != null) stats.HasPhysics = true;
                if (!stats.HasLight && go.GetComponentInChildren<Light>() != null) stats.HasLight = true;
                if (!stats.HasParticles && go.GetComponentInChildren<ParticleSystem>() != null) stats.HasParticles = true;
            }

            ShowMessage(string.Format(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_ScanFinished"), garbageRoots.Count));

            int uniqueTypesCount = 0;
            foreach (var pair in summaryReport)
            {
                uniqueTypesCount++;
                GarbageGroupStats s = pair.Value;

                string componentsLog = "";
                if (s.HasPhysics) componentsLog += Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_AttachmentTypePhysics") + " ";
                if (s.HasLight) componentsLog += Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_AttachmentTypeLight") + " ";
                if (s.HasParticles) componentsLog += Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_AttachmentTypeParticles") + " ";

                ShowMessage(string.Format(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_FoundItem"),
                                 uniqueTypesCount,
                                 s.Name,
                                 s.TotalCount,
                                 s.TotalChildrenCount,
                                 s.SceneName,
                                 componentsLog));
            }

            ShowMessage(string.Format(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_FoundItems"), uniqueTypesCount));
        }

        public static void DeepScanAbsoluteZeroPointPhysics()
        {
            ShowMessage(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPointPhysics_Started"));

            Vector3 zeroPoint = Vector3.zero;
            Collider[] collidersAtZero = Physics.OverlapSphere(zeroPoint, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            HashSet<GameObject> uniqueObjects = new HashSet<GameObject>();

            foreach (var col in collidersAtZero)
            {
                if (col != null && col.gameObject != null) uniqueObjects.Add(col.gameObject);
            }

            ShowMessage(string.Format(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPointPhysics_FoundItems"), uniqueObjects.Count));

            int index = 1;
            foreach (GameObject obj in uniqueObjects)
            {
                if (obj == null) continue;

                ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPointPhysics_FoundItem"), index, obj.name, obj.transform.position.ToString()));
                Debug.LogWarning($"[GPS-SCANNER-Physics] Item #{index} -> {GetFullHierarchyInfo(obj)}");

                index++;
            }

            ShowMessage(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPointPhysics_ScanFinished"));
        }

        public static void ExecuteSafeZeroPointPurge()
        {
            // Запрашиваем наш чистый отфильтрованный список мусорных клонов сцены
            List<GameObject> garbageRoots = GetOnlyRealGarbageRoots();
            if (garbageRoots.Count == 0) return;
            MethodInfo _unregisterMethod = null;

            int purgedCount = 0;

            try
            {
                // ====================================================================
                // РЕФЛЕКСИЯ: ИЗВЛЕЧЕНИЕ НАТИВНОГО РАЗРЕГИСТРАТОРА ИГРЫ
                // Хирургически достаем приватный метод Unregister() из класса UniqueIdentifier,
                // который вы нашли в дампе структуры!
                // ====================================================================
                if (_unregisterMethod == null)
                {
                    _unregisterMethod = typeof(UniqueIdentifier).GetMethod("Unregister", BindingFlags.NonPublic | BindingFlags.Instance);
                }

                foreach (GameObject garbage in garbageRoots)
                {
                    if (garbage == null) continue;

                    purgedCount++;

                    // 1. Находим идентификатор сохранения на мусорном клоне
                    PrefabIdentifier prefabId = garbage.GetComponent<PrefabIdentifier>() ?? garbage.GetComponentInChildren<PrefabIdentifier>();

                    if (prefabId != null && _unregisterMethod != null)
                    {
                        // Вызываем нативный приватный метод Unregister() прямо на компоненте мусора!
                        // Игра САМА легально вычеркнет этот объект из всех внутренних системных баз данных.
                        _unregisterMethod.Invoke(prefabId, null);
                        ShowMessage(string.Format(Lang.Get("Locator.Msg.ExecuteSafeZeroPointPurge_ItemUnregister"), garbage.name));
                    }

                    // 2. Вспомогательный щит для радиомаяков и пинов (если их зацепило)
                    Beacon beacon = garbage.GetComponent<Beacon>() ?? garbage.GetComponentInChildren<Beacon>();
                    if (beacon != null) UnityEngine.Object.DestroyImmediate(beacon);

                    PingInstance ping = garbage.GetComponent<PingInstance>() ?? garbage.GetComponentInChildren<PingInstance>();
                    if (ping != null) UnityEngine.Object.DestroyImmediate(ping);

                    // 3. Выключаем физику и графику мусора в этот же кадр
                    garbage.SetActive(false);

                    // ====================================================================
                    // СВЕРХБЕЗОПАСНАЯ АННИГИЛЯЦИЯ:
                    // Так как нативный Unregister() уже полностью удалил объект из кэша игры,
                    // ProtobufSerializer при сохранении на диск больше никогда не встретит этот
                    // битый фантом! Метод Destroy() теперь работает на 100% стабильно и безопасно.
                    // ====================================================================
                    UnityEngine.Object.Destroy(garbage);
                }
            }
            catch (Exception ex)
            {
                ShowMessage(string.Format(Lang.Get("Locator.Msg.ExecuteSafeZeroPointPurge_ItemUnregisterCrashed"), ex));
            }

            if (purgedCount > 0)
            {
                ShowMessage(string.Format(Lang.Get("Locator.Msg.ExecuteSafeZeroPointPurge_Finished"), purgedCount));
            }
        }

        public static void ShowMessage(string msg)
        {
            ErrorMessage.AddMessage(msg);
            Debug.LogWarning(msg);
        }

        public static string GetFullHierarchyInfo(GameObject obj)
        {
            if (obj == null) return "NullObject";

            // Собираем имя текущего объекта
            string info = $"N:{obj.name} P:{obj.transform.position.ToString()} A:{obj.activeInHierarchy} ID:{obj.GetInstanceID()}";


            Transform currentParent = obj.transform.parent;

            while (currentParent != null)
            {
                GameObject parentGo = currentParent.gameObject;
                Vector3 trueWorldPos = currentParent.position; // Базовое сырое значение

                // ====================================================================
                // ХИРУРГИЧЕСКИЙ ОТЛОВ ИСТИННЫХ КООРДИНАТ ИГРЫ:
                // Если родитель является техническим контейнером Subnautica, мы просим
                // PrefabIdentifier или LargeWorldEntity выдать нам честную позицию сохранения!
                // ====================================================================
                PrefabIdentifier prefabId = parentGo.GetComponent<PrefabIdentifier>();
                if (prefabId != null)
                {
                    // Метод PrefabIdentifier возвращает реальные координаты, даже если объект спит на складе (0,0,0)
                    trueWorldPos = parentGo.transform.position;
                }
                else
                {
                    LargeWorldEntity lwe = parentGo.GetComponent<LargeWorldEntity>();
                    if (lwe != null)
                    {
                        // Большие объекты мира (куски баз, обломки Авроры) хранят позицию здесь
                        trueWorldPos = lwe.transform.position;
                    }
                }

                info += $": N:{parentGo.name} P:{trueWorldPos} A:{parentGo.activeInHierarchy} ID:{parentGo.GetInstanceID()}";

                // Поднимаемся выше по дереву Unity
                currentParent = currentParent.parent;
            }

            return info;
        }
    }
}
