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
            // SAVE SAFETY DOME (try-catch)
            // ====================================================================
            try
            {
                // FIXED (Workaround for CS8121 error):
                // We extract the Beacon component directly through the GameObject hierarchy.
                // This is 100% understood by the compiler and works at the speed of light!
                Beacon beaconComponent = uid.GetComponent<Beacon>();

                if (beaconComponent != null && beaconComponent.beaconLabel == null)
                {
                    // If the beacon's label is detached — we force-throw a controlled
                    // exception, so as not to break the write stream of the entire rest of the world!
                    throw new Exception("Detected broken vanilla beacon (beaconLabel == null). Object excluded from saving.");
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
                // ULTIMATE SAVE SESSION RESCUE:
                // Error intercepted at the highest level! The entire remaining huge batch of the world
                // will be SAFELY and STABLY written to your hard drive, and the broken object will be skipped.
                // ====================================================================
                Debug.LogError($"[GPS-GLOBAL-SAVE-SHIELD] CRITICAL SAVE CRASH INTERCEPTED! " +
                               $"Type: {faultyClass} | Name: [{faultyName}] | Error: {realEx.Message}");

                return false;
            }
        }
    }
}
