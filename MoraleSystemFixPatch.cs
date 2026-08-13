using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    public static class MoraleSystem_Fix_Patch
    {
        private static Type _moraleSystemType = null;
        private static MethodInfo _setMoraleMethod = null;
        private static FieldInfo _instanceField = null;

        // ====================================================================
        // НОВЫЕ ПРИВАТНЫЕ ПОЛЯ РЕФЛЕКСИИ (Взлом ограничений Sea to Sea)
        // ====================================================================
        private static FieldInfo _maxMoraleField = null;       // Скрытое поле maxMorale
        //private static FieldInfo _moralePercentageField = null; // Скрытое поле moralePercentage

        private static bool _isInternalInvoke = false;
        public static bool IsFreezeActive { get; set; } = false;

        public static bool InjectPatchIfModPresent(Harmony harmonyInstance)
        {
            try
            {
                _moraleSystemType = Type.GetType("ReikaKalseki.SeaToSea.MoraleSystem, SeaToSea");

                if (_moraleSystemType == null)
                {
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name == "SeaToSea")
                        {
                            _moraleSystemType = asm.GetType("ReikaKalseki.SeaToSea.MoraleSystem");
                            break;
                        }
                    }
                }

                if (_moraleSystemType == null)
                {
                    Debug.LogWarning("[GPS-MORALE-PATCH] _moraleSystemType == null, skipping...");
                    return false;
                }

                _setMoraleMethod = _moraleSystemType.GetMethod("setMorale", BindingFlags.NonPublic | BindingFlags.Instance);
                _instanceField = _moraleSystemType.GetField("instance", BindingFlags.Public | BindingFlags.Static);

                // ИСПРАВЛЕНО ДЛЯ BACKING FIELD (Взлом авто-свойств C#):
                // Так как maxMorale — это свойство { get; private set; }, мы достаем его скрытое системное имя!
                _maxMoraleField = _moraleSystemType.GetField("<maxMorale>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)
                                 ?? _moraleSystemType.GetField("maxMorale", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);

                //_moralePercentageField = _moraleSystemType.GetField("moralePercentage", BindingFlags.NonPublic | BindingFlags.Instance);

                if (_setMoraleMethod == null)
                {
                    Debug.LogWarning("[GPS-MORALE-PATCH] _setMoraleMethod == null, skipping...");
                    return false;
                }

                MethodInfo prefixMethod = typeof(MoraleSystem_Fix_Patch).GetMethod(nameof(Prefix), BindingFlags.Public | BindingFlags.Static);
                harmonyInstance.Patch(_setMoraleMethod, prefix: new HarmonyMethod(prefixMethod));

                if (Initializer.Config != null)
                {
                    IsFreezeActive = Initializer.Config.EnableFixedMorale;
                }

                Debug.LogWarning("[GPS-MORALE-PATCH] Ручной патч приватного метода setMorale и полей лимитов успешно внедрен.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GPS-MORALE-PATCH] Ошибка инъекции: {ex}");
                return false;
            }

            return true;
        }

        public static void ForceApplyFixedMorale(float targetValue)
        {
            try
            {
                if (_moraleSystemType == null || _setMoraleMethod == null || _instanceField == null) return;

                object liveMoraleSystemInstance = _instanceField.GetValue(null);
                if (liveMoraleSystemInstance == null) return;

                _isInternalInvoke = true;

                // ВАЖНЫЙ ШАГ: При ручном выходе из меню принудительно раздвигаем лимит до 100!
                if (_maxMoraleField != null)
                {
                    _maxMoraleField.SetValue(liveMoraleSystemInstance, 100f);
                }

                object[] methodParameters = new object[] { targetValue };
                _setMoraleMethod.Invoke(liveMoraleSystemInstance, methodParameters);

                _isInternalInvoke = false;

                Debug.LogWarning($"[GPS-MORALE-PATCH] ForceApplyFixedMorale: успешно выставил мораль: {targetValue}");
            }
            catch (Exception ex)
            {
                _isInternalInvoke = false;
                Debug.LogError($"[GPS-MORALE-PATCH] ForceApplyFixedMorale: Сбой Invoke: {ex}");
            }
        }

        // ====================================================================
        // МОДЕРНИЗИРОВАННЫЙ PREFIX (Абсолютный взлом лимитов)
        // ====================================================================
        public static bool Prefix(object __instance, ref float f)
        {
            if (Initializer.Config != null && !Initializer.Config.EnableMoraleSystemFixPatch)
            {
                return true;
            }

            if (_isInternalInvoke)
            {
                return true;
            }

            if (Initializer.Config != null && !Initializer.Config.EnableFixedMorale)
            {
                return true;
            }

            // --- ЭТОТ БЛОК ТЕПЕРЬ СРАБАТЫВАЕТ ПРИ КАЖДОМ ФОНОВОМ ТИКЕ ИГРЫ ---
            if (Initializer.Config != null && __instance != null)
            {
                float targetValue = Initializer.Config.FixedMoraleValue;

                // ====================================================================
                // СНОСИМ ОГРАНИЧЕНИЯ (Критический взлом):
                // Каждую миллисекунду, когда оригинальный код пытается урезать f
                // через Mathf.Min(100, maxMorale), мы принудительно перезаписываем
                // переменную maxMorale внутри 'live' объекта игры, выставляя её в 100f!
                // Благодаря этому Mathf.Clamp больше никогда не срежет вашу сотню!
                // ====================================================================
                if (_maxMoraleField != null)
                {
                    _maxMoraleField.SetValue(__instance, 100f);
                }

                // Передаем нашу сотню дальше в оригинальный метод
                f = targetValue;

                //// ДОПОЛНИТЕЛЬНЫЙ ЩИТ: Чтобы намертво закрепить число, если другие скрытые
                //// потоки Sea to Sea лезут в обход setMorale, пишем значение прямо в память процента!
                //if (_moralePercentageField != null)
                //{
                //    _moralePercentageField.SetValue(__instance, targetValue);
                //}
            }

            return true;
        }
    }
}
