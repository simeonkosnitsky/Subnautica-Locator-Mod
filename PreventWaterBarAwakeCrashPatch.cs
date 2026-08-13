using HarmonyLib;
using System.Reflection;
using UnityEngine;
using static VFXParticlesPool;

namespace Locator
{
    // Fix for NullReferenceException in uGUI_WaterBar.Awake
    // Fix issue with:
    //NullReferenceException: Object reference not set to an instance of an object
    //  at uGUI_WaterBar.Awake()[0x00079] in <44640028752f4a3fa44ae650c0744fda>:0
    //UnityEngine.GameObject:Internal_AddComponentWithType(Type)
    //UnityEngine.GameObject:AddComponent(Type)
    //UnityEngine.GameObject:AddComponent()
    //Radical:EnsureComponent(GameObject)
    //ReikaKalseki.SeaToSea.MoraleSystem:tick(Player)
    //ReikaKalseki.SeaToSea.C2CHooks:tickPlayer(Player)
    //ReikaKalseki.DIAlterra.DIHooks:tickPlayer(Player)
    //Player:DMD<Player::Update>(Player)
    //
    //## How does the crash happen (step-by-step breakdown):
    //   1. The wb.clone() method creates an exact copy of the "WaterBar" object. This clone (mb) already has a fully working uGUI_WaterBar component with all references set.
    //   2. The line bar = mb.gameObject.EnsureComponent<MoraleBar>(); attempts to add a MoraleBar component to this same object.
    //   3. Since MoraleBar inherits from uGUI_WaterBar (class MoraleBar : uGUI_WaterBar), for the Unity engine this is a new, separate component.
    //   4. When MoraleBar is added via AddComponent (inside EnsureComponent), Unity creates a new instance of the class and immediately calls its Awake() method.
    //   5. Since this instance was just created from scratch, its internal private field pulseAnimation is null.
    //   6. The original uGUI_WaterBar.Awake() is called (since MoraleBar does not override Awake), which tries to execute pulseAnimation.wrapMode = WrapMode.Loop;
    //   on a null field and inevitably crashes.
    //## Why does the morale system still work in the end?
    // In C#, when a crash occurs in Awake(), the method execution is interrupted, but the MoraleBar component itself remains alive on the object. The line bar.init(refBar);
    // then overwrites this crashed instance using this.copyObject(refBar); (copying working references from uGUI_WaterBar).
    // In other words, the SeaToSea mod source code always crashes in the log, but due to the subsequent manual copying of fields, the UI visually comes alive.
    public static class PreventWaterBarAwakeCrashPatch
    {
        // Method for your universal ManualPatch
        public static MethodBase GetTargetMethod()
        {
            // Check if the Sea to Sea mod is installed
            System.Type moraleSystemType = AccessTools.TypeByName("ReikaKalseki.SeaToSea.MoraleSystem");
            if (moraleSystemType == null)
            {
                // If the mod is not present, return null. ManualPatch will nicely log this and skip the patch.
                return null;
            }

            // If the mod is present, safely get the target method of the original game
            return AccessTools.Method(typeof(uGUI_WaterBar), "Awake");
        }

        // The prefix will fire ONLY if Sea to Sea is installed
        public static bool Prefix(uGUI_WaterBar __instance)
        {
            // We fix only the MoraleBar component from SeaToSea mod
            if (__instance.pulseAnimation == null && __instance.GetType().Name == "MoraleBar")
            {
                UnityEngine.Debug.LogWarning($"PreventWaterBarAwakeCrashPatch.Prefix: type_name: {__instance.GetType().Name} __instance.pulseAnimation == null");

                // Find the original animation that was copied during object cloning
                Animation originalAnim = __instance.GetComponent<Animation>() ?? __instance.gameObject.GetComponent<Animation>();

                if (originalAnim != null)
                {
                    UnityEngine.Debug.LogWarning($"PreventWaterBarAwakeCrashPatch.Prefix: originalAnim != null");
                    // Fill the field BEFORE the original Awake() crashes
                    __instance.pulseAnimation = originalAnim;
                }
                else
                {
                    UnityEngine.Debug.LogWarning($"PreventWaterBarAwakeCrashPatch.Prefix: originalAnim == null");
                    Animation newAnim = __instance.gameObject.AddComponent<Animation>();
                    if (newAnim.GetClip("DummyPulse") == null)
                    {
                        UnityEngine.Debug.LogWarning($"PreventWaterBarAwakeCrashPatch.Prefix: newAnim.GetClip(\"DummyPulse\") == null");
                        AnimationClip dummyClip = new AnimationClip { legacy = true, name = "DummyPulse" };
                        newAnim.AddClip(dummyClip, "DummyPulse");
                        newAnim.clip = dummyClip;
                    }
                    __instance.pulseAnimation = newAnim;
                }
            }

            // Let the original game Awake() proceed. Now pulseAnimation is in place, and NRE will not occur.
            return true;
        }
    }
}
