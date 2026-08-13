
//#define DEBUG

using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    public enum ScannerMode
    {
        ScannerMode0 = 0,
        ScannerMode1 = 1,
        ScannerMode2 = 2
    }

    // Locator Support
    [HarmonyPatch(typeof(Player))]
    [HarmonyPatch(nameof(Player.Awake))]
    public static class LocatorSupportPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Player __instance)
        {
            if (__instance == null) return;

            // Attach our GPS controller directly to the player character
            if (__instance.gameObject.GetComponent<ScannerKeyHandler>() == null)
            {
                __instance.gameObject.AddComponent<ScannerKeyHandler>();
                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.LocatorAdded"));
                Debug.LogWarning("[GPS] GPS attached directly to Player body.");
            }
        }
    }

    // 2. Our global Unity component running on the character
    public class ScannerKeyHandler : MonoBehaviour
    {
        private readonly List<GameObject> _activeMarkers = new List<GameObject>();

        private void Update()
        {
            if (!Initializer.Config.LocatorSupportPatch) return;

            // Check that the player is fully loaded and under control
            if (Player.main == null || !Player.main.isActiveAndEnabled) return;

            // UI BLOCK SHIELD:
            // If the PDA is open (isOpen) OR the game is paused (IngameMenu.main.IsOpen()) —
            // we immediately exit the method, completely blocking hotkey presses!
            if (Player.main.GetPDA() != null && Player.main.GetPDA().isOpen) return;
            if (IngameMenu.main != null && IngameMenu.main.focused) return;

            if (Input.GetKeyDown(KeyCode.KeypadMultiply))
            {
                ExecuteFragmentSearch();
            }
            else if (Input.GetKeyDown(KeyCode.KeypadDivide))
            {
                switch (Initializer.Config.CurrentScannerMode)
                {
                    case ScannerMode.ScannerMode0:
                        Initializer.Config.CurrentScannerMode = ScannerMode.ScannerMode1;
                        break;
                    case ScannerMode.ScannerMode1:
                        Initializer.Config.CurrentScannerMode = ScannerMode.ScannerMode2;
                        break;
                    case ScannerMode.ScannerMode2:
                        Initializer.Config.CurrentScannerMode = ScannerMode.ScannerMode0;
                        break;
                    default:
                        break;
                }

                HudMessageTools.ClearHudMessages();

                if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode0)
                {
                    ErrorMessage.AddMessage(Lang.Get("Locator.Msg.ShowStatistics"));
                }
                else if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode1)
                {
                    ErrorMessage.AddMessage(Lang.Get("Locator.Msg.ShowAdvancedStatistics"));
                }
                else
                {
                    ErrorMessage.AddMessage(Lang.Get("Locator.Msg.Show_3D_Markers"));
                }

                MarkerManager.ClearOldMarkers();
                Initializer.Config.Save();
            }
            else if (Input.GetKeyDown(KeyCode.KeypadMinus))
            {
                MarkerManager.ClearOldMarkers();
                HudMessageTools.ClearHudMessages();
                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.All_3D_Markers_Hidden"));
            }

            // Continuously track the player's proximity to markers for auto-removal
            CheckProximityToMarkers();
        }

        private void OnDestroy()
        {
            // Just in case, clear RAM on game exit
            MarkerManager.ClearOldMarkers();
        }

        private void CheckProximityToMarkers()
        {
            if (Player.main == null || _activeMarkers.Count == 0) return;

            Vector3 playerPos = Player.main.transform.position;

            for (int i = _activeMarkers.Count - 1; i >= 0; i--)
            {
                GameObject marker = _activeMarkers[i];
                if (marker == null)
                {
                    _activeMarkers.RemoveAt(i);
                    continue;
                }

                //// If the player (or player inside a Seamoth) got closer than 4 meters to the marker, remove it
                //if (Vector3.Distance(playerPos, marker.transform.position) < 4f)
                //{
                //    Destroy(marker);
                //    _activeMarkers.RemoveAt(i);
                //    ErrorMessage.AddMessage("[GPS] Fragment reached, marker removed.");
                //}
            }
        }

        // For testing in sea to sea:
        // data card and magnetite deposit after cave exit: warp -595 -302 -188
        // databox: warp 700 -349 1188
        // fragments: warp 690 -348 1200 and warp -538.3 -248.0 -90.5
        // Purple Tablet blueprint: warp 384 20 1087
        // Geyser Particulate Filter (on the ceiling): warp 701 -176.4 570.5
        // Many crashfish + nanolathing drones: warp 0.7 -82.8 236.9
        // Reefback Leviathan: warp -433.8 -35.9 -471.7
        // Magnetite deposit: warp -691.8 -260.4 -115.9
        // Water current and explosive fish: warp -44.0 -25.4 -21.5

        private void ExecuteFragmentSearch()
        {
            MarkerManager.ClearOldMarkers();
            HudMessageTools.ClearHudMessages();
            HashSet<string> uniqueNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int foundCount = 0;
            bool searchUnknown = Initializer.Config.LastSelectedSearchType == Lang.Get("Locator.Cfg.LocatorSearchTypeUnexplored");
            bool searchUnknownPlus = Initializer.Config.LastSelectedSearchType == Lang.Get("Locator.Cfg.LocatorSearchTypeUnexploredPlus");
            bool searchCreature = Initializer.Config.LastSelectedSearchType.StartsWith($"{Lang.Get("Locator.Cfg.LocatorSearchTypeCreature")}:");

            if (searchUnknown)
            {
                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.SearchingUnexplored"));
            }
            else if (searchUnknownPlus)
            {
                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.SearchingUnexploredPlus"));
            }
            else
            {
                ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.SearchingByTarget"), Initializer.Config.LastSelectedSearchType));
            }

            if (Player.main == null) return;
            Vector3 playerPos = Player.main.transform.position;

            var allPrefabs = UnityEngine.Object.FindObjectsOfType<PrefabIdentifier>();
            HashSet<GameObject> checkedTargets = new HashSet<GameObject>();

            string _typeCreature = Lang.Get("Locator.Cfg.LocatorSearchTypeCreature");
            string _typeResource = Lang.Get("Locator.Cfg.LocatorSearchTypeResource");
            string _typeFragment = Lang.Get("Locator.Cfg.LocatorSearchTypeFragment");
            string _typeEnvironment = Lang.Get("Locator.Cfg.LocatorSearchTypeEnvironment");
            string _typeTech = Lang.Get("Locator.Cfg.LocatorSearchTypeTech");
            string _typeDataChit = Lang.Get("Locator.Cfg.LocatorSearchTypeDataChit");
            string _typePDA = Lang.Get("Locator.Cfg.LocatorSearchTypePDA");
            string _typeDataBox = Lang.Get("Locator.Cfg.LocatorSearchTypeDataBox");

            foreach (var prefabInfo in allPrefabs)
            {
                if (prefabInfo == null || prefabInfo.gameObject == null || string.IsNullOrEmpty(prefabInfo.ClassId) || prefabInfo.transform == null) continue;

                //if (Vector3.Distance(prefabInfo.transform.position, Vector3.zero) < 15.0f) continue;
                if (Initializer.Config.LocatorSearchRadius >= 0 && Vector3.Distance(playerPos, prefabInfo.transform.position) > Initializer.Config.LocatorSearchRadius) continue;

                checkedTargets.Add(prefabInfo.gameObject);

                if (Player.main != null && prefabInfo.transform.IsChildOf(Player.main.transform))
                {
                    continue; // Skip hand scanner and anything in pockets
                }

                //// debug
                //MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"pn: {prefabInfo.name}");
                //continue;

                StoryHandTarget pdaTarget = null;
                Pickupable pickupable = null;
                TechType techType = TechType.None;
                Component targetComponent = null;
                FieldInfo techTypeField = null;
                Component techTag = null;
                BlueprintHandTarget databox = null;
                TechTag ttag = null;
                FieldInfo techTag_type_fi = null;
                string type = "";

                string cleanName = "";
                bool type_only_in_all = false;

                if (techType == TechType.None)
                {
                    pdaTarget = prefabInfo.GetComponent<StoryHandTarget>();

                    if (pdaTarget != null)
                    {
                        // 1. Get the unique string key of the PDA entry (e.g., "Degasi_Base1_Log")
                        string goalKey = pdaTarget.goal.key;

                        // 2. Get the PDA coordinates in the world
                        Vector3 pos = prefabInfo.transform.position;

                        // 3. Check if the player has already picked up this entry before
                        // In Subnautica, the story goal history is stored in StoryGoalManager
                        bool isAlreadyPickedUp = Story.StoryGoalManager.main.IsGoalComplete(goalKey);

                        if (!isAlreadyPickedUp && (searchUnknownPlus || searchUnknown))
                        {
                            type = _typePDA;
                            cleanName = goalKey;

                            foundCount++;
                            if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode0)
                            {
                                ErrorMessage.AddMessage($"[GPS] {type}: {cleanName} ({Mathf.RoundToInt(Vector3.Distance(playerPos, prefabInfo.transform.position))}{Lang.Get("Locator.Msg.MeterSygn")})");
                            }
                            else if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode1)
                            {
                                ErrorMessage.AddMessage($"[GPS] {type}: {cleanName} {prefabInfo.transform.position.ToString()} ({Mathf.RoundToInt(Vector3.Distance(playerPos, prefabInfo.transform.position))}{Lang.Get("Locator.Msg.MeterSygn")}))");
                            }
                            else
                            {
                                MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"{cleanName} ({type})");
                            }
                        }

#if DEBUG
                        {
                            ErrorMessage.AddMessage($"[GPS-D] PDA: pFn:{prefabInfo.name}");
                            Debug.LogWarning($"[GPS-D] PDA: pFn:{prefabInfo.name}");
                            MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"PDA: pFn:{prefabInfo.name}");
                        }
