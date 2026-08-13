using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace Locator
{
    //// Патч сброса забагованной IK-анимации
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
                    // ИСПОЛЬЗУЕМ ТОЧНОЕ ИМЯ: Перехватываем найденный приватный метод управления весами IK
                    MethodInfo originalMethod = AccessTools.DeclaredMethod(armsControllerType, "UpdateHandIKWeights");

                    // Находим наш префикс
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

        // Этот префикс заменит оригинальный расчет весов рук в каждом кадре
        public static bool WelderIKPrefix(Component __instance)
        {
            // Проверяем, держит ли игрок сварочный аппарат (Welder)
            if (Inventory.main != null && Inventory.main.GetHeldTool() is Welder)
            {
                Animator animator = __instance.GetComponent<Animator>();
                if (animator != null)
                {
                    // Полностью глушим веса IK рук на этот кадр
                    animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                    animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                    animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                    animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                }

                // Возвращаем false, чтобы оригинальный метод игры UpdateHandIKWeights
                // НЕ перезаписал наши нули обратно в единицы
                return false;
            }

            // Для всех остальных инструментов (нож, фонарик) возвращаем true, чтобы IK работал штатно
            return true;
        }
    }
}
