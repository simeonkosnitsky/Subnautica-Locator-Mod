using HarmonyLib;
using System.IO;
using UnityEngine;

namespace Locator
{
    [HarmonyPatch(typeof(ProtobufSerializer))]
    public static class Protobuf_Serialize_Spy_Patch
    {
        [HarmonyPatch("SerializeGameObject")]
        [HarmonyPrefix]
        public static void Prefix(Stream stream, UniqueIdentifier uid, bool storeParent)
        {
            if (uid == null || uid.gameObject == null) return;

            string objName = uid.gameObject.name;

            // Sniper-style interception at save time: ONLY our 4 problematic object types
            if (objName.Contains("mushroomVaseStrand") ||
                objName.Contains("SingleWallShelf") ||
                objName.Contains("HoloControl_MoonPoolRotate") ||
                objName.Contains("uGUI_BuilderMenu"))
            {
                // Extract the true world coordinates of the object BEFORE the game writes them to disk
                Vector3 currentSavePos = uid.gameObject.transform.position;

                // Check the active-in-hierarchy flag
                bool isActive = uid.gameObject.activeInHierarchy;

                // Recursively collect the full parent chain to understand which base or module the shelf is attached to
                string hierarchyPath = $"{uid.gameObject.name} {uid.gameObject.transform.position}";
                Transform currentParent = uid.gameObject.transform.parent;
                while (currentParent != null)
                {
                    hierarchyPath = $"{currentParent.gameObject.name} {currentParent.gameObject.transform.position} -> {hierarchyPath}";
                    currentParent = currentParent.parent;
                }

                // ====================================================================
                // LOG OUTPUT (The Moment of Truth during Saving):
                // This log will show in what state the object goes to the hard drive!
                // ====================================================================
                Debug.LogWarning($"[GPS-SERIALIZE-SPY] ==========================================\n" +
                                 $"[GPS-SERIALIZE-SPY] OBJECT GOING INTO SAVE FILE!\n" +
                                 $"Name: {objName} | GUID: {uid.Id}\n" +
                                 $"Position AT SAVE: {currentSavePos}\n" +
                                 $"Active in scene: {isActive}\n" +
                                 $"Full owner hierarchy: {hierarchyPath}\n" +
                                 $"==========================================================");
            }
        }
    }
}