#endif

                        continue;
                    }
                }

                if (techType == TechType.None)
                {
                    pickupable = prefabInfo.GetComponent<Pickupable>();
                    if (pickupable != null)
                    {
                        techType = pickupable.GetTechType();
                        if (techType != TechType.None)
                        {
                            type = _typeResource;
                            type_only_in_all = true;
                        }
                    }
                }

                if (techType == TechType.None)
                {
                    databox = prefabInfo.GetComponent<BlueprintHandTarget>();
                    if (databox != null)
                    {
                        techType = databox.unlockTechType;
                        if (techType != TechType.None)
                        {
                            type = _typeDataBox;
                        }
                    }
                }

                if (techType == TechType.None)
                {
                    targetComponent = prefabInfo.GetComponent("BlueprintHandTarget");

                    if (targetComponent == null)
                    {
                        targetComponent = prefabInfo.GetComponent("TechFragment");
                    }
                    if (targetComponent == null)
                    {
                        targetComponent = prefabInfo.GetComponent("Fragment");
                    }
                    if (targetComponent == null)
                    {
                        targetComponent = prefabInfo.GetComponent("LiveMixin");
                        if (targetComponent != null)
                        {
                            type = _typeResource; // alternative: "Harvestable"
                            type_only_in_all = true;
                        }
                    }
                    if (targetComponent == null)
                    {
                        targetComponent = prefabInfo.GetComponent("ResourceTracker");
                        if (targetComponent != null)
                        {
                            type = _typeEnvironment; // alternative: World Object
                            type_only_in_all = true;
                        }
                    }

                    if (targetComponent != null)
                    {
                        techType = CraftData.GetTechType(prefabInfo.gameObject);

                        if (techType == TechType.None)
                        {
                            GameObject go = prefabInfo.gameObject;

                            techTag = go.GetComponent("TechTag") ?? go.GetComponent("tech");
                            if (techTag != null)
                            {
                                techTag_type_fi = techTag.GetType().GetField("type", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                                if (techTag_type_fi != null)
                                {
                                    techType = (TechType)techTag_type_fi.GetValue(techTag);
                                }
                            }
                        }

                        if (techType == TechType.None && targetComponent != null)
                        {
                            techTypeField = targetComponent.GetType().GetField("techType", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic)
                                                ?? targetComponent.GetType().GetField("tech", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);

                            if (techTypeField != null)
                            {
                                techType = (TechType)techTypeField.GetValue(targetComponent);
                            }
                        }
                    }

                    if (techType == TechType.None)
                    {
                        type = "";
                        type_only_in_all = false;
                    }
                }

                ttag = prefabInfo.GetComponent<TechTag>();

                if (techType == TechType.None)
                {
                    if (ttag != null)
                    {
                        techType = ttag.type;

                        if (techType != TechType.None)
                        {
                            type = _typeTech;
                        }
                    }
                }

#if DEBUG
                {
                    string all_components = string.Join(", ", GetAllComponentNames(prefabInfo));

                    ErrorMessage.AddMessage($"[GPS-D] pFn:{prefabInfo.name} techType:{techType} type:{type} all_components: {all_components}");
                    Debug.LogWarning($"[GPS-D] pFn:{prefabInfo.name} techType:{techType} type:{type} all_components: {all_components}");

                    MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"TechType.None: pFn:{prefabInfo.name}" +
                        $" DB:{databox != null}" +
                        $" DBUTT:{databox != null && databox.unlockTechType != TechType.None}" +
                        $" TC:{targetComponent != null}" +
                        $" TTF:{techTypeField != null}" +
                        $" TT:{techTag != null}" +
                        $" TF:{techTag_type_fi != null}");
                    continue;
                }
