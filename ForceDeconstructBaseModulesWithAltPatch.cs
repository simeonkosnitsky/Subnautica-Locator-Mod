using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    //// Патч разбора большого аквариума
    [HarmonyPatch(typeof(BaseDeconstructable), "DeconstructionAllowed")]
    public static class ForceDeconstructBaseModulesWithAltPatch
    {
        public static string GetLocalizedName(BaseDeconstructable module)
        {
            if (module == null || module.gameObject == null)
                return "Structure";

            // 1. Пытаемся вытащить TechType через кастомный маркер TechTag (метод Рейки)
            TechType techType = TechType.None;
            TechTag techTag = module.GetComponent<TechTag>() ?? module.GetComponentInParent<TechTag>();

            if (techTag != null)
            {
                techType = techTag.type;
            }

            // 2. Если TechTag пуст, пробуем стандартный метод CraftData игры
            if (techType == TechType.None)
            {
                techType = CraftData.GetTechType(module.gameObject);
            }

            // 3. Если игра знает TechType, переводим его через нативный менеджер локализации Subnautica
            if (techType != TechType.None)
            {
                // Language.main.Get() автоматически вернет строку на русском или английском
                // в зависимости от того, какой язык выбран у вас в настройках игры!
                return Language.main.Get(techType);
            }

            // 4. Резервный вариант: если это кастомный внутренний модуль без TechType,
            // пробуем взять его декомпилированное свойство Name или имя GameObject
            if (!string.IsNullOrEmpty(module.name))
            {
                return module.name.Replace("(Clone)", "");
            }

            return module.gameObject.name.Replace("(Clone)", "");
        }

        [HarmonyPostfix]
        public static void Postfix(BaseDeconstructable __instance, ref string reason, ref bool __result)
        {
            if (!Initializer.Config.ForceDeconstructBaseModulesWithAltPatch) return;

            // 1. Патч реагирует строго на нижний ярус большого аквариума
            if (__instance.gameObject != null && __instance.gameObject.name == "BaseRoomWaterParkBottom(Clone)")
            {
                // 2. Проверяем зажатый Alt и активный строитель в руках
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                {
                    BuilderTool builderTool = Inventory.main.GetHeldTool() as BuilderTool;
                    if (builderTool != null && builderTool.isActiveAndEnabled)
                    {
                        // 3. Если игра выкинула ошибку 'None', запускаем точечный поиск нужного аквариума
                        if (!__result && !string.IsNullOrEmpty(reason) && reason.ToLower().Contains("none"))
                        {
                            GameObject currentGlass = __instance.gameObject;
                            Vector3 glassPosition = currentGlass.transform.position;
                            WaterPark targetWaterPark = null;

                            // Ищем глобальный монолит коллизий именно нашей ТЕКУЩЕЙ базы (отсекаем весь остальной мир)
                            Base currentBase = currentGlass.GetComponentInParent<Base>();
                            if (currentBase == null)
                            {
                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.CurrentBaseReferenceNotFound"));
                                return;
                            }

                            // Собираем вообще все аквариумы СТРОГО на этой конкретной базе для анализа
                            WaterPark[] allWaterParks = currentBase.gameObject.GetComponentsInChildren<WaterPark>(true);

                            // ШАГ 3.1. Ищем точное совпадение аквариума по физическим координатам (уже доказано, что distance == 0)
                            foreach (var wp in allWaterParks)
                            {
                                if (wp != null)
                                {
                                    if (Vector3.Distance(wp.transform.position, glassPosition) < 0.1f)
                                    {
                                        targetWaterPark = wp;
                                        break;
                                    }
                                }
                            }

                            // 4. ЗАПУСКАЕМ НАШИ ИНТЕЛЛЕКТУАЛЬНЫЕ ПРОВЕРКИ БЕЗОПАСНОСТИ
                            if (targetWaterPark != null)
                            {
                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.TargetAquariumFound"));

                                // ==========================================
                                // ПРОВЕРКА №1: РЫБКИ (Через приватный items)
                                // ==========================================
                                FieldInfo itemsField = typeof(WaterPark).GetField("items", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
                                var itemsList = itemsField?.GetValue(targetWaterPark) as System.Collections.ICollection;

                                if (itemsList != null && itemsList.Count > 0)
                                {
                                    __result = false;
                                    reason = "Clear aquarium contents first! (Fish inside)";
                                    ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.AquariumFoundLivingCreatures"), itemsList.Count));
                                    return;
                                }

                                // ==========================================
                                // ПРОВЕРКА №2: САЖЕНЦЫ / РАСТЕНИЯ / ГРИБЫ (Из декомпиляции Planter)
                                // ==========================================
                                Planter targetPlanter = targetWaterPark.planter;
                                if (targetPlanter != null)
                                {
                                    // Извлекаем приватные массивы PlantSlot[] из класса Planter
                                    FieldInfo bigSlotsField = typeof(Planter).GetField("bigPlantSlots", BindingFlags.NonPublic | BindingFlags.Instance);
                                    FieldInfo smallSlotsField = typeof(Planter).GetField("smallPlantSlots", BindingFlags.NonPublic | BindingFlags.Instance);

                                    System.Array bigSlotsArray = bigSlotsField?.GetValue(targetPlanter) as System.Array;
                                    System.Array smallSlotsArray = smallSlotsField?.GetValue(targetPlanter) as System.Array;

                                    // Создаем объединенный список слотов для удобного перебора
                                    List<object> allPlantSlots = new List<object>();
                                    if (bigSlotsArray != null) { foreach (var slot in bigSlotsArray) allPlantSlots.Add(slot); }
                                    if (smallSlotsArray != null) { foreach (var slot in smallSlotsArray) allPlantSlots.Add(slot); }

                                    foreach (var slot in allPlantSlots)
                                    {
                                        if (slot != null)
                                        {
                                            // Из внутреннего класса PlantSlot вытаскиваем флаг занятости 'isOccupied'
                                            FieldInfo isOccupiedField = slot.GetType().GetField("isOccupied", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                            bool isSlotOccupied = (bool)(isOccupiedField?.GetValue(slot) ?? false);

                                            // Если нашли хоть один занятый слот (растет гриб или растение) — ЖЕСТКО БЛОКИРУЕМ!
                                            if (isSlotOccupied)
                                            {
                                                __result = false;
                                                reason = "Harvest plants before deconstruction.";
                                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.AquariumPlantsDetected"));
                                                return;
                                            }
                                        }
                                    }
                                }

                                // ==========================================================
                                // ПРОВЕРКА №3: СТРОГАЯ ФИЛЬТРАЦИЯ ЛЮКОВ И КАСТОМНЫХ ТЕРМИНАЛОВ (ACU)
                                // ==========================================================
                                bool structureFound = false;
                                string blockedStructureName = string.Empty;

                                if (currentGlass.transform.parent != null)
                                {
                                    Transform glassParent = currentGlass.transform.parent;

                                    // ЧАСТЬ А: Ловим нативные люки аквариума (BaseWaterParkHatch и т.д.)
                                    BaseDeconstructable[] allBaseModules = currentBase.gameObject.GetComponentsInChildren<BaseDeconstructable>(true);
                                    foreach (var module in allBaseModules)
                                    {
                                        if (module != null && module.gameObject != currentGlass && module.transform.parent == glassParent)
                                        {
                                            if (module.name.Contains("WaterPark") && !module.name.Contains("BaseRoomWaterParkTop"))
                                            {
                                                structureFound = true;
                                                blockedStructureName = GetLocalizedName(module);
                                                break;
                                            }
                                        }
                                    }

                                    // ЧАСТЬ Б: Ловим кастомные терминалы Рейки (ACU Status Terminal, ACU Feeding System)
                                    if (!structureFound)
                                    {
                                        Constructable[] allConstructables = currentBase.gameObject.GetComponentsInChildren<Constructable>(true);
                                        foreach (var constr in allConstructables)
                                        {
                                            if (constr != null && constr.gameObject != currentGlass && constr.gameObject != targetWaterPark.gameObject)
                                            {
                                                // Ловим любые терминалы, кормушки и панели Рейки по ключевым словам
                                                if (constr.gameObject.name.StartsWith("BaseACU"))
                                                {
                                                    structureFound = true;
                                                    blockedStructureName = Language.main.Get(constr.techType);
                                                    break;
                                                }
                                            }
                                        }
                                    }
                                }

                                // Если нашли хоть одну навесную структуру (люк или терминал ACU) — НАМЕРТВО БЛОКИРУЕМ!
                                if (structureFound)
                                {
                                    __result = false;
                                    reason = $"{blockedStructureName} must be deconstructed first.";

                                    ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.FoundAttached_ACU_Structure"), blockedStructureName));
                                    return;
                                }

                                // Г. ЕСЛИ ВСЕ КООРДИНАТНЫЕ И ИЕРАРХИЧЕСКИЕ ПРОВЕРКИ СТЕРИЛЬНЫ:
                                // Чисто стираем ошибку 'None' от мода Sea to Sea и разрешаем нативную разборку каркаса
                                __result = true;
                                reason = string.Empty;
                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.AquariumCheckPassed"));
                            }
                            else
                            {
                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.AquariumNotFound"));
                            }
                        }
                    }
                }
            }
        }
    }
}
