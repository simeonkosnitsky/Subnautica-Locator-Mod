using HarmonyLib;
using System.Reflection;
using UnityEngine;
using static VFXParticlesPool;

namespace Locator
{
    // Фикс на NullReferenceException в uGUI_WaterBar.Awake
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
    //## Как происходит падение (разбор шагов):
    //   1. Метод wb.clone() создаёт точную копию объекта "WaterBar". На этом клоне(mb) уже висит полностью рабочий компонент uGUI_WaterBar с проставленными ссылками.
    //   2. Строка bar = mb.gameObject.EnsureComponent<MoraleBar>(); пытается добавить на этот же объект компонент MoraleBar.
    //   3. Так как MoraleBar наследуется от uGUI_WaterBar (class MoraleBar : uGUI_WaterBar), для движка Unity это новый, отдельный компонент.
    //   4. При добавлении MoraleBar через AddComponent (внутри EnsureComponent), Unity создаёт новый экземпляр класса и сразу же вызывает у него метод Awake().
    //   5. Так как этот экземпляр только что создался с нуля, его внутреннее приватное поле pulseAnimation равно null.
    //   6. Вызывается оригинальный uGUI_WaterBar.Awake() (поскольку MoraleBar не переопределяет Awake), который пытается выполнить pulseAnimation.wrapMode = WrapMode.Loop;
    //   на пустом поле и неизбежно падает.
    //## Почему система морали в итоге работает?
    // В C# при падении в Awake() выполнение метода прерывается, но сам компонент MoraleBar остаётся жить на объекте. Строка bar.init(refBar);
    // следом затирает этот упавший экземпляр с помощью this.copyObject(refBar); (копируя рабочие ссылки из uGUI_WaterBar).
    // То есть исходный код SeaToSea мода всегда крашится в лог, но из-за последующего ручного копирования полей UI визуально оживает.
    public static class PreventWaterBarAwakeCrashPatch
    {
        // Метод для вашего универсального ManualPatch
        public static MethodBase GetTargetMethod()
        {
            // Проверяем, установлен ли мод Sea to Sea
            System.Type moraleSystemType = AccessTools.TypeByName("ReikaKalseki.SeaToSea.MoraleSystem");
            if (moraleSystemType == null)
            {
                // Если мода нет, возвращаем null. ManualPatch красиво напишет об этом в лог и пропустит патч.
                return null;
            }

            // Если мод есть, безопасно берем целевой метод оригинальной игры
            return AccessTools.Method(typeof(uGUI_WaterBar), "Awake");
        }

        // Префикс сработает ТОЛЬКО если Sea to Sea установлен
        public static bool Prefix(uGUI_WaterBar __instance)
        {
            // Фиксим только компонент MoraleBar от Рейки
            if (__instance.pulseAnimation == null && __instance.GetType().Name == "MoraleBar")
            {
                UnityEngine.Debug.LogWarning($"PreventWaterBarAwakeCrashPatch.Prefix: type_name: {__instance.GetType().Name} __instance.pulseAnimation == null");

                // Находим оригинальную анимацию, которая скопировалась при клонировании объекта
                Animation originalAnim = __instance.GetComponent<Animation>() ?? __instance.gameObject.GetComponent<Animation>();

                if (originalAnim != null)
                {
                    UnityEngine.Debug.LogWarning($"PreventWaterBarAwakeCrashPatch.Prefix: originalAnim != null");
                    // Заполняем поле ДО того, как оригинальный Awake() упадет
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

            // Пускаем оригинальный Awake() игры. Теперь pulseAnimation на месте, и NRE не будет.
            return true;
        }
    }
}