#endif

                if (techType == TechType.None)
                {
                    continue;
                }

                string techTypeName = techType.ToString();

                targetComponent = prefabInfo.GetComponent("CreatureDeath") ??
                                  prefabInfo.GetComponent("CreatureUtils");

                if (targetComponent != null)
                {
                    type = _typeCreature;
                    type_only_in_all = true;
                }

                if (techTypeName.ToLower().Contains("fragment"))
                {
                    type = _typeFragment;
                    type_only_in_all = false;
                }
                else if (techTypeName.ToLower().Contains("datachit") || techTypeName.ToLower().Contains("datacard"))
                {
                    type = _typeDataChit;
                    type_only_in_all = false;
                }

                if (type == _typeResource)
                {
                    if (ttag != null)
                    {
                        type = _typeTech;
                    }
                    else
                    {
                        if (IsPlayerCreatedOrEquipable(techType))
                        {
                            type = _typeTech;
                        }
                    }
                }

#if DEBUG
                if (string.IsNullOrEmpty(type))
                {
                    string all_components = string.Join(", ", GetAllComponentNames(prefabInfo));

                    ErrorMessage.AddMessage($"[GPS] DG: pFn:{prefabInfo.name} all_components: {all_components}");
                    Debug.LogWarning($"[GPS] DG: pFn:{prefabInfo.name} all_components: {all_components}");

                    MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"DG: pFn:{prefabInfo.name}" +
                        (targetComponent != null ? " TC_OK" : " TC_NULL") +
                        (techTypeField != null ? " TTF_OK" : " TTF_NULL") +
                        (techTag != null ? " TT_OK" : " TT_NULL") +
                        (techTag_type_fi != null ? " TF_OK" : " TF_NULL"));
                }
