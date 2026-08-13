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

            // Снайперски ловим в момент сохранения ТОЛЬКО наши 4 проблемных типа объектов
            if (objName.Contains("mushroomVaseStrand") ||
                objName.Contains("SingleWallShelf") ||
                objName.Contains("HoloControl_MoonPoolRotate") ||
                objName.Contains("uGUI_BuilderMenu"))
            {
                // Извлекаем истинные мировые координаты объекта ПЕРЕД тем, как игра запишет их на диск
                Vector3 currentSavePos = uid.gameObject.transform.position;

                // Считаем флаг активности в иерархии сцены
                bool isActive = uid.gameObject.activeInHierarchy;

                // Рекурсивно собираем полную цепочку родителей, чтобы понять, к какой базе или моду привязана полка
                string hierarchyPath = $"{uid.gameObject.name} {uid.gameObject.transform.position}";
                Transform currentParent = uid.gameObject.transform.parent;
                while (currentParent != null)
                {
                    hierarchyPath = $"{currentParent.gameObject.name} {currentParent.gameObject.transform.position} -> {hierarchyPath}";
                    currentParent = currentParent.parent;
                }

                // ====================================================================
                // ВЫВОД В ЛОГ (Момент Истины при Сохранении):
                // Этот лог покажет, в каком состоянии объект уходит на жесткий диск!
                // ====================================================================
                Debug.LogWarning($"[GPS-SERIALIZE-SPY] ==========================================\n" +
                                 $"[GPS-SERIALIZE-SPY] ОБЪЕКТ УХОДИТ В ФАЙЛ СОХРАНЕНИЯ!\n" +
                                 $"Имя: {objName} | GUID: {uid.Id}\n" +
                                 $"Позиция ПРИ СОХРАНЕНИИ: {currentSavePos}\n" +
                                 $"Активен на сцене: {isActive}\n" +
                                 $"Полная иерархия владельцев: {hierarchyPath}\n" +
                                 $"==========================================================");
            }
        }
    }
}
