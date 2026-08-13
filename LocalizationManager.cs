using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using LitJson;
using HarmonyLib;
using UnityEngine.SceneManagement;
using Locator;
using static OVRHaptics;
using SMLHelper.V2.Json;
using SMLHelper.V2.Options;
using SMLHelper.V2.Handlers;

public static class Lang
{
    // Наш собственный независимый кэш для раннего этапа загрузки
    private static Dictionary<string, string> _earlyCache = new Dictionary<string, string>();
    private static string LangFolder => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "lang");

    /// <summary>
    /// Сверхранняя загрузка файла. Вызывается ПЕРВОЙ строкой в методе Patch()
    /// </summary>
    public static void Preload()
    {
        try
        {
            string path = Path.Combine(LangFolder, "English.json");

            if (File.Exists(path))
            {
                string jsonText = File.ReadAllText(path);
                _earlyCache = JsonMapper.ToObject<Dictionary<string, string>>(jsonText);
                UnityEngine.Debug.Log("[GPS-PRE-PATCH] Lang.Preload: Early localization cache preloaded successfully.");
            }
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError($"[GPS-PRE-PATCH] Error: Lang.Preload: Failed to preload early localization: {ex.Message}");
        }
    }

    /// <summary>
    /// Универсальный метод получения строки. Безопасен в ЛЮБОЙ ТУЧКЕ ТАЙМЛАЙНА.
    /// </summary>
    public static string Get(string key)
    {
        // ЕСЛИ ИГРА ЕЩЕ НЕ ПРОГРУЗИЛАСЬ: берем строку из нашего раннего кэша
        if (Language.main == null)
        {
            if (_earlyCache != null && _earlyCache.TryGetValue(key, out string earlyValue))
            {
                return earlyValue;
            }
            return key; // Если ключа нет, возвращаем сам ключ как откат
        }

        // ЕСЛИ ИГРА УЖЕ ПРОГРУЗИЛАСЬ: используем штатный метод Subnautica
        return Language.main.Get(key);
    }
}

public static class LocalizationManager
{
    private static string LangFolder => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "lang");
    private static bool _isSubscribedToMenuChange = false;
    private static string _сurrentLanguage = null;
    private static bool _OnSceneLoadedDone = false;

    public static void Initialize()
    {
        UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.Initialize ...");
        // Подписываемся на загрузку сцены. Это статический метод Unity, он безопасен на старте.
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        //UnityEngine.Debug.Log($"[GPS-PATCH] LocalizationManager.OnSceneLoaded scene.name: {scene.name} Language.main != null {Language.main != null} ...");

        if (!_OnSceneLoadedDone)
        {
            UnityEngine.Debug.Log($"[GPS-PATCH] LocalizationManager.OnSceneLoaded: '{scene.name}' scene loaded. Injecting localization..."); ;

            _OnSceneLoadedDone = true;

            // 1. Загружаем строки локализации
            LoadCurrentLanguage();

            if (Initializer.Config != null)
            {
                UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.OnSceneLoaded: updating Initializer.Config ...");

                if (string.IsNullOrEmpty(Initializer.Config.LastSelectedSearchType))
                {
                    UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.OnSceneLoaded: updating Initializer.Config.LastSelectedSearchType ...");
                    Initializer.Config.LastSelectedSearchType = LocatorConfigConstants.BaseSavedSearchTypes[0];
                }

                if (Initializer.Config.SavedSearchTypes == null || Initializer.Config.SavedSearchTypes.Count == 0)
                {
                    UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.OnSceneLoaded: updating Initializer.Config.SavedSearchTypes ...");
                    Initializer.Config.SavedSearchTypes = new List<string>(LocatorConfigConstants.BaseSavedSearchTypes);
                }
            }

            // 2. Безопасно подписываемся на смену языка через экземпляр .main,
            // но только ОДИН раз, чтобы не дублировать подписку при перезаходах в меню
            if (!_isSubscribedToMenuChange && Language.main != null)
            {
                // ИСПОЛЬЗУЕМ Language.main ВМЕСТО класса Language
                Language.main.OnLanguageChanged += OnLanguageChangedInMenu;
                _isSubscribedToMenuChange = true;
                UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.OnSceneLoaded: Successfully subscribed to runtime language changes.");
            }
        }
    }

    private static void OnLanguageChangedInMenu()
    {
        if (_сurrentLanguage != Language.main.GetCurrentLanguage())
        {
            UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.OnLanguageChangedInMenu: Language changed via options menu. Re-injecting...");
            LoadCurrentLanguage();

            if (Initializer.Config != null)
            {
                Initializer.Config.LastSelectedSearchType = LocatorConfigConstants.BaseSavedSearchTypes[0];
                Initializer.Config.SavedSearchTypes = new List<string>(LocatorConfigConstants.BaseSavedSearchTypes);
                Initializer.Config.Save();

                //ErrorMessage.AddMessage("<size=28><b><color=#ff0000ff>[ATTENTION]</color></b></size> " +
                //        $"<size=24>{Lang.Get("Locator.Msg.EnableMods")}</size>");
            }
        }
    }

    private static void LoadCurrentLanguage()
    {
        UnityEngine.Debug.Log("[GPS-PATCH] LocalizationManager.LoadCurrentLanguage started ...");

        if (Language.main == null) return;

        LoadLanguageFile("English");

        _сurrentLanguage = Language.main.GetCurrentLanguage();
        if (_сurrentLanguage != "English")
        {
            LoadLanguageFile(_сurrentLanguage);
        }
    }

    private static void LoadLanguageFile(string language)
    {
        UnityEngine.Debug.Log($"[GPS-PATCH] LocalizationManager.LoadLanguageFile: {language} started ...");

        string path = Path.Combine(LangFolder, language + ".json");
        if (!File.Exists(path)) return;

        try
        {
            string jsonText = File.ReadAllText(path);
            JsonData jsonData = JsonMapper.ToObject(jsonText);

            foreach (string key in jsonData.Keys)
            {
                //gameStrings[key] = (string)jsonData[key];
                LanguageHandler.SetLanguageLine(key, (string)jsonData[key]);
                UnityEngine.Debug.Log($"[GPS-PATCH] LocalizationManager.LoadLanguageFile: set {key}: {(string)jsonData[key]}");
            }
            UnityEngine.Debug.Log($"[GPS-PATCH] LocalizationManager.LoadLanguageFile: {path} passed");
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError($"[GPS-PATCH] Error: LocalizationManager.LoadLanguageFile: error reading {language}.json: {ex.Message}");
        }
    }
}
