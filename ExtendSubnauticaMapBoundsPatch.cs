namespace Locator
{
    //// 2.x Expand the SubnauticaMap size by ~2.5x
    //// ExtendSubnauticaMapBoundsPatch.Prefix:
    //// PATCH 1: Configure the mathematical grid and canvas limits before the interface starts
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
    //                // 1. Expand the physical world boundaries to 10,000m (5 km radius in all directions for SeaToSea void)
    //                worldSizeField.SetValue(__instance, 10000);

    //                // 2. Increase the base size of the texture backing
    //                mapSizeField.SetValue(__instance, 5000);

    //                // 3. Adjust the UI canvas limits. Set the minimum size to 1000,
    //                // and raise the maximum zoom limit to 12,500 UI units!
    //                // This allows the mouse wheel to zoom into the map as clearly as in the original.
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
    //// PATCH 2: Intercept the SwitchMap method and forcibly rescale the terrain texture on each map switch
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

    //            // Extract the private map material through which the shader paints the terrain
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
    //                    // STEP 1: Disable Unity's automatic layouters (if any),
    //                    // which were resetting our sizes back to the image pixels
    //                    ContentSizeFitter fitter = mapImage.GetComponent<ContentSizeFitter>();
    //                    if (fitter != null) fitter.enabled = false;

    //                    // STEP 2: Set the physical size of the canvas containers for the 10,000m world scale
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

    //                    // STEP 3: REAL SHADER RESCALING (Tiling Magic)
    //                    // If a custom material is used on the map, we force the Unity shader
    //                    // to compress the terrain texture exactly 2.5x (4000 original meters / 10000 new meters = 0.4)
    //                    if (matMapColored != null)
    //                    {
    //                        // Set the texture scale (Tiling) to 0.4 in all directions,
    //                        // so that the terrain image shrinks and fits perfectly under the icons!
    //                        matMapColored.mainTextureScale = new Vector2(0.4f, 0.4f);

    //                        // Center the terrain texture so its geometric center aligns with zero coordinates (Vector3.zero)
    //                        matMapColored.mainTextureOffset = new Vector2(0.3f, 0.3f);

    //                        Debug.LogWarning("[GPS-SHIELD] Shader material successfully rescaled! Tiling set to 0.4f.");
    //                    }

    //                    // Forcibly make the map update the signal marker coordinates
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
