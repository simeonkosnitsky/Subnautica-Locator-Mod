using HarmonyLib;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    [HarmonyPatch(typeof(ProtobufSerializer))]
    public static class Protobuf_GlobalSaveShield_Patch
    {
        private static MethodInfo _internalSerializeMethod = null;
        private static bool _isProcessingInternal = false;

        [HarmonyPatch("SerializeGameObject")]
        [HarmonyPrefix]
        public static bool Prefix(ProtobufSerializer __instance, Stream stream, UniqueIdentifier uid, bool storeParent)
        {
            if (Initializer.Config != null && !Initializer.Config.EnableMoraleSystemFixPatch)
            {
                return true;
            }

            if (_isProcessingInternal)
            {
                return true;
            }

            if (__instance == null || uid == null || stream == null)
            {
                return true;
            }

            if (_internalSerializeMethod == null)
            {
                _internalSerializeMethod = typeof(ProtobufSerializer).GetMethod(
                    "SerializeGameObject",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new Type[] { typeof(Stream), typeof(UniqueIdentifier), typeof(bool) },
                    null
                );
            }

            // ====================================================================
            // КУПОЛ БЕЗОПАСНОСТИ СОХРАНЕНИЙ (try-catch)
            // ====================================================================
            try
            {
                // ИСПРАВЛЕНО (Обход ошибки CS8121):
                // Мы вытаскиваем компонент Beacon напрямую через иерархию GameObject.
                // Это на 100% понятно компилятору и работает со скоростью света!
                Beacon beaconComponent = uid.GetComponent<Beacon>();

                if (beaconComponent != null && beaconComponent.beaconLabel == null)
                {
                    // Если у маяка оторван лейбл — принудительно выбрасываем контролируемое
                    // исключение, чтобы не ломать поток записи всего остального мира!
                    throw new Exception("Обнаружен сломанный ванильный радиомаяк (beaconLabel == null). Объект исключен из сохранения.");
                }

                _isProcessingInternal = true;

                object[] args = new object[] { stream, uid, storeParent };
                _internalSerializeMethod.Invoke(__instance, args);

                _isProcessingInternal = false;
                return false;
            }
            catch (Exception ex)
            {
                _isProcessingInternal = false;

                Exception realEx = ex is TargetInvocationException targetEx ? (targetEx.InnerException ?? targetEx) : ex;

                string faultyName = uid != null ? uid.gameObject.name : "Unknown_GameObject";
                string faultyClass = uid != null ? uid.GetType().Name : "Unknown_Class";

                // ====================================================================
                // УЛЬТИМАТИВНОЕ СПАСЕНИЕ СЕССИИ СОХРАНЕНИЯ:
                // Ошибка перехвачена на самом высшем уровне! Весь остальной огромный батч мира
                // БЕЗОПАСНО и СТАБИЛЬНО допишется на ваш жесткий диск, а сломанный объект пропустится.
                // ====================================================================
                Debug.LogError($"[GPS-GLOBAL-SAVE-SHIELD] ПЕРЕХВАЧЕН КРИТИЧЕСКИЙ КРАШ СОХРАНЕНИЯ! " +
                               $"Тип: {faultyClass} | Имя: [{faultyName}] | Ошибка: {realEx.Message}");

                return false;
            }
        }
    }
}
