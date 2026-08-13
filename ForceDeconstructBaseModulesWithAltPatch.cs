using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    //// Patch for dismantling the large aquarium
    [HarmonyPatch(typeof(BaseDeconstructable), "DeconstructionAllowed")]
    public static class ForceDeconstructBaseModulesWithAltPatch
    {
        public static string GetLocalizedName(BaseDeconstructable module)
        {
            if (module == null || module.gameObject == null)
                return "Structure";

            // 1. Try to extract TechType via the custom TechTag marker (SeaToSea method)
            TechType techType = TechType.None;
            TechTag techTag = module.GetComponent<TechTag>() ?? module.GetComponentInParent<TechTag>();

            if (techTag != null)
            {
                techType = techTag.type;
            }

            // 2. If TechTag is empty, try the game's standard CraftData method
            if (techType == TechType.None)
            {
                techType = CraftData.GetTechType(module.gameObject);
            }

            // 3. If the game knows the TechType, translate it via Subnautica's native localization manager
            if (techType != TechType.None)
            {
                // Language.main.Get() will automatically return the string in Russian or English
                // depending on which language is selected in your game settings!
                return Language.main.Get(techType);
            }

            // 4. Fallback: if this is a custom internal module without TechType,
            // try to get its decompiled Name property or the GameObject name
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

            // 1. The patch strictly reacts to the bottom tier of the large aquarium
            if (__instance.gameObject != null && __instance.gameObject.name == "BaseRoomWaterParkBottom(Clone)")
            {
                // 2. Check for held Alt key and active builder tool in hand
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                {
                    BuilderTool builderTool = Inventory.main.GetHeldTool() as BuilderTool;
                    if (builderTool != null && builderTool.isActiveAndEnabled)
                    {
                        // 3. If the game threw the 'None' error, initiate a pinpoint search for the target aquarium
                        if (!__result && !string.IsNullOrEmpty(reason) && reason.ToLower().Contains("none"))
                        {
                            GameObject currentGlass = __instance.gameObject;
                            Vector3 glassPosition = currentGlass.transform.position;
                            WaterPark targetWaterPark = null;

                            // Find the global collision monolith of our CURRENT base (excluding the rest of the world)
                            Base currentBase = currentGlass.GetComponentInParent<Base>();
                            if (currentBase == null)
                            {
                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.CurrentBaseReferenceNotFound"));
                                return;
                            }

                            // Collect ALL aquariums STRICTLY on this specific base for analysis
                            WaterPark[] allWaterParks = currentBase.gameObject.GetComponentsInChildren<WaterPark>(true);

                            // STEP 3.1. Find the exact aquarium match by physical coordinates (already proven that distance == 0)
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

                            // 4. LAUNCH OUR INTELLECTUAL SAFETY CHECKS
                            if (targetWaterPark != null)
                            {
                                ErrorMessage.AddMessage(Lang.Get("Locator.Msg.TargetAquariumFound"));

                                // ==========================================
                                // CHECK #1: FISH (Via private items)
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
                                // CHECK #2: SEEDLINGS / PLANTS / MUSHROOMS (From Planter decompilation)
                                // ==========================================
                                Planter targetPlanter = targetWaterPark.planter;
                                if (targetPlanter != null)
                                {
                                    // Extract the private PlantSlot[] arrays from the Planter class
                                    FieldInfo bigSlotsField = typeof(Planter).GetField("bigPlantSlots", BindingFlags.NonPublic | BindingFlags.Instance);
                                    FieldInfo smallSlotsField = typeof(Planter).GetField("smallPlantSlots", BindingFlags.NonPublic | BindingFlags.Instance);

                                    System.Array bigSlotsArray = bigSlotsField?.GetValue(targetPlanter) as System.Array;
                                    System.Array smallSlotsArray = smallSlotsField?.GetValue(targetPlanter) as System.Array;

                                    // Create a unified list of slots for convenient iteration
                                    List<object> allPlantSlots = new List<object>();
                                    if (bigSlotsArray != null) { foreach (var slot in bigSlotsArray) allPlantSlots.Add(slot); }
                                    if (smallSlotsArray != null) { foreach (var slot in smallSlotsArray) allPlantSlots.Add(slot); }

                                    foreach (var slot in allPlantSlots)
                                    {
                                        if (slot != null)
                                        {
                                            // From the inner PlantSlot class we extract the occupancy flag 'isOccupied'
                                            FieldInfo isOccupiedField = slot.GetType().GetField("isOccupied", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                            bool isSlotOccupied = (bool)(isOccupiedField?.GetValue(slot) ?? false);

                                            // If we find even one occupied slot (a mushroom or plant is growing) — HARD BLOCK!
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
                                // CHECK #3: STRICT FILTERING OF HATCHES AND CUSTOM TERMINALS (ACU)
                                // ==========================================================
                                bool structureFound = false;
                                string blockedStructureName = string.Empty;

                                if (currentGlass.transform.parent != null)
                                {
                                    Transform glassParent = currentGlass.transform.parent;

                                    // PART A: Catch the native aquarium hatches (BaseWaterParkHatch etc.)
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

                                    // PART B: Catch SeaToSea custom terminals (ACU Status Terminal, ACU Feeding System)
                                    if (!structureFound)
                                    {
                                        Constructable[] allConstructables = currentBase.gameObject.GetComponentsInChildren<Constructable>(true);
                                        foreach (var constr in allConstructables)
                                        {
                                            if (constr != null && constr.gameObject != currentGlass && constr.gameObject != targetWaterPark.gameObject)
                                            {
                                                // Catch any of SeaToSea terminals, feeders and panels by keywords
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

                                // If we find even one attached structure (hatch or ACU terminal) — PERMANENTLY BLOCK!
                                if (structureFound)
                                {
                                    __result = false;
                                    reason = $"{blockedStructureName} must be deconstructed first.";

                                    ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.FoundAttached_ACU_Structure"), blockedStructureName));
                                    return;
                                }

                                // D. IF ALL COORDINATE AND HIERARCHICAL CHECKS ARE CLEAN:
                                // Cleanly erase the 'None' error from the Sea to Sea mod and allow native framework dismantling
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
