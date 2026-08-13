namespace Locator
{
    //// 2.x Расширяем размер карты SubnauticaMap ~ в 2.5x раза
    //// ExtendSubnauticaMapBoundsPatch.Prefix:
    //// ПАТЧ 1: Настраиваем математическую сетку и лимиты холста до старта интерфейса
    //[HarmonyPatch]
    //public static class ExtendSubnauticaMapBoundsPatch
    //{
    //    [HarmonyTargetMethod]
    //    public static MethodBase TargetMethod()
    //    {
    //        Type mapControllerType = AccessTools.TypeByName("SubnauticaMap.Controller");
    //        if (mapControllerType != null)
    //        {
    //            return AccessTools.Method(mapControllerType, "Awake");
    //        }
    //        return null;
    //    }

    //    [HarmonyPrefix]
    //    public static bool Prefix(object __instance)
    //    {
    //        if (__instance == null) return true;

    //        try
    //        {
    //            Type type = __instance.GetType();
    //            FieldInfo worldSizeField = type.GetField("worldSize", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo mapSizeField = type.GetField("mapSize", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo mapMinSizeField = type.GetField("mapMinSize", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo mapMaxSizeField = type.GetField("mapMaxSize", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo mapScaleField = type.GetField("mapScale", BindingFlags.NonPublic | BindingFlags.Instance);

    //            if (worldSizeField != null && mapSizeField != null && mapMaxSizeField != null && mapMinSizeField != null && mapScaleField != null)
    //            {
    //                // 1. Раздвигаем физические границы мира до 10 000м (радиус 5 км во все стороны для воида Рейки)
    //                worldSizeField.SetValue(__instance, 10000);

    //                // 2. Увеличиваем базовый размер текстурной подложки
    //                mapSizeField.SetValue(__instance, 5000);

    //                // 3. Смещаем лимиты UI холста. Минимальный размер ставим 1000,
    //                // а максимальный лимит зума поднимаем до 12 500 юнитов интерфейса!
    //                // Это позволит колесиком мыши приближать карту так же четко, как и в оригинале.
    //                mapMinSizeField.SetValue(__instance, 1000);
    //                mapMaxSizeField.SetValue(__instance, 12500);

    //                mapScaleField.SetValue(__instance, 5f);

    //                Debug.LogWarning("[GPS-SHIELD] SubnauticaMap boundaries expanded to 10,000m in Awake Prefix.");
    //            }
    //        }
    //        catch (Exception ex)
    //        {
    //            Debug.LogError("[GPS-SHIELD] Error in ExtendSubnauticaMapBoundsPatch.Prefix: " + ex.Message);
    //        }
    //        return true;
    //    }
    //}
    //// ПАТЧ 2: Перехватываем метод SwitchMap и принудительно рескейлим текстуру рельефа при каждой смене карты
    //[HarmonyPatch]
    //public static class OverrideSubnauticaMapSwitchTexturePatch
    //{
    //    [HarmonyTargetMethod]
    //    public static MethodBase TargetMethod()
    //    {
    //        Type mapControllerType = AccessTools.TypeByName("SubnauticaMap.Controller");
    //        if (mapControllerType != null)
    //        {
    //            System.Type mapType = AccessTools.TypeByName("SubnauticaMap.Map");
    //            if (mapType != null)
    //            {
    //                return AccessTools.Method(mapControllerType, "SwitchMap", new System.Type[] { mapType });
    //            }
    //            return AccessTools.Method(mapControllerType, "SwitchMap");
    //        }
    //        return null;
    //    }

    //    [HarmonyPostfix]
    //    public static void Postfix(object __instance)
    //    {
    //        if (__instance == null) return;

    //        try
    //        {
    //            Debug.LogWarning("[GPS-SHIELD] SubnauticaMap.SwitchMap intercepted! Commencing real texture and material rescaling...");

    //            Type type = __instance.GetType();

    //            FieldInfo mapImageField = type.GetField("mapImage", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo backgroundContainerField = type.GetField("backgroundContainer", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo scrollViewField = type.GetField("scrollView", BindingFlags.NonPublic | BindingFlags.Instance);
    //            FieldInfo iconsContainerField = type.GetField("iconsContainer", BindingFlags.NonPublic | BindingFlags.Instance);

    //            // Извлекаем приватный материал карты, через который шейдер красит местность
    //            FieldInfo materialMapColoredField = type.GetField("materialMapColored", BindingFlags.NonPublic | BindingFlags.Instance);

    //            if (mapImageField != null && backgroundContainerField != null)
    //            {
    //                RawImage mapImage = mapImageField.GetValue(__instance) as RawImage;
    //                GameObject backgroundContainer = backgroundContainerField.GetValue(__instance) as GameObject;
    //                ScrollRect scrollView = scrollViewField?.GetValue(__instance) as ScrollRect;
    //                GameObject iconsContainer = iconsContainerField?.GetValue(__instance) as GameObject;
    //                Material matMapColored = materialMapColoredField?.GetValue(__instance) as Material;

    //                if (mapImage != null && mapImage.rectTransform != null)
    //                {
    //                    // ШАГ 1: Отключаем автоматические разметчики Unity (если они есть),
    //                    // которые сбрасывали наши размеры обратно к пикселям картинки
    //                    ContentSizeFitter fitter = mapImage.GetComponent<ContentSizeFitter>();
    //                    if (fitter != null) fitter.enabled = false;

    //                    // ШАГ 2: Выставляем физический размер контейнеров холста под масштаб 10000м мира
    //                    Vector2 targetUiSize = new Vector2(5000f, 5000f);

    //                    mapImage.rectTransform.sizeDelta = targetUiSize;

    //                    if (backgroundContainer != null)
    //                    {
    //                        RectTransform bgRect = backgroundContainer.GetComponent<RectTransform>();
    //                        if (bgRect != null) bgRect.sizeDelta = targetUiSize;
    //                    }

    //                    if (scrollView != null && scrollView.content != null)
    //                    {
    //                        scrollView.content.sizeDelta = targetUiSize;
    //                    }

    //                    if (iconsContainer != null)
    //                    {
    //                        RectTransform iconsRect = iconsContainer.GetComponent<RectTransform>();
    //                        if (iconsRect != null) iconsRect.sizeDelta = targetUiSize;
    //                    }

    //                    // ШАГ 3: РЕАЛЬНЫЙ РЕСКЕЙЛ ШЕЙДЕРА (Магия Tiling)
    //                    // Если на карте используется кастомный материал, мы заставляем шейдер Unity
    //                    // сжать текстуру ландшафта ландшафта ровно в 2.5 раза (4000 оригинальных метров / 10000 новых метров = 0.4)
    //                    if (matMapColored != null)
    //                    {
    //                        // Устанавливаем масштаб текстуры (Tiling) в 0.4 во все стороны,
    //                        // чтобы картинка ландшафта уменьшилась и идеально легла под иконки!
    //                        matMapColored.mainTextureScale = new Vector2(0.4f, 0.4f);

    //                        // Центрируем текстуру ландшафта, чтобы её геометрический центр совпал с нулем координат Vector3.zero
    //                        matMapColored.mainTextureOffset = new Vector2(0.3f, 0.3f);

    //                        Debug.LogWarning("[GPS-SHIELD] Shader material successfully rescaled! Tiling set to 0.4f.");
    //                    }

    //                    // Принудительно заставляем карту обновить координаты маркеров сигналов
    //                    MethodInfo updateIconsMethod = type.GetMethod("UpdateIcons", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
    //                    if (updateIconsMethod != null)
    //                    {
    //                        updateIconsMethod.Invoke(__instance, null);
    //                    }

    //                    Debug.LogWarning("[GPS-SHIELD] Visual map rendering layout synchronized for Sea to Sea.");
    //                    ErrorMessage.AddMessage("[GPS] Map landscape texture rescaled and synchronized!");
    //                }
    //            }
    //        }
    //        catch (Exception ex)
    //        {
    //            Debug.LogError("[GPS-SHIELD] Error inside OverrideSubnauticaMapSwitchTexturePatch: " + ex.Message);
    //        }
    //    }
    //}
}