#endif

                if (!string.IsNullOrEmpty(type))
                {
                    TechType blueprintTechType = techType;
                    bool isAlreadyKnown = IsAlreadyKnownTechType(prefabInfo.gameObject, ref techType, ref blueprintTechType);

                    cleanName = Lang.Get(techType.AsString());

                    if (string.IsNullOrEmpty(cleanName) || cleanName.ToLower() == "none" || cleanName.ToLower() == "fragment")
                    {
                        cleanName = blueprintTechType.ToString();
                    }

                    if (string.IsNullOrEmpty(cleanName) || cleanName.ToLower() == "none" || cleanName.ToLower() == "fragment")
                    {
                        cleanName = techType.ToString();
                    }

                    if (string.IsNullOrEmpty(cleanName) || cleanName.ToLower() == "none" || cleanName.ToLower() == "fragment")
                    {
                        cleanName = prefabInfo.name;

                        // Format the name: remove junk technical prefixes
                        cleanName = cleanName.Replace("Fragment", "")
                                                .Replace("fragment", "")
                                                .Replace("Фрагмент", "")
                                                .Replace("фрагмент", "")
                                                .Replace("_", " ")
                                                .Trim();

                        // Capitalize the first letter for aesthetics
                        if (!string.IsNullOrEmpty(cleanName))
                        {
                            cleanName = char.ToUpper(cleanName[0]) + cleanName.Substring(1);
                        }
                    }

                    if (type == _typeResource || type == _typeFragment || type == _typeEnvironment || type == _typeCreature || type == _typeTech)
                    {
                        uniqueNames.Add($"{type}: {cleanName}");
                    }

#if DEBUG
                    {
                        string all_components = string.Join(", ", GetAllComponentNames(prefabInfo));

                        ErrorMessage.AddMessage($"[GPS-D] pFn:{prefabInfo.name} techType:{techType} type:{type} type_only_in_all:{type_only_in_all} isAlreadyKnown:{isAlreadyKnown} all_components: {all_components}");
                        Debug.LogWarning($"[GPS-D] pFn:{prefabInfo.name} techType:{techType} type:{type} type_only_in_all:{type_only_in_all} isAlreadyKnown:{isAlreadyKnown} all_components: {all_components}");

                        MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"TechType.None: pFn:{prefabInfo.name}" +
                            $" DB:{databox != null}" +
                            $" DBUTT:{databox != null && databox.unlockTechType != TechType.None}" +
                            $" TC:{targetComponent != null}" +
                            $" TTF:{techTypeField != null}" +
                            $" TT:{techTag != null}" +
                            $" TF:{techTag_type_fi != null}");
                        continue;
                    }
