using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    //// Patch to reset a buggy IK animation
    [HarmonyPatch(typeof(Player), "Start")]
    public static class FixSeamothPropellerHandPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Player __instance)
        {
            if (!Initializer.Config.FixSeamothPropellerHandPatch) return;

            try
            {
                Harmony harmony = new Harmony("com.locator.seamothikfix");

                System.Type armsControllerType = AccessTools.TypeByName("ArmsController");

                if (armsControllerType != null)
                {
                    // USE EXACT NAME: Intercept the found private method that controls IK weights
                    MethodInfo originalMethod = AccessTools.DeclaredMethod(armsControllerType, "UpdateHandIKWeights");

                    // Find our prefix
                    MethodInfo prefixMethod = AccessTools.Method(typeof(FixSeamothPropellerHandPatch), nameof(WelderIKPrefix));

                    if (originalMethod != null && prefixMethod != null)
                    {
                        harmony.Patch(originalMethod, prefix: new HarmonyMethod(prefixMethod));
                    }
                    else
                    {
                        ErrorMessage.AddMessage(Lang.Get("Locator.Msg.UpdateHandIKWeightsNotFound"));
                    }
                }
            }
            catch (System.Exception ex)
            {
                ErrorMessage.AddMessage(string.Format(Lang.Get("Locator.Msg.FixSeamothPropellerHandPatchCrash"), ex.Message));
            }
        }

        // This prefix will replace the original hand weight calculation in every frame
        public static bool WelderIKPrefix(Component __instance)
        {
            // Check if the player is holding a welder
            if (Inventory.main != null && Inventory.main.GetHeldTool() is Welder)
            {
                Animator animator = __instance.GetComponent<Animator>();
                if (animator != null)
                {
                    // Completely mute the IK hand weights for this frame
                    animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                    animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                    animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                    animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                }

                // Return false, so that the original game method UpdateHandIKWeights
                // does not overwrite our zeros back to ones
                return false;
            }

            // For all other tools (knife, flashlight) return true, so that IK works normally
            return true;
        }
    }
}
