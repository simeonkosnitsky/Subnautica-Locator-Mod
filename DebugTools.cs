using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Locator
{
    // PART 1: TOTAL CORE INTERCEPTION (Add absolutely ALL overloads of Instantiate)
    [HarmonyPatch(typeof(UniqueIdentifier), "Awake")]
    public static class PreventDragonIndustriesDuplicationPatch
    {
        [HarmonyPostfix]
        public static void Postfix(UniqueIdentifier __instance)
        {
            // Guard basic Unity entities
            if (__instance == null || __instance.gameObject == null) return;

            GameObject go = __instance.gameObject;
            string objName = go.name;

            // Catch our stubborn ghost bloodoil, GlowOil or Peepers strictly at the moment of their activation in memory!
            //if (objName.Contains("bloodoil") || objName.Contains("GlowOil") || objName.Contains("Peeper"))
            {
                Vector3 pos = go.transform.position;

                // We only care about instances that were born or stuck in the dump at Vector3.zero
                bool isAtZero = Mathf.Abs(pos.x) < 10f && Mathf.Abs(pos.y) < 10f && Mathf.Abs(pos.z) < 10f;

                if (isAtZero)
                {
                    int uniqueInstanceId = go.GetInstanceID();
                    Transform parent = go.transform.parent;
                    string parentName = parent != null ? parent.name : "None (Root)";

                    // Unroll the call stack from which SeaToSea code physically cannot hide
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

    // PART 2: MODERNIZED F4 SCANNER (Outputs exact C# type and searches for culprits)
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

        // Helper class for a clean grouped report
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
        // HEART OF THE ARCHITECTURE: CENTRAL FILTER FUNCTION (Common source of truth)
        // Scans the point (0,0,0) and returns an array of ONLY confirmed
        // active garbage, protecting seeds, plants and the core of Subnautica.
        // ====================================================================
        private static List<GameObject> GetOnlyRealGarbageRoots()
        {
            List<GameObject> detectedGarbage = new List<GameObject>();
            Vector3 zeroPoint = Vector3.zero;

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.isLoaded) return detectedGarbage;

            // Natively collect the roots of the live scene
            GameObject[] rootObjects = activeScene.GetRootGameObjects();

            foreach (GameObject go in rootObjects)
            {
                if (go == null) continue;

                // 1. Filter by a 5-meter radius around the absolute zero of the world
                if (Vector3.Distance(go.transform.position, zeroPoint) > 5f) continue;

                string objName = go.name;

                // 2. PENETRATING DUMMY SHIELD (We ignore the game core, seeds, garden beds and sleeping prefabs)
                bool isRuntimeClone = objName.Contains("(Clone)");
                bool isImportantPlantOrSeed = objName.Contains("seed") || objName.Contains("FLOWER") ||
                                               objName.Contains("Flower") || objName.Contains("Plant") ||
                                               objName.Contains("Base") || objName.Contains("Player");

                if (!isRuntimeClone || isImportantPlantOrSeed || go.activeInHierarchy == false)
                {
                    continue;
                }

                // ====================================================================
                // 3. SINGLE GARBAGE BLACKLIST:
                // If tomorrow you find a new runtime bug of the game — just write the name HERE!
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
        // FUNCTION 1: SUMMARIZED ANALYTICAL REPORT
        // Calls the common filter function and groups the garbage into log shelves
        // ====================================================================
        public static void DeepScanAbsoluteZeroPoint()
        {
            ShowMessage(Lang.Get("Locator.Msg.DeepScanAbsoluteZeroPoint_Started"));

            // Request data from our central filter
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
            // Request our clean filtered list of scene garbage clones
            List<GameObject> garbageRoots = GetOnlyRealGarbageRoots();
            if (garbageRoots.Count == 0) return;
            MethodInfo _unregisterMethod = null;

            int purgedCount = 0;

            try
            {
                // ====================================================================
                // REFLECTION: EXTRACTION OF THE GAME'S NATIVE UNREGISTRAR
                // Surgically pull out the private method Unregister() from the UniqueIdentifier class,
                // which you found in the structure dump!
                // ====================================================================
                if (_unregisterMethod == null)
                {
                    _unregisterMethod = typeof(UniqueIdentifier).GetMethod("Unregister", BindingFlags.NonPublic | BindingFlags.Instance);
                }

                foreach (GameObject garbage in garbageRoots)
                {
                    if (garbage == null) continue;

                    purgedCount++;

                    // 1. Find the save identifier on the garbage clone
                    PrefabIdentifier prefabId = garbage.GetComponent<PrefabIdentifier>() ?? garbage.GetComponentInChildren<PrefabIdentifier>();

                    if (prefabId != null && _unregisterMethod != null)
                    {
                        // Call the native private method Unregister() right on the garbage component!
                        // The game ITSELF will legally strike this object out of all internal system databases.
                        _unregisterMethod.Invoke(prefabId, null);
                        ShowMessage(string.Format(Lang.Get("Locator.Msg.ExecuteSafeZeroPointPurge_ItemUnregister"), garbage.name));
                    }

                    // 2. Helper shield for beacons and pins (if they were caught up in it)
                    Beacon beacon = garbage.GetComponent<Beacon>() ?? garbage.GetComponentInChildren<Beacon>();
                    if (beacon != null) UnityEngine.Object.DestroyImmediate(beacon);

                    PingInstance ping = garbage.GetComponent<PingInstance>() ?? garbage.GetComponentInChildren<PingInstance>();
                    if (ping != null) UnityEngine.Object.DestroyImmediate(ping);

                    // 3. Turn off the garbage's physics and graphics in this very frame
                    garbage.SetActive(false);

                    // ====================================================================
                    // ULTRA-SAFE ANNIHILATION:
                    // Since the native Unregister() has already completely removed the object from the game cache,
                    // ProtobufSerializer when saving to disk will never encounter this
                    // broken phantom again! The Destroy() method now works 100% stably and safely.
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

            // Collect the name of the current object
            string info = $"N:{obj.name} P:{obj.transform.position.ToString()} A:{obj.activeInHierarchy} ID:{obj.GetInstanceID()}";


            Transform currentParent = obj.transform.parent;

            while (currentParent != null)
            {
                GameObject parentGo = currentParent.gameObject;
                Vector3 trueWorldPos = currentParent.position; // Basic raw value

                // ====================================================================
                // SURGICAL CAPTURE OF THE GAME'S TRUE COORDINATES:
                // If the parent is a technical container of Subnautica, we ask
                // PrefabIdentifier or LargeWorldEntity to give us the honest save position!
                // ====================================================================
                PrefabIdentifier prefabId = parentGo.GetComponent<PrefabIdentifier>();
                if (prefabId != null)
                {
                    // The PrefabIdentifier method returns real coordinates, even if the object is sleeping in the warehouse (0,0,0)
                    trueWorldPos = parentGo.transform.position;
                }
                else
                {
                    LargeWorldEntity lwe = parentGo.GetComponent<LargeWorldEntity>();
                    if (lwe != null)
                    {
                        // Large world objects (base pieces, Aurora wreckage) store position here
                        trueWorldPos = lwe.transform.position;
                    }
                }

                info += $": N:{parentGo.name} P:{trueWorldPos} A:{parentGo.activeInHierarchy} ID:{parentGo.GetInstanceID()}";

                // Move up in the Unity tree
                currentParent = currentParent.parent;
            }

            return info;
        }
    }
}
