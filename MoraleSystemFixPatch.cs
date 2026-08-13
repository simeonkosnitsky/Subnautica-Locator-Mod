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
        // NEW PRIVATE REFLECTION FIELDS (Bypass Sea to Sea limits)
        // ====================================================================
        private static FieldInfo _maxMoraleField = null;       // Hidden field maxMorale
        //private static FieldInfo _moralePercentageField = null; // Hidden field moralePercentage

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

                // FIXED FOR BACKING FIELD (Bypass C# auto-properties):
                // Since maxMorale is a property { get; private set; }, we pull out its hidden system name!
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

                Debug.LogWarning("[GPS-MORALE-PATCH] Manual patch of private method setMorale and limit fields successfully injected.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GPS-MORALE-PATCH] Injection error: {ex}");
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

                // IMPORTANT STEP: On manual exit from the menu, force-expand the limit to 100!
                if (_maxMoraleField != null)
                {
                    _maxMoraleField.SetValue(liveMoraleSystemInstance, 100f);
                }

                object[] methodParameters = new object[] { targetValue };
                _setMoraleMethod.Invoke(liveMoraleSystemInstance, methodParameters);

                _isInternalInvoke = false;

                Debug.LogWarning($"[GPS-MORALE-PATCH] ForceApplyFixedMorale: successfully set morale: {targetValue}");
            }
            catch (Exception ex)
            {
                _isInternalInvoke = false;
                Debug.LogError($"[GPS-MORALE-PATCH] ForceApplyFixedMorale: Invoke failure: {ex}");
            }
        }

        // ====================================================================
        // MODERNIZED PREFIX (Absolute limit bypass)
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

            // --- THIS BLOCK NOW TRIGGERS ON EVERY BACKGROUND GAME TICK ---
            if (Initializer.Config != null && __instance != null)
            {
                float targetValue = Initializer.Config.FixedMoraleValue;

                // ====================================================================
                // BREAKING LIMITS (Critical bypass):
                // Every millisecond, when the original code tries to reduce f
                // through Mathf.Min(100, maxMorale), we force-rewrite
                // the maxMorale variable inside the 'live' game object, setting it to 100f!
                // Thanks to this, Mathf.Clamp will never again cut your hundred!
                // ====================================================================
                if (_maxMoraleField != null)
                {
                    _maxMoraleField.SetValue(__instance, 100f);
                }

                // Pass our hundred further into the original method
                f = targetValue;

                //// ADDITIONAL SHIELD: To firmly lock the number, if other hidden
                //// Sea to Sea threads go around setMorale, we write the value directly into the percentage memory!
                //if (_moralePercentageField != null)
                //{
                //    _moralePercentageField.SetValue(__instance, targetValue);
                //}
            }

            return true;
        }
    }
}
