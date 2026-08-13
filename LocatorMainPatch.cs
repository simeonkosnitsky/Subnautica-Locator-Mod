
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

    // Поддержка Локатора
    [HarmonyPatch(typeof(Player))]
    [HarmonyPatch(nameof(Player.Awake))]
    public static class LocatorSupportPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Player __instance)
        {
            if (__instance == null) return;

            // Вешаем наш GPS-контроллер прямо на персонажа игрока
            if (__instance.gameObject.GetComponent<ScannerKeyHandler>() == null)
            {
                __instance.gameObject.AddComponent<ScannerKeyHandler>();
                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.LocatorAdded"));
                Debug.LogWarning("[GPS] GPS attached directly to Player body.");
            }
        }
    }

    // 2. Наш глобальный Unity-компонент, работающий на персонаже
    public class ScannerKeyHandler : MonoBehaviour
    {
        private readonly List<GameObject> _activeMarkers = new List<GameObject>();

        private void Update()
        {
            if (!Initializer.Config.LocatorSupportPatch) return;

            // Проверяем, что игрок полностью загрузился и находится под контролем
            if (Player.main == null || !Player.main.isActiveAndEnabled) return;

            // БРОНЕБОЙНЫЙ ЩИТ ИНТЕРФЕЙСОВ:
            // Если открыт КПК (isOpen) ИЛИ игра поставлена на паузу (IngameMenu.main.IsOpen()) —
            // мы мгновенно выходим из метода, полностью блокируя нажатие хоткеев!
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

            // Постоянно отслеживаем приближение игрока к маркерам для их авто-удаления
            CheckProximityToMarkers();
        }

        private void OnDestroy()
        {
            // На всякий случай зачищаем оперативную память при выходе из игры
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

                //// Если игрок (или игрок внутри Мотылька) приблизился к маркеру ближе чем на 4 метра, удаляем его
                //if (Vector3.Distance(playerPos, marker.transform.position) < 4f)
                //{
                //    Destroy(marker);
                //    _activeMarkers.RemoveAt(i);
                //    ErrorMessage.AddMessage("[GPS] Фрагмент достигнут, маркер удален.");
                //}
            }
        }

        // Для проверки в sea to sea:
        // data card и месторождение магнетита по выходу из пещеры: warp -595 -302 -188
        // databox: warp 700 -349 1188
        // fragments: warp 690 -348 1200 и warp -538.3 -248.0 -90.5
        // Purple Tablet blueprint: warp 384 20 1087
        // Geyser Particulate Filter (сверху на потолке): warp 701 -176.4 570.5
        // Много рыб камикадзе + наналатитовые дроны: warp 0.7 -82.8 236.9
        // рифоспин: warp -433.8 -35.9 -471.7
        // Месторождение магнетит: warp -691.8 -260.4 -115.9
        // Watter current и взрывная рыба: warp -44.0 -25.4 -21.5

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
                    continue; // Пропускаем ручной сканер и всё, что в карманах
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
                        // 1. Получаем уникальный строковый ключ записи в КПК (например, "Degasi_Base1_Log")
                        string goalKey = pdaTarget.goal.key;

                        // 2. Получаем координаты КПК в мире
                        Vector3 pos = prefabInfo.transform.position;

                        // 3. Проверяем, подобрал ли уже игрок эту запись ранее
                        // В Subnautica история сюжетных ключей хранится в StoryGoalManager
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
                            type = _typeResource; // альтернатива: "Срезаемое"
                            type_only_in_all = true;
                        }
                    }
                    if (targetComponent == null)
                    {
                        targetComponent = prefabInfo.GetComponent("ResourceTracker");
                        if (targetComponent != null)
                        {
                            type = _typeEnvironment; // альтернатива: Объект мира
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

                        // Форматируем имя: убираем мусорные технические приставки
                        cleanName = cleanName.Replace("Fragment", "")
                                                .Replace("fragment", "")
                                                .Replace("Фрагмент", "")
                                                .Replace("фрагмент", "")
                                                .Replace("_", " ")
                                                .Trim();

                        // Делаем первую букву заглавной для красоты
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
            // ПРОВЕРКА 1: ЭКИПИРОВКА (Компас, Ласты, Броня, Модули)
            // Метод нативно присутствует в вашем дампе CraftData!
            // ====================================================================
            EquipmentType equipType = CraftData.GetEquipmentType(techType);

            // Если тип оборудования НЕ равен None — это 100% рукотворный предмет снаряжения
            if (equipType != EquipmentType.None)
            {
                return true;
            }

            // ====================================================================
            // ПРОВЕРКА 2: ИНСТРУМЕНТЫ В РУКАХ (Нож, Фонарик, Изготовитель)
            // Метод GetQuickSlotType нативно присутствует в вашем дампе CraftData!
            // ====================================================================
            QuickSlotType slotType = CraftData.GetQuickSlotType(techType);

            // Если предмет можно выбрать в быстрый слот (Selectable) или он заряжается (Instant) —
            // это нативный человеческий инструмент, а не дикий булыжник.
            if (slotType == QuickSlotType.Selectable || slotType == QuickSlotType.Instant)
            {
                return true;
            }

            // Если все проверки вернули None/Passive — перед нами природный ресурс (Кварц, Соль, Титан)
            return false;
        }

        public static bool IsAlreadyKnownTechType(GameObject go, ref TechType techType, ref TechType blueprintTechType)
        {
            if (go == null) return true;

            // Проверка А: Изучен ли объект через систему сканирования
            bool isScannedComplete = PDAScanner.ContainsCompleteEntry(techType);

            // Проверка Б: Известен ли чертеж в изготовителе
            bool isBlueprintKnown = false;

            // Проверка В: Проверка открытых статей в Энциклопедии КПК
            bool isEncyclopediaUnlocked = false;

            // Запрашиваем официальные данные сканера игры для этого типа объекта
            PDAScanner.EntryData scanEntry = PDAScanner.GetEntryData(techType);

            if (scanEntry != null)
            {
                if (scanEntry.blueprint != TechType.None)
                {
                    blueprintTechType = scanEntry.blueprint;
                }

                // Исправление для Water Current и аномалий:
                if (scanEntry.blueprint != TechType.None && scanEntry.blueprint != techType)
                {
                    isBlueprintKnown = KnownTech.Contains(scanEntry.blueprint) || KnownTech.Contains(techType);
                }
                else
                {
                    isBlueprintKnown = false;
                }

                // Проверяем текстовый ключ статьи в энциклопедии КПК
                if (scanEntry.key != TechType.None)
                {
                    isEncyclopediaUnlocked = PDAEncyclopedia.ContainsEntry(scanEntry.key.ToString());
                }
            }
            else
            {
                // ====================================================================
                // ФИЛЬТР ДЛЯ СЛЕПОЙ ЗОНЫ (scanEntry == null): ОТДЕЛЯЕМ КВАРЦ ОТ ЯЩИКОВ
                // ====================================================================

                // 1. Проверяем, является ли объект Ящиком с данными (может иметь BlueprintHandTarget)
                // или КПК/Сюжетным планшетом (StoryHandTarget)
                bool isBlueprintBox = go.GetComponent("BlueprintHandTarget") != null;
                bool isPdaStory = go.GetComponent("StoryHandTarget") != null;

                if (isBlueprintBox || isPdaStory)
                {
                    // Это легальный скрытый чертеж/КПК! Проверяем, открыл ли его уже игрок
                    isBlueprintKnown = KnownTech.Contains(techType);
                }
                else
                {
                    // На объекте нет компонентов Ящика или КПК, и у него нет записи в сканере.
                    // Значит, это обычный фоновый ресурс мира (Кварц, Соль, Металлолом).
                    // Для системы игры он автоматически считается ОРИГИНАЛЬНО ИЗВЕСТНЫМ!
                    isBlueprintKnown = true;
                }
            }

            // ИТОГОВЫЙ ВЕРДИКТ: Изучено ли?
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

            // 1. Складываем в массив абсолютно все компоненты, прикрепленные к этому GameObject
            Component[] allComponents = prefabId.gameObject.GetComponents<Component>();

            foreach (Component comp in allComponents)
            {
                // Защита от разрушенных (Missing) компонентов
                if (comp != null)
                {
                    // GetType().Name возвращает точное имя C# класса (например, "LargeWorldEntity", "Pickupable")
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
            // ИСПРАВЛЕНИЕ БАГА РИФОСПИНА: Полный отказ от SetParent!
            // Маркер создается свободным в мировых координатах. Игры с иерархией платформ
            // Рифоспина больше никогда не смогут притянуть этот текст к экрану игрока.
            // ====================================================================
            GameObject markerObj = new GameObject("GPS_UnityMarker");
            markerObj.hideFlags = HideFlags.DontSave;

            // Выставляем начальную позицию в мировых координатах, приподняв на 0.5м над целью
            markerObj.transform.position = target.transform.position + new Vector3(0f, 0.5f, 0f);

            // Добавляем компонент 3D-Текста Unity
            TextMesh textMesh = markerObj.AddComponent<TextMesh>();
            textMesh.text = $"• {label} •\n[ 0м ]";
            textMesh.fontSize = 24;
            textMesh.characterSize = 0.2f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = new Color(1f, 0.57f, 0f, 1f);

            // Вешаем на объект наш следящий контроллер
            VisualMarkerController controller = markerObj.AddComponent<VisualMarkerController>();

            // Передаем прямую ссылку на цель — контроллер сам будет двигать текст за ней в мировом пространстве!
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
                        // Так как родителей больше нет, просто чисто выжигаем из RAM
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
    // ОБНОВЛЕННЫЙ КОНТРОЛЛЕР С ПОДДЕРЖКОЙ МИРОВОГО СЛЕЖЕНИЯ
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

        // Используем LateUpdate вместо Update. Он срабатывает строго ПОСЛЕ того,
        // как Рифоспин совершил свое физическое движение в кадре. Это убирает тряску текста.
        private void LateUpdate()
        {
            // Самоликвидация, если цель пропала, съедена или деспавнилась
            if (_targetObject == null || Player.main == null || _textMesh == null)
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
                return;
            }

            // МИРОВОЕ СЛЕЖЕНИЕ: Каждую миллисекунду перемещаем маркер строго вслед за целью,
            // удерживая постоянное мировое смещение в 0.5 метра над её головой/центром!
            Vector3 targetGlobalPos = _targetObject.transform.position;
            transform.position = targetGlobalPos + new Vector3(0f, 0.5f, 0f);

            // Считаем дистанцию от игрока до мировых координат цели
            Vector3 playerPos = Player.main.transform.position;
            float distance = Vector3.Distance(playerPos, targetGlobalPos);

            // ЭФФЕКТ БИЛЛБОРДА: Поворачиваем текст к камере
            if (MainCamera.camera != null)
            {
                transform.LookAt(transform.position + MainCamera.camera.transform.rotation * Vector3.forward,
                                 MainCamera.camera.transform.rotation * Vector3.up);
            }

            // Обновляем метры
            _textMesh.text = $"{_baseText}\n[ {Mathf.RoundToInt(distance)}{Lang.Get("Locator.Msg.MeterSygn")} ]";

            // Масштабируем размер текста в зависимости от расстояния
            float scaleFactor = Mathf.Clamp(distance * 0.05f, 0.5f, 3.0f);
            transform.localScale = new Vector3(scaleFactor, scaleFactor, scaleFactor);
        }
    }
}