#endif

                    if ((!isAlreadyKnown && (searchUnknownPlus || (searchUnknown && !type_only_in_all))) ||
                        (Initializer.Config.LastSelectedSearchType == $"{type}: {cleanName}"))
                    {
                        foundCount++;

                        if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode0)
                        {
                            ErrorMessage.AddMessage($"[GPS] {type}: {cleanName} ({Mathf.RoundToInt(Vector3.Distance(playerPos, prefabInfo.transform.position))}{Lang.Get("Locator.Msg.MeterSygn")}))");
                        }
                        else if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode1)
                        {
                            ErrorMessage.AddMessage($"[GPS] {type}: {cleanName} {prefabInfo.transform.position.ToString()} ({Mathf.RoundToInt(Vector3.Distance(playerPos, prefabInfo.transform.position))}{Lang.Get("Locator.Msg.MeterSygn")}))");
                        }
                        else
                        {
                            MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"{cleanName} ({type})"); //  se: {scanEntry != null} sbp: {scanEntry?.blueprint != null} tt:{techType} bptt:{blueprintTechType}
                        }
                    }
                    //else if (debug)
                    //{
                    //    MarkerManager.CreateTemporaryMarker(prefabInfo.gameObject, $"isAlreadyKnown: pFn:{prefabInfo.name}");
                    //}
                }
            }

            if (searchUnknownPlus || searchCreature)
            {
                Creature[] allCreatures = UnityEngine.Object.FindObjectsOfType<Creature>();
                foreach (var creature in allCreatures)
                {
                    // ErrorMessage.AddMessage($"[GPS] Found Creatures: {allCreatures.Length}");

                    //if (Vector3.Distance(creature.transform.position, Vector3.zero) < 15.0f) continue;
                    if (Initializer.Config.LocatorSearchRadius >= 0 && Vector3.Distance(playerPos, creature.gameObject.transform.position) > Initializer.Config.LocatorSearchRadius) continue;

                    if (!checkedTargets.Contains(creature.gameObject))
                    {
#if DEBUG
                        {
                            ErrorMessage.AddMessage($"[GPS-D] Creature: TT: {CraftData.GetTechType(creature.gameObject)} KN: {KnownTech.Contains(CraftData.GetTechType(creature.gameObject))}");
                            Debug.LogWarning($"[GPS-D] Creature: TT: {CraftData.GetTechType(creature.gameObject)} KN: {KnownTech.Contains(CraftData.GetTechType(creature.gameObject))}");
                            MarkerManager.CreateTemporaryMarker(creature.gameObject, $"TT: {CraftData.GetTechType(creature.gameObject)} KN: {KnownTech.Contains(CraftData.GetTechType(creature.gameObject))}");
                        }
#endif

                        TechType techType = CraftData.GetTechType(creature.gameObject);
                        string type = _typeCreature;
                        string cleanName = "";

                        TechType blueprintTechType = techType;
                        bool isAlreadyKnown = IsAlreadyKnownTechType(creature.gameObject, ref techType, ref blueprintTechType);

                        cleanName = Lang.Get(techType.AsString());

                        if (string.IsNullOrEmpty(cleanName) || cleanName.ToLower() == "none")
                        {
                            cleanName = blueprintTechType.ToString();
                        }

                        if (string.IsNullOrEmpty(cleanName) || cleanName.ToLower() == "none")
                        {
                            cleanName = techType.ToString();
                        }

                        uniqueNames.Add($"{type}: {cleanName}");

                        if (!isAlreadyKnown || searchCreature)
                        {
                            if (searchCreature)
                            {
                                if (Initializer.Config.LastSelectedSearchType != $"{type}: {cleanName}")
                                {
                                    continue;
                                }
                            }

                            foundCount++;

                            if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode0)
                            {
                                ErrorMessage.AddMessage($"[GPS] {type}: {cleanName} ({Mathf.RoundToInt(Vector3.Distance(playerPos, creature.gameObject.transform.position))}{Lang.Get("Locator.Msg.MeterSygn")}))");
                            }
                            else if (Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode1)
                            {
                                ErrorMessage.AddMessage($"[GPS] {type}: {cleanName} {creature.gameObject.transform.position.ToString()} ({Mathf.RoundToInt(Vector3.Distance(playerPos, creature.gameObject.transform.position))}{Lang.Get("Locator.Msg.MeterSygn")}))");
                            }
                            else
                            {
                                MarkerManager.CreateTemporaryMarker(creature.gameObject, $"{cleanName} ({type})");
                            }
                        }
                    }
                }
            }

            if (uGUI_PDA_OpenTab_Patch.UiController != null)
            {
                uGUI_PDA_OpenTab_Patch.UiController.RefreshFoundTargets(uniqueNames);
            }

            ErrorMessage.AddMessage(Lang.Get("Locator.Msg.SearchFinished") + ". " +
                ((Initializer.Config.CurrentScannerMode == ScannerMode.ScannerMode2) ? Lang.Get("Locator.Msg.SearchFinishedAdd1") : Lang.Get("Locator.Msg.SearchFinishedAdd2")) +
                $": {foundCount}");
        }

        public static bool IsPlayerCreatedOrEquipable(TechType techType)
        {
            if (techType == TechType.None) return false;

            // ====================================================================
            // CHECK 1: EQUIPMENT (Compass, Fins, Armor, Modules)
            // This method natively exists in your CraftData dump!
            // ====================================================================
            EquipmentType equipType = CraftData.GetEquipmentType(techType);

            // If the equipment type is NOT None — this is 100% a player-made gear item
            if (equipType != EquipmentType.None)
            {
                return true;
            }

            // ====================================================================
            // CHECK 2: HAND TOOLS (Knife, Flashlight, Fabricator)
            // The GetQuickSlotType method natively exists in your CraftData dump!
            // ====================================================================
            QuickSlotType slotType = CraftData.GetQuickSlotType(techType);

            // If the item can be selected in a quick slot (Selectable) or is instant-use (Instant) —
            // this is a native human tool, not a wild boulder.
            if (slotType == QuickSlotType.Selectable || slotType == QuickSlotType.Instant)
            {
                return true;
            }

            // If all checks returned None/Passive — it's a natural resource (Quartz, Salt, Titanium)
            return false;
        }

        public static bool IsAlreadyKnownTechType(GameObject go, ref TechType techType, ref TechType blueprintTechType)
        {
            if (go == null) return true;

            // Check A: Has the object been studied via the scanner system
            bool isScannedComplete = PDAScanner.ContainsCompleteEntry(techType);

            // Check B: Is the blueprint known in the fabricator
            bool isBlueprintKnown = false;

            // Check C: Check unlocked articles in the PDA Encyclopedia
            bool isEncyclopediaUnlocked = false;

            // Request official game scanner data for this object type
            PDAScanner.EntryData scanEntry = PDAScanner.GetEntryData(techType);

            if (scanEntry != null)
            {
                if (scanEntry.blueprint != TechType.None)
                {
                    blueprintTechType = scanEntry.blueprint;
                }

                // Fix for Water Current and anomalies:
                if (scanEntry.blueprint != TechType.None && scanEntry.blueprint != techType)
                {
                    isBlueprintKnown = KnownTech.Contains(scanEntry.blueprint) || KnownTech.Contains(techType);
                }
                else
                {
                    isBlueprintKnown = false;
                }

                // Check the text key of the article in the PDA encyclopedia
                if (scanEntry.key != TechType.None)
                {
                    isEncyclopediaUnlocked = PDAEncyclopedia.ContainsEntry(scanEntry.key.ToString());
                }
            }
            else
            {
                // ====================================================================
                // BLIND SPOT FILTER (scanEntry == null): SEPARATE QUARTZ FROM BOXES
                // ====================================================================

                // 1. Check if the object is a Data Box (may have BlueprintHandTarget)
                // or a PDA/Story tablet (StoryHandTarget)
                bool isBlueprintBox = go.GetComponent("BlueprintHandTarget") != null;
                bool isPdaStory = go.GetComponent("StoryHandTarget") != null;

                if (isBlueprintBox || isPdaStory)
                {
                    // This is a legitimate hidden blueprint/PDA! Check if the player has already unlocked it
                    isBlueprintKnown = KnownTech.Contains(techType);
                }
                else
                {
                    // The object has no Box or PDA components, and has no scanner entry.
                    // So it's a regular background world resource (Quartz, Salt, Metal Scrap).
                    // For the game system, it is automatically considered ALREADY KNOWN!
                    isBlueprintKnown = true;
                }
            }

            // FINAL VERDICT: Is it studied?
            bool isAlreadyKnown = isScannedComplete || isBlueprintKnown || isEncyclopediaUnlocked;

#if DEBUG
            if (isAlreadyKnown)
            {
                ErrorMessage.AddMessage($"[GPS-D] IsAlreadyKnownTechType: TT:{techType} iSC:{isScannedComplete} iBK:{isBlueprintKnown} iEU:{isEncyclopediaUnlocked} sE:{scanEntry != null} sEB:{scanEntry != null && scanEntry.blueprint != TechType.None}");
                Debug.LogWarning($"[GPS-D] IsAlreadyKnownTechType: TT:{techType} iSC:{isScannedComplete} iBK:{isBlueprintKnown} iEU:{isEncyclopediaUnlocked} sE:{scanEntry != null} sEB:{scanEntry != null && scanEntry.blueprint != TechType.None}");
                MarkerManager.CreateTemporaryMarker(go, $"IsAlreadyKnownTechType: TT:{techType}");
            }
#endif

            return isAlreadyKnown;
        }

        public static List<string> GetAllComponentNames(PrefabIdentifier prefabId)
        {
            List<string> names = new List<string>();
            if (prefabId == null || prefabId.gameObject == null) return names;

            // 1. Collect absolutely all components attached to this GameObject into an array
            Component[] allComponents = prefabId.gameObject.GetComponents<Component>();

            foreach (Component comp in allComponents)
            {
                // Guard against destroyed (Missing) components
                if (comp != null)
                {
                    // GetType().Name returns the exact C# class name (e.g., "LargeWorldEntity", "Pickupable")
                    string className = comp.GetType().Name;

                    if (!names.Contains(className))
                    {
                        names.Add(className);
                    }
                }
            }
            return names;
        }
    }

    public static class MarkerManager
    {
        private static readonly HashSet<GameObject> _activeMarkers = new HashSet<GameObject>();

        public static void CreateTemporaryMarker(GameObject target, string label)
        {
            if (target == null) return;

            // ====================================================================
            // Reefback Leviathan BUG FIX: Complete abandonment of SetParent!
            // The marker is created free in world coordinates. The Reefback Leviathan's
            // platform hierarchy will never be able to pull this text toward the player's screen.
            // ====================================================================
            GameObject markerObj = new GameObject("GPS_UnityMarker");
            markerObj.hideFlags = HideFlags.DontSave;

            // Set initial position in world coordinates, raised 0.5m above the target
            markerObj.transform.position = target.transform.position + new Vector3(0f, 0.5f, 0f);

            // Add a Unity 3D Text component
            TextMesh textMesh = markerObj.AddComponent<TextMesh>();
            textMesh.text = $"• {label} •\n[ 0{Lang.Get("Locator.Msg.MeterSygn")} ]";
            textMesh.fontSize = 24;
            textMesh.characterSize = 0.2f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = new Color(1f, 0.57f, 0f, 1f);

            // Attach our tracking controller to the object
            VisualMarkerController controller = markerObj.AddComponent<VisualMarkerController>();

            // Pass a direct reference to the target — the controller will move the text after it in world space!
            controller.SetTarget(target);

            _activeMarkers.Add(markerObj);
        }

        public static void ClearOldMarkers()
        {
            try
            {
                foreach (var marker in _activeMarkers)
                {
                    if (marker != null)
                    {
                        // Since there are no parents anymore, just cleanly purge from RAM
                        UnityEngine.Object.DestroyImmediate(marker);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[GPS-MARKER] Error during markers cleanup: " + ex.Message);
            }
            finally
            {
                _activeMarkers.Clear();
            }
        }
    }

    // ====================================================================
    // UPDATED CONTROLLER WITH WORLD-SPACE TRACKING SUPPORT
    // ====================================================================
    public class VisualMarkerController : MonoBehaviour
    {
        private TextMesh _textMesh;
        private string _baseText;
        private GameObject _targetObject;

        public void SetTarget(GameObject target)
        {
            _targetObject = target;
        }

        private void Awake()
        {
            _textMesh = GetComponent<TextMesh>();
            if (_textMesh != null && _textMesh.text.Contains("\n"))
            {
                _baseText = _textMesh.text.Split('\n')[0];
            }
        }

        // Use LateUpdate instead of Update. It fires strictly AFTER
        // the Reefback Leviathan has completed its physical movement in the frame. This eliminates text jitter.
        private void LateUpdate()
        {
            // Self-destruct if the target is gone, eaten, or despawned
            if (_targetObject == null || Player.main == null || _textMesh == null)
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
                return;
            }

            // WORLD TRACKING: Every millisecond, move the marker strictly behind the target,
            // maintaining a constant world offset of 0.5 meters above its head/center!
            Vector3 targetGlobalPos = _targetObject.transform.position;
            transform.position = targetGlobalPos + new Vector3(0f, 0.5f, 0f);

            // Calculate the distance from the player to the target's world coordinates
            Vector3 playerPos = Player.main.transform.position;
            float distance = Vector3.Distance(playerPos, targetGlobalPos);

            // BILLBOARD EFFECT: Rotate text toward the camera
            if (MainCamera.camera != null)
            {
                transform.LookAt(transform.position + MainCamera.camera.transform.rotation * Vector3.forward,
                                 MainCamera.camera.transform.rotation * Vector3.up);
            }

            // Update the meters display
            _textMesh.text = $"{_baseText}\n[ {Mathf.RoundToInt(distance)}{Lang.Get("Locator.Msg.MeterSygn")} ]";

            // Scale the text size based on distance
            float scaleFactor = Mathf.Clamp(distance * 0.05f, 0.5f, 3.0f);
            transform.localScale = new Vector3(scaleFactor, scaleFactor, scaleFactor);
        }
    }
}
