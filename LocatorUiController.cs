using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Locator
{
    // ====================================================================
    // PATCH #1: INTERCEPT AND REDIRECT THE LANGUAGE ENGINE (Kills "Photo Album")
    // ====================================================================
    [HarmonyPatch(typeof(Language), nameof(Language.Get), new Type[] { typeof(string) })]
    public static class Language_Get_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(string key, ref string __result) // FIXED: 'id' changed to 'key' for Harmony
        {
            // If the game or toolbar requests a translation of any system key related to the photo album:
            if (key == "TabGallery")
            {
                // Surgically replace the returned result with our mod's name!
                __result = Lang.Get("Locator.Locator_PDA_Tab.Name");
            }
        }
    }

    // Patch the native PDA close method from your uGUI_PDA dump
    [HarmonyPatch(typeof(uGUI_PDA), nameof(uGUI_PDA.OnClosePDA))]
    public static class uGUI_PDA_OnClosePDA_Patch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            if (Initializer.Config != null)
            {
                Initializer.Config.LocatorSearchRadius = Mathf.RoundToInt(Initializer.Config.LocatorSearchRadius);

                if ((Initializer.Config.LastSelectedSearchType != uGUI_PDA_OpenTab_Patch.LastSelectedSearchTypeStartValue) ||
                    (Initializer.Config.LocatorSearchRadius != uGUI_PDA_OpenTab_Patch.LocatorSearchRadiusStartValue) ||
                    (Initializer.Config.SavedSearchTypes.Count != uGUI_PDA_OpenTab_Patch.SavedSearchTypesCountStartValue))
                {
                    uGUI_PDA_OpenTab_Patch.LastSelectedSearchTypeStartValue = Initializer.Config.LastSelectedSearchType;
                    uGUI_PDA_OpenTab_Patch.LocatorSearchRadiusStartValue = Initializer.Config.LocatorSearchRadius;
                    uGUI_PDA_OpenTab_Patch.SavedSearchTypesCountStartValue = Initializer.Config.SavedSearchTypes.Count;

                    Initializer.Config.Save();
                }
            }
        }
    }

    // ====================================================================
    // PATCH #2: LOCATOR SCREEN OPENING LOGIC
    // ====================================================================
    [HarmonyPatch(typeof(uGUI_PDA), nameof(uGUI_PDA.OpenTab))]
    public static class uGUI_PDA_OpenTab_Patch
    {
        public static string LastSelectedSearchTypeStartValue = "";
        public static float LocatorSearchRadiusStartValue = 0;
        public static int SavedSearchTypesCountStartValue = 0;

        // 1. Private field remains hidden inside the patch class
        private static GameObject _locatorContent = null;
        private static LocatorUiController _uiController = null;

        // ====================================================================
        // PUBLIC PROPERTY FOR EXTERNAL ACCESS (Read-Only):
        // Any external class in your mod can now write:
        // uGUI_PDA_OpenTab_Patch.UiController
        // To call interface methods, but changing the controller from outside is IMPOSSIBLE!
        // ====================================================================
        public static LocatorUiController UiController => _uiController;

        [HarmonyPostfix]
        public static void Postfix(uGUI_PDA __instance, PDATab tabId)
        {
            if (__instance == null) return;

            // Dynamic replacement of the "Gallery" button text with "LOCATOR"
            if (__instance.toolbar != null)
            {
                Transform galleryButtonTransform = __instance.toolbar.transform.Find("Gallery");
                if (galleryButtonTransform != null)
                {
                    Text tabText = galleryButtonTransform.GetComponentInChildren<Text>();
                    if (tabText != null && tabText.text != Lang.Get("Locator.Locator_PDA_Tab.Name")) tabText.text = Lang.Get("Locator.Locator_PDA_Tab.Name");
                }
            }

            // ====================================================================
            // LOCATOR SCREEN OPENING LOGIC
            // ====================================================================
            if (tabId == PDATab.Gallery)
            {
                if (Initializer.Config != null)
                {
                    LastSelectedSearchTypeStartValue = Initializer.Config.LastSelectedSearchType;
                    LocatorSearchRadiusStartValue = Initializer.Config.LocatorSearchRadius;
                    SavedSearchTypesCountStartValue = Initializer.Config.SavedSearchTypes.Count;
                }

                // Find the Content canvas root of the PDA (where all tab screens are placed)
                Transform contentRoot = __instance.tabGallery != null ? __instance.tabGallery.transform.parent : __instance.transform.Find("Content");

                // Step A: Create our Locator container in the correct root
                if (_locatorContent == null && contentRoot != null)
                {
                    _locatorContent = new GameObject("GPS_LocatorContentPanel", typeof(RectTransform));
                    _locatorContent.transform.SetParent(contentRoot, false);

                    // Ultimate fullscreen stretch to the PDA corners!
                    // Protects the interface from distortion on 1080p, 2K and 4K (Scale 200%)
                    RectTransform rect = _locatorContent.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;  // (0, 0)
                    rect.anchorMax = Vector2.one;   // (1, 1)
                    rect.pivot = new Vector2(0.5f, 0.5f);

                    // Zero out the margins, making the Locator an exact clone of the PDA screen
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                    rect.anchoredPosition = Vector2.zero;
                    rect.localPosition = Vector3.zero;

                    CanvasGroup localGroup = _locatorContent.AddComponent<CanvasGroup>();
                    localGroup.alpha = 1f;
                    localGroup.interactable = true;
                    localGroup.blocksRaycasts = true;

                    _uiController = _locatorContent.AddComponent<LocatorUiController>();

                    Font pdaFont = __instance.backButtonText != null ? __instance.backButtonText.font : null;
                    _uiController.InitializeMenu(pdaFont);
                }

                // Step B: Permanently disable the original empty screenshot canvas
                if (__instance.tabGallery != null)
                {
                    __instance.tabGallery.gameObject.SetActive(false);
                }

                // Step C: Activate our orange Locator control menu
                if (_locatorContent != null) _locatorContent.SetActive(true);
                if (_uiController != null) _uiController.OnTabOpened();

                Debug.LogWarning("[GPS-UI] Locator screen successfully deployed. Public UiController reference is active.");
            }
            else
            {
                // If the player switched to another PDA tab (Inventory, Signals, Map) —
                // forcefully collapse the lists in memory before deactivating the screen!
                if (_uiController != null)
                {
                    _uiController.OnTabClosed();
                }

                // If the player switched to another tab (Inventory, Signals, Map) — kill our screen
                if (_locatorContent != null && _locatorContent.activeSelf)
                {
                    _locatorContent.SetActive(false);
                }
            }
        }
    }

    // ====================================================================
    // MAIN FIXED LOCATOR INTERFACE CONTROLLER
    // ====================================================================
    public class LocatorUiController : MonoBehaviour
    {
        private static LocatorUiController _instance;

        private CustomButtonDropdown _searchDropdownController;
        private CustomButtonDropdown _modeDropdownController;

        private Slider _radiusSlider;
        private Text _radiusValueText;

        public void InitializeMenu(Font gameFont)
        {
            _instance = this;
            BuildInterface(gameFont);
        }

        private void BuildInterface(Font gameFont)
        {
            if (gameFont == null) gameFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // ====================================================================
            // PHYSICAL SHIELD HAS BEEN EXAGGERATED AND REMOVED!
            // There are no more background button GameObjects overlapping the toolbar.
            // The top PDA tabs are natively freed and will work perfectly.
            // ====================================================================

            CreateTextElement("Header", Lang.Get("Locator.Locator_PDA_Tab.Header"), new Vector2(-180f, 250f), 24, new Color(1f, 0.57f, 0f, 1f), gameFont);

            // ROW 1: SEARCH TARGET SELECTION
            CreateTextElement("DropdownLabel", Lang.Get("Locator.Locator_PDA_Tab.DropdownLabel"), new Vector2(-180f, 185f), 15, Color.white, gameFont);
            GameObject searchDropdownObj = CreateCustomButtonDropdown("SearchDropdown", new Vector2(-180f, 145f), new Vector2(350f, 32f), gameFont);
            _searchDropdownController = searchDropdownObj.GetComponent<CustomButtonDropdown>();
            _searchDropdownController.onValueChanged = (index) =>
            {
                if (index < _searchDropdownController.options.Count)
                {
                    Initializer.Config.LastSelectedSearchType = _searchDropdownController.options[index];
                    Debug.LogWarning($"[GPS-UI] Locator search focus changed to: {Initializer.Config.LastSelectedSearchType}. Selection saved.");
                }
            };

            // ROW 2: SEARCH RADIUS CONFIGURATION
            CreateTextElement("SliderLabel", Lang.Get("Locator.Locator_PDA_Tab.SliderLabel"), new Vector2(-180f, 75f), 15, Color.white, gameFont);
            _radiusSlider = CreateStandardSlider("RadiusSlider", new Vector2(-180f, 40f), new Vector2(350f, 20f));

            float startRadius = Initializer.Config.LocatorSearchRadius;
            _radiusValueText = CreateTextElement("RadiusValue", startRadius == -1f ? Lang.Get("Locator.Msg.Unlimit") : $"{Mathf.RoundToInt(startRadius)}{Lang.Get("Locator.Msg.MeterSygn")}", new Vector2(-50f, 75f), 15, new Color(1f, 0.57f, 0f, 1f), gameFont);

            _radiusSlider.minValue = -1f;
            _radiusSlider.maxValue = 999f;
            _radiusSlider.wholeNumbers = false;
            _radiusSlider.value = startRadius;
            _radiusSlider.onValueChanged.AddListener((val) =>
            {
                // Player started moving the slider — forcefully close the dropdowns!
                CollapseAllDropdowns();

                Initializer.Config.LocatorSearchRadius = val;
                _radiusValueText.text = val == -1f ? Lang.Get("Locator.Msg.Unlimit") : $"{Mathf.RoundToInt(val)}{Lang.Get("Locator.Msg.MeterSygn")}";
            });

            // ROW 3: MARKER WORKING MODE
            CreateTextElement("ModeLabel", Lang.Get("Locator.Locator_PDA_Tab.ModeLabel"), new Vector2(-180f, -30f), 15, Color.white, gameFont);
            GameObject modeDropdownObj = CreateCustomButtonDropdown("ModeDropdown", new Vector2(-180f, -70f), new Vector2(350f, 32f), gameFont);
            _modeDropdownController = modeDropdownObj.GetComponent<CustomButtonDropdown>();

            _modeDropdownController.ClearOptions();
            _modeDropdownController.AddOptions(LocatorConfigConstants.ModeLabels.ToList());
            _modeDropdownController.value = (int)Initializer.Config.CurrentScannerMode;
            if (_modeDropdownController.captionText != null && _modeDropdownController.options.Count > _modeDropdownController.value)
            {
                _modeDropdownController.captionText.text = _modeDropdownController.options[_modeDropdownController.value];
            }
            _modeDropdownController.onValueChanged = (index) =>
            {
                Initializer.Config.CurrentScannerMode = (ScannerMode)index;
            };

            // Text help block on the right
            CreateTextElement("DescTitle", Lang.Get("Locator.Locator_PDA_Tab.DescTitle"), new Vector2(220f, 185f), 16, new Color(1f, 0.57f, 0f, 1f), gameFont);
            CreateTextElement("DescLine1", Lang.Get("Locator.Locator_PDA_Tab.DescLine1"), new Vector2(220f, 145f), 14, Color.gray, gameFont);
            CreateTextElement("DescLine2", Lang.Get("Locator.Locator_PDA_Tab.DescLine2"), new Vector2(220f, 110f), 14, Color.gray, gameFont);
            CreateTextElement("DescLine3", Lang.Get("Locator.Locator_PDA_Tab.DescLine3"), new Vector2(220f, 75f), 14, Color.gray, gameFont);
            CreateTextElement("DescLine4", Lang.Get("Locator.Locator_PDA_Tab.DescLine4"), new Vector2(220f, 40f), 14, Color.gray, gameFont);
            CreateTextElement("DescLine5", Lang.Get("Locator.Locator_PDA_Tab.DescLine5"), new Vector2(220f, 5f), 14, Color.gray, gameFont);
            CreateTextElement("DescLine6", Lang.Get("Locator.Locator_PDA_Tab.DescLine6"), new Vector2(220f, -30f), 14, Color.gray, gameFont);

            UpdateSearchDropdownOptions();
        }

        public void OnTabOpened()
        {
            // Every time the Locator tab is opened, we guarantee that the lists are initially CLOSED!
            CollapseAllDropdowns();

            if (_radiusSlider != null)
            {
                _radiusSlider.value = Initializer.Config.LocatorSearchRadius;
                if (_radiusValueText != null)
                {
                    _radiusValueText.text = _radiusSlider.value == -1f ? Lang.Get("Locator.Msg.Unlimit") : $"{Mathf.RoundToInt(_radiusSlider.value)}{Lang.Get("Locator.Msg.MeterSygn")}";
                }
            }
            if (_modeDropdownController != null)
            {
                _modeDropdownController.value = (int)Initializer.Config.CurrentScannerMode;
                if (_modeDropdownController.captionText != null && _modeDropdownController.options.Count > _modeDropdownController.value)
                {
                    _modeDropdownController.captionText.text = _modeDropdownController.options[_modeDropdownController.value];
                }
            }
            UpdateSearchDropdownOptions();

            // Restore the selection cursor focus to the element that was saved to disk!
            if (_searchDropdownController != null)
            {
                int savedIndex = _searchDropdownController.options.FindIndex(option => option == Initializer.Config.LastSelectedSearchType);
                if (savedIndex != -1)
                {
                    _searchDropdownController.value = savedIndex;
                    if (_searchDropdownController.captionText != null)
                    {
                        _searchDropdownController.captionText.text = _searchDropdownController.options[savedIndex];
                    }
                }
            }
        }

        // Called when the player switches to another tab or closes the PDA
        public void OnTabClosed()
        {
            CollapseAllDropdowns();
        }

        // Helper method to close both lists simultaneously
        public void CollapseAllDropdowns()
        {
            if (_searchDropdownController != null) _searchDropdownController.Collapse();
            if (_modeDropdownController != null) _modeDropdownController.Collapse();
        }

        public void RefreshFoundTargets(HashSet<string> dynamicNames)
        {
            if (Initializer.Config == null || Initializer.Config.SavedSearchTypes == null) return;

            int reservedCount = LocatorConfigConstants.SavedSearchTypesReserved;

            // ====================================================================
            // STEP 1: CACHING BASIC MACRO-MODES AND THEIR WEIGHTS
            // Collect a priority hash-map for the first N reserved elements.
            // ====================================================================
            Dictionary<string, int> reservedWeights = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < reservedCount; i++)
            {
                if (i < Initializer.Config.SavedSearchTypes.Count)
                {
                    string modeName = Initializer.Config.SavedSearchTypes[i];
                    reservedWeights[modeName] = i; // Index 0 -> Weight 0, Index i -> Weight i
                }
            }

            // 2. MEASURE THE OLD VOLUME (Basic modes are already inside uniqueNames!)
            HashSet<string> uniqueNames = new HashSet<string>(Initializer.Config.SavedSearchTypes, StringComparer.OrdinalIgnoreCase);
            int oldElementsCount = uniqueNames.Count;

            // 3. MERGE THE CURRENT CACHE WITH NEW FINDINGS FROM THE WATER
            uniqueNames.UnionWith(dynamicNames);

            // DISK OPTIMIZATION: Redundant foreach loop removed!
            // If after UnionWith the hash-set size hasn't changed — exit immediately.
            if (uniqueNames.Count == oldElementsCount)
            {
                return;
            }

            string _typeCreature = Lang.Get("Locator.Cfg.LocatorSearchTypeCreature");
            string _typeResource = Lang.Get("Locator.Cfg.LocatorSearchTypeResource");
            string _typeFragment = Lang.Get("Locator.Cfg.LocatorSearchTypeFragment");
            string _typeEnvironment = Lang.Get("Locator.Cfg.LocatorSearchTypeEnvironment");
            string _typeTech = Lang.Get("Locator.Cfg.LocatorSearchTypeTech");

            Debug.LogWarning($"[GPS-OPTIMIZATION] New category found! Updating list from {oldElementsCount} to {uniqueNames.Count}.");

            // Update the list in the configuration's RAM
            Initializer.Config.SavedSearchTypes.Clear();
            Initializer.Config.SavedSearchTypes.AddRange(uniqueNames);

            // ====================================================================
            // 4. OPTIMIZED CATEGORICAL SORTING WITH O(1) WEIGHT
            // ====================================================================
            Initializer.Config.SavedSearchTypes.Sort((a, b) =>
            {
                int GetGroupWeight(string str)
                {
                    if (reservedWeights.TryGetValue(str, out int weight))
                    {
                        return weight; // Priority weights: 0, 1, 2...
                    }

                    int j = 0;
                    if (str.StartsWith($"{_typeEnvironment}:", StringComparison.OrdinalIgnoreCase)) return reservedCount + j;
                    j++;
                    if (str.StartsWith($"{_typeResource}:", StringComparison.OrdinalIgnoreCase)) return reservedCount + j;
                    j++;
                    if (str.StartsWith($"{_typeFragment}:", StringComparison.OrdinalIgnoreCase)) return reservedCount + j;
                    j++;
                    if (str.StartsWith($"{_typeCreature}:", StringComparison.OrdinalIgnoreCase)) return reservedCount + j;
                    j++;

                    return reservedCount + j;
                }

                int weightA = GetGroupWeight(a);
                int weightB = GetGroupWeight(b);

                if (weightA != weightB)
                {
                    return weightA.CompareTo(weightB);
                }

                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });

            // 5. Write the updated structured config to the hard drive
            Initializer.Config.Save();

            // At the very end of the method, redraw the list WITHOUT any _instance checks:
            this.UpdateSearchDropdownOptions();
        }

        private void UpdateSearchDropdownOptions()
        {
            if (Initializer.Config == null || Initializer.Config.SavedSearchTypes == null || _searchDropdownController == null) return;

            _searchDropdownController.ClearOptions();
            _searchDropdownController.AddOptions(Initializer.Config.SavedSearchTypes);
        }

        private GameObject CreateCustomButtonDropdown(string name, Vector2 localPos, Vector2 size, Font font)
        {
            Sprite whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

            // 1. Main plate-button
            GameObject mainButtonObj = new GameObject(name, typeof(RectTransform), typeof(Button), typeof(Image));
            mainButtonObj.transform.SetParent(transform, false);
            mainButtonObj.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);

            RectTransform mainRect = mainButtonObj.GetComponent<RectTransform>();
            mainRect.anchorMin = new Vector2(0.5f, 0.5f); mainRect.anchorMax = new Vector2(0.5f, 0.5f);
            mainRect.pivot = new Vector2(0.5f, 0.5f); mainRect.sizeDelta = size;

            Image mainImg = mainButtonObj.GetComponent<Image>();
            mainImg.sprite = whiteSprite;
            mainImg.color = new Color(0.04f, 0.04f, 0.04f, 0.88f);
            mainImg.raycastTarget = true;

            Button mainButton = mainButtonObj.GetComponent<Button>();

            // Current selection text (Label)
            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObj.transform.SetParent(mainButtonObj.transform, false);
            RectTransform labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(14f, 0f); labelRect.offsetMax = new Vector2(-30f, 0f);

            Text labelText = labelObj.GetComponent<Text>();
            labelText.font = font; labelText.text = ""; labelText.fontSize = 14;
            labelText.color = Color.white; labelText.alignment = TextAnchor.MiddleLeft;

            // Arrow on the right ▼
            GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(Text));
            arrowObj.transform.SetParent(mainButtonObj.transform, false);
            RectTransform arrowRect = arrowObj.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(1f, 0.5f); arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.sizeDelta = new Vector2(25f, 25f); arrowRect.localPosition = new Vector3(size.x / 2f - 15f, 0f, 0f);
            Text arrowText = arrowObj.GetComponent<Text>();
            arrowText.font = font; arrowText.text = "▼"; arrowText.fontSize = 12;
            arrowText.color = new Color(1f, 0.57f, 0f, 1f); arrowText.alignment = TextAnchor.MiddleCenter;

            // 2. Expansion window (Template) with a solid white background
            GameObject templateObj = new GameObject("Template", typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            templateObj.transform.SetParent(mainButtonObj.transform, false);
            templateObj.transform.localPosition = new Vector3(0f, -(size.y / 2f) - 2f, 0f);

            RectTransform templateRect = templateObj.GetComponent<RectTransform>();
            templateRect.anchorMin = new Vector2(0f, 0f); templateRect.anchorMax = new Vector2(1f, 0f);
            templateRect.pivot = new Vector2(0.5f, 1f); templateRect.sizeDelta = new Vector2(0f, 180f);

            Image templateBg = templateObj.GetComponent<Image>();
            templateBg.sprite = whiteSprite;
            templateBg.color = new Color(1f, 1f, 1f, 1f); // 100% Solid white background
            templateBg.raycastTarget = true;

            // Viewport
            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(Mask), typeof(Image));
            viewportObj.transform.SetParent(templateObj.transform, false);
            RectTransform viewRect = viewportObj.GetComponent<RectTransform>();
            viewRect.anchorMin = Vector2.zero; viewRect.anchorMax = Vector2.one;
            viewRect.offsetMin = Vector2.zero; viewRect.offsetMax = new Vector2(-15f, 0f);
            viewportObj.GetComponent<Mask>().showMaskGraphic = false;
            viewportObj.GetComponent<Image>().sprite = whiteSprite;

            // Content container
            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentObj.transform.SetParent(viewportObj.transform, false);
            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f); contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f); contentRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = contentObj.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = false; vlg.childForceExpandWidth = true;
            vlg.spacing = 2f;

            // Full vertical Scrollbar
            GameObject scrollbarObj = new GameObject("Scrollbar", typeof(RectTransform), typeof(Scrollbar), typeof(Image));
            scrollbarObj.transform.SetParent(templateObj.transform, false);
            RectTransform scrollbarRect = scrollbarObj.GetComponent<RectTransform>();
            scrollbarRect.anchorMin = new Vector2(1f, 0f); scrollbarRect.anchorMax = new Vector2(1f, 1f);
            scrollbarRect.pivot = new Vector2(1f, 0.5f); scrollbarRect.sizeDelta = new Vector2(15f, 0f);

            scrollbarObj.GetComponent<Image>().sprite = whiteSprite;
            scrollbarObj.GetComponent<Image>().color = new Color(0.88f, 0.88f, 0.88f, 1f);
            scrollbarObj.GetComponent<Image>().raycastTarget = true;

            Scrollbar scrollbar = scrollbarObj.GetComponent<Scrollbar>();
            GameObject scrollHandle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            scrollHandle.transform.SetParent(scrollbarObj.transform, false);

            // FIXED BLOCK:
            RectTransform hRect = scrollHandle.GetComponent<RectTransform>();
            hRect.sizeDelta = Vector2.zero;

            scrollHandle.GetComponent<Image>().sprite = whiteSprite;
            scrollHandle.GetComponent<Image>().color = new Color(1f, 0.57f, 0f, 1f);
            scrollHandle.GetComponent<Image>().raycastTarget = true;

            scrollbar.handleRect = hRect;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            ScrollRect scrollRect = templateObj.GetComponent<ScrollRect>();
            scrollRect.viewport = viewRect; scrollRect.content = contentRect;
            scrollRect.horizontal = false; scrollRect.vertical = true;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            templateObj.SetActive(false);

            // ====================================================================
            // SLIDER OVERLAP BUG FIX:
            // When the player clicks the plate, we forcefully move the ENTIRE
            // dropdown list object to the bottom of the hierarchy via SetAsLastSibling()!
            // This guarantees the white window will pop to the foreground,
            // visually cover the slider and start perfectly intercepting mouse clicks.
            // ====================================================================
            mainButton.onClick.AddListener(() =>
            {
                bool isAlreadyOpen = templateObj.activeSelf;
                bool willOpen = !templateObj.activeSelf;

                if (willOpen)
                {
                    // ====================================================================
                    // FIXED (Mutual closing):
                    // Before opening itself, we forcefully ask the controller
                    // to close A L L other lists on screen! Now they will never open together.
                    // ====================================================================
                    CollapseAllDropdowns();

                    mainButtonObj.transform.SetAsLastSibling();
                }

                templateObj.SetActive(willOpen);
                Debug.LogWarning($"[GPS-CUSTOM-UI] Toggling list visibility [{name}]. State: {willOpen}");
            });

            CustomButtonDropdown controller = mainButtonObj.AddComponent<CustomButtonDropdown>();
            controller.captionText = labelText;
            controller.templateObject = templateObj;
            controller.contentRoot = contentRect;
            controller.globalFont = font;

            return mainButtonObj;
        }

        private Slider CreateStandardSlider(string name, Vector2 localPos, Vector2 size)
        {
            Sprite whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

            GameObject sliderObj = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderObj.transform.SetParent(transform, false);
            sliderObj.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            sliderObj.GetComponent<RectTransform>().sizeDelta = size;
            Slider slider = sliderObj.GetComponent<Slider>();

            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one; bgRect.sizeDelta = Vector2.zero;
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.sprite = whiteSprite; bgImg.color = new Color(0.12f, 0.12f, 0.12f, 1f);
            bgImg.raycastTarget = true;

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = Vector2.zero; fillAreaRect.anchorMax = Vector2.one; fillAreaRect.sizeDelta = new Vector2(-15f, 0f);

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fillRect = fill.GetComponent<RectTransform>(); fillRect.sizeDelta = Vector2.zero;
            Image fillImg = fill.GetComponent<Image>(); fillImg.sprite = whiteSprite; fillImg.color = new Color(1f, 0.57f, 0f, 1f);
            fillImg.raycastTarget = false;

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero; handleAreaRect.anchorMax = Vector2.one; handleAreaRect.sizeDelta = new Vector2(-15f, 0f);

            GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            RectTransform handleRect = handle.GetComponent<RectTransform>(); handleRect.sizeDelta = new Vector2(15f, 0f);
            Image handleImg = handle.GetComponent<Image>(); handleImg.sprite = whiteSprite; handleImg.color = Color.white;
            handleImg.raycastTarget = true;

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;

            // ====================================================================
            // CONTROLLER INJECTION:
            // We attach our button and mouse wheel control script directly to the slider!
            // Thanks to this, the slider will come alive for Subnautica's keyboard and gamepad.
            // ====================================================================
            sliderObj.AddComponent<CustomSliderController>();

            return slider;
        }

        private Text CreateTextElement(string name, string content, Vector2 localPos, int fontSize, Color color, Font font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);

            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 0.5f); r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(400f, 40f);
            r.localPosition = new Vector3(localPos.x, localPos.y, 0f);

            Text txt = go.GetComponent<Text>();
            txt.font = font; txt.text = content; txt.fontSize = fontSize; txt.color = color;
            txt.alignment = TextAnchor.MiddleLeft;

            // ====================================================================
            // SOLUTION TO PROBLEM 1 (Click on text):
            // Disable mouse ray interception for the letters. Text becomes "ghost-like".
            // Clicks on labels now travel unobstructed to the background shield
            // and instantly collapse the dropdowns!
            // ====================================================================
            txt.raycastTarget = false;

            return txt;
        }
    }

    // ====================================================================
    // CUSTOM DROPDOWN LIST CONTROLLER ON BUTTONS (100% CLICKABILITY)
    // ====================================================================
    public class CustomButtonDropdown : MonoBehaviour
    {
        public Text captionText;
        public GameObject templateObject;
        public Transform contentRoot;
        public Font globalFont;

        private ScrollRect _scrollRect;
        private Scrollbar _scrollbar;

        public List<string> options = new List<string>();
        public int value = 0;
        public Action<int> onValueChanged;

        private readonly float ButtonScrollSpeedElementsPerSecond = 12f;
        private readonly float CustomMouseWheelSensitivity = 25f;

        private void Start()
        {
            if (templateObject != null)
            {
                _scrollRect = templateObject.GetComponent<ScrollRect>();
                _scrollbar = templateObject.GetComponentInChildren<Scrollbar>();

                if (_scrollRect != null)
                {
                    // Native mouse wheel acceleration via the Unity engine!
                    _scrollRect.scrollSensitivity = CustomMouseWheelSensitivity;
                    Debug.LogWarning($"[GPS-SCROLL] Native ScrollRect sensitivity successfully accelerated to: {_scrollRect.scrollSensitivity}");
                }
            }
        }

        // ====================================================================
        // FEATURE 2: SMOOTH AUTO-SCROLLING WHILE HOLDING KEYS
        // ====================================================================
        private void Update()
        {
            // Script is only active when the white list window is physically expanded on screen
            if (templateObject == null || !templateObject.activeSelf || _scrollbar == null || options.Count <= 1) return;

            // 1. AUTO-SCROLL FEATURE WITH W/S KEYS (Your previous working code)
            float scrollDirection = 0f;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) scrollDirection = 1f;
            else if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) scrollDirection = -1f;

            if (scrollDirection != 0f)
            {
                float stepPerItem = 1f / (options.Count - 1);
                float frameScrollAmount = stepPerItem * ButtonScrollSpeedElementsPerSecond * Time.deltaTime * scrollDirection;
                _scrollbar.value = Mathf.Clamp01(_scrollbar.value + frameScrollAmount);
            }

            // ====================================================================
            // 2. SYSTEM RAYCAST CONTROLLER FOR MISSED CLICKS AND DOUBLE TRIGGERING
            // ====================================================================
            if (Input.GetMouseButtonDown(0))
            {
                bool clickedInsideDropdownItems = false;
                bool clickedOnMainButton = false;

                if (EventSystem.current != null)
                {
                    PointerEventData pointerData = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
                    List<RaycastResult> raycastResults = new List<RaycastResult>();

                    // Physically punch through the screen with a laser beam, collecting all uGUI elements under the mouse
                    EventSystem.current.RaycastAll(pointerData, raycastResults);

                    foreach (RaycastResult result in raycastResults)
                    {
                        if (result.gameObject == null) continue;

                        string objName = result.gameObject.name;

                        // SCENARIO A: Click on the main plate (button) of our list!
                        if (result.gameObject == gameObject)
                        {
                            clickedOnMainButton = true;
                            break;
                        }

                        // SCENARIO B: Click inside the expanded window (on Item_ row buttons, scrollbar or handle)
                        if (objName.StartsWith("Item_", StringComparison.OrdinalIgnoreCase) ||
                            objName.Contains("Scrollbar") ||
                            objName.Contains("Handle") ||
                            objName == "Template")
                        {
                            clickedInsideDropdownItems = true;
                            break;
                        }
                    }
                }

                // ====================================================================
                // LOGICAL WINDOW COLLAPSING BY RESPONSIBILITY ZONES:
                // ====================================================================
                if (clickedOnMainButton)
                {
                    // YOUR SUGGESTION: Player clicked directly on the list button!
                    // We IMMEDIATELY exit the Update() method, allowing the native button
                    // mainButton.onClick to collapse the window cleanly, correctly and without conflicts!
                    return;
                }

                if (clickedInsideDropdownItems)
                {
                    // Player clicked a row button (selecting a scan target) or is moving the scrollbar.
                    // We don't interfere, allowing the row button to normally apply the selected resource.
                    return;
                }

                // If clickedOnMainButton == false AND clickedInsideDropdownItems == false —
                // this mathematically means the mouse clicked "outside" (on top PDA tabs,
                // on the radius slider or flew past the tablet frame into the water).
                // Only in this case does Update() take over and cleanly close the window in RAM!
                Collapse();
                Debug.LogWarning($"[GPS-GLOBAL-FIX] Physical click outside windows. List [{gameObject.name}] successfully collapsed in RAM.");
            }
        }

        public void ClearOptions()
        {
            options.Clear();
            if (contentRoot != null)
            {
                foreach (Transform child in contentRoot)
                {
                    if (child != null && child.gameObject != null)
                    {
                        UnityEngine.Object.Destroy(child.gameObject);
                    }
                }
            }
        }

        public void AddOptions(List<string> newOptions)
        {
            options.AddRange(newOptions);

            if (value >= options.Count) value = 0;
            if (options.Count > 0 && captionText != null)
            {
                captionText.text = options[value];
            }

            Sprite whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

            // Generate physical buttons for each row of our white list
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                string labelText = options[i];

                GameObject itemBtnObj = new GameObject($"Item_{index}", typeof(RectTransform), typeof(Button), typeof(Image));
                itemBtnObj.transform.SetParent(contentRoot, false);

                RectTransform itemRect = itemBtnObj.GetComponent<RectTransform>();
                itemRect.sizeDelta = new Vector2(0f, 30f);

                Image btnImg = itemBtnObj.GetComponent<Image>();
                btnImg.sprite = whiteSprite;
                btnImg.color = Color.clear;
                btnImg.raycastTarget = true;

                Button btn = itemBtnObj.GetComponent<Button>();

                ColorBlock colors = btn.colors;
                colors.normalColor = Color.clear;
                colors.highlightedColor = new Color(1f, 0.57f, 0f, 0.25f); // Orange highlight on mouse hover
                colors.pressedColor = new Color(1f, 0.57f, 0f, 0.5f);
                btn.colors = colors;

                GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(Text));
                textObj.transform.SetParent(itemBtnObj.transform, false);
                RectTransform textRect = textObj.GetComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(15f, 0f); textRect.offsetMax = Vector2.zero;

                Text txt = textObj.GetComponent<Text>();
                txt.font = globalFont;
                txt.text = labelText;
                txt.fontSize = 14;
                txt.color = Color.black; // Black text
                txt.alignment = TextAnchor.MiddleLeft;

                btn.onClick.AddListener(() =>
                {
                    value = index;
                    if (captionText != null) captionText.text = options[index];
                    if (templateObject != null) templateObject.SetActive(false);

                    onValueChanged?.Invoke(index);
                    Debug.LogWarning($"[GPS-CUSTOM-UI] Player successfully selected item: {labelText} (Index: {index})");
                });
            }

            if (contentRoot != null)
            {
                RectTransform contentRect = contentRoot.GetComponent<RectTransform>();
                contentRect.sizeDelta = new Vector2(0f, options.Count * 32f);
            }
        }

        public void Collapse()
        {
            if (templateObject != null && templateObject.activeSelf)
            {
                templateObject.SetActive(false);
                Debug.LogWarning($"[GPS-CUSTOM-UI] List [{gameObject.name}] forcefully collapsed.");
            }
        }
    }

    // Inherit from IScrollHandler so the slider can catch the mouse wheel directly!
    public class CustomSliderController : MonoBehaviour, IScrollHandler
    {
        private Slider _slider;

        private readonly float ContinuousScrollSpeed = 100f;
        private readonly float MouseWheelStep = 10f;

        // Timer for tracking key hold
        private float _holdTimer = 0f;
        private readonly float HoldDelayThreshold = 0.25f; // 0.25 second delay before enabling fast-forward

        private void Awake()
        {
            _slider = GetComponent<Slider>();

            // IMPORTANT: Disable hardware wholeNumbers so the slider smoothly
            // glides along fractional micro-coordinates when holding keys at 200m/s!
            if (_slider != null)
            {
                _slider.wholeNumbers = false;
            }
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_slider == null) return;

            // Mouse wheel still steps in nice fixed 10m chunks
            float change = eventData.scrollDelta.y * MouseWheelStep;
            _slider.value = Mathf.Clamp(_slider.value + change, _slider.minValue, _slider.maxValue);
        }

        private void Update()
        {
            if (_slider == null || !gameObject.activeInHierarchy) return;

            float direction = 0f;

            // Direction of movement
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) direction = 1f;
            else if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) direction = -1f;

            // 1. SINGLE PRESS TRIGGER: Fires STRICTLY on the first frame of the click
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                _slider.value = Mathf.Clamp(_slider.value + 1f, _slider.minValue, _slider.maxValue);
                _holdTimer = 0f; // Reset timer for a new check
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                _slider.value = Mathf.Clamp(_slider.value - 1f, _slider.minValue, _slider.maxValue);
                _holdTimer = 0f;
            }

            // 2. KEY HOLD SYSTEM:
            if (direction != 0f)
            {
                // Accumulate the key hold time by the player
                _holdTimer += Time.deltaTime;

                // Fast-forward will activate ONLY if the key is held longer than 0.25 sec!
                if (_holdTimer >= HoldDelayThreshold)
                {
                    float frameChangeAmount = direction * ContinuousScrollSpeed * Time.deltaTime;
                    _slider.value = Mathf.Clamp(_slider.value + frameChangeAmount, _slider.minValue, _slider.maxValue);
                }
            }
            else
            {
                // Player fully released all keys — reset the timer
                _holdTimer = 0f;
            }
        }
    }
}