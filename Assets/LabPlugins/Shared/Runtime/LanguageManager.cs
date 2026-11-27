using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;
using UnityEngine.UI;

/// <summary>
/// Application-wide localization service. It is created before the first scene,
/// follows the device language, persists across scenes and also localizes legacy
/// text objects which do not yet have a Localized component.
/// </summary>
[Preserve]
public class LanguageManager : MonoBehaviour
{
    public static LanguageManager Instance { get; private set; }

    private readonly Dictionary<string, Dictionary<string, string>> allLocalizedTexts =
        new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> sourceTextToKey =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private Dictionary<string, string> localizedText = new Dictionary<string, string>();
    private string dataAsJson;
    private bool isReady;

    public string currentLanguage { get; private set; }
    public event Action OnLanguageChanged;

    public string ReplyLanguageInstruction
    {
        get
        {
            string lang = string.IsNullOrEmpty(currentLanguage) ? "zh" : NormalizeLanguageCode(currentLanguage);
            if (lang == "en")
                return "Please reply in English.";
            if (lang == "zt")
                return "請使用繁體中文回覆。";
            return "请使用简体中文回复。";
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<LanguageManager>() != null)
            return;

        GameObject host = new GameObject("LanguageManager");
        host.AddComponent<LanguageManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        StartCoroutine(LoadJSONFromFile());
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (isReady)
            StartCoroutine(LocalizeSceneAfterLoad(scene));
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus || !isReady)
            return;

        string deviceLanguage = GetLanguageCode(Application.systemLanguage);
        if (!string.Equals(deviceLanguage, currentLanguage, StringComparison.OrdinalIgnoreCase))
            LoadLanguage(deviceLanguage);
    }

    private IEnumerator LocalizeSceneAfterLoad(Scene scene)
    {
        LocalizeSceneTexts(scene);
        yield return null;
        LocalizeSceneTexts(scene);
    }

    private string GetLanguageCode(SystemLanguage language)
    {
        string cultureName = GetPlatformLocaleName();
        Debug.Log("System locale detected: " + cultureName + " / Unity: " + language);

        if (IsTraditionalChineseLocale(cultureName, language))
            return "zt";

        if (IsSimplifiedChineseLocale(cultureName, language))
            return "zh";

        if (!string.IsNullOrEmpty(cultureName) &&
            cultureName.IndexOf("zh", StringComparison.Ordinal) >= 0)
            return "zh";

        switch (language)
        {
            case SystemLanguage.ChineseSimplified:
                return "zh";
            case SystemLanguage.ChineseTraditional:
                return "zt";
#pragma warning disable 618
            case SystemLanguage.Chinese:
                return "zh";
#pragma warning restore 618
            default:
                return "en";
        }
    }

    static bool IsTraditionalChineseLocale(string locale, SystemLanguage language)
    {
        if (language == SystemLanguage.ChineseTraditional)
            return true;

        if (string.IsNullOrEmpty(locale))
            return false;

        string value = locale.ToLowerInvariant();
        return ContainsToken(value, "hant") ||
               ContainsToken(value, "cht") ||
               ContainsToken(value, "zh-tw") ||
               ContainsToken(value, "zh_tw") ||
               ContainsToken(value, "-tw") ||
               ContainsToken(value, "_tw") ||
               ContainsToken(value, "-hk") ||
               ContainsToken(value, "_hk") ||
               ContainsToken(value, "-mo") ||
               ContainsToken(value, "_mo") ||
               value.IndexOf("taiwan", StringComparison.Ordinal) >= 0 ||
               value.IndexOf("hongkong", StringComparison.Ordinal) >= 0 ||
               value.IndexOf("macau", StringComparison.Ordinal) >= 0 ||
               value.IndexOf("macao", StringComparison.Ordinal) >= 0;
    }

    static bool IsSimplifiedChineseLocale(string locale, SystemLanguage language)
    {
        if (language == SystemLanguage.ChineseSimplified)
            return true;

        if (string.IsNullOrEmpty(locale))
            return false;

        string value = locale.ToLowerInvariant();
        return ContainsToken(value, "hans") ||
               ContainsToken(value, "chs") ||
               ContainsToken(value, "zh-cn") ||
               ContainsToken(value, "zh_cn") ||
               ContainsToken(value, "-cn") ||
               ContainsToken(value, "_cn") ||
               ContainsToken(value, "-sg") ||
               ContainsToken(value, "_sg");
    }

    static bool ContainsToken(string value, string token)
    {
        return !string.IsNullOrEmpty(value) &&
               value.IndexOf(token, StringComparison.Ordinal) >= 0;
    }

    static string NormalizeLanguageCode(string languageCode)
    {
        if (string.IsNullOrEmpty(languageCode))
            return "en";

        string value = languageCode.Trim().ToLowerInvariant().Replace('_', '-');
        if (value == "zt" || value == "zh-tw" || value == "zh-hk" || value == "zh-mo" ||
            value == "zh-hant" || value.StartsWith("zh-hant", StringComparison.Ordinal))
            return "zt";

        if (value == "zh" || value == "zh-cn" || value == "zh-sg" || value == "zh-hans" ||
            value.StartsWith("zh-hans", StringComparison.Ordinal))
            return "zh";

        if (value == "en" || value.StartsWith("en-", StringComparison.Ordinal))
            return "en";

        return value;
    }

    private static string GetPlatformLocaleName()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            string androidLocale = ReadAndroidLocaleFingerprint();
            if (!string.IsNullOrEmpty(androidLocale))
                return androidLocale;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Android locale could not be read, using Unity locale fallback: " + exception.Message);
        }
#endif

        try
        {
            return CultureInfo.CurrentUICulture.Name.ToLowerInvariant();
        }
        catch (CultureNotFoundException)
        {
            return string.Empty;
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static string ReadAndroidLocaleFingerprint()
    {
        System.Text.StringBuilder builder = new System.Text.StringBuilder();

        AppendLocale(builder, TryGetAndroidPreferredLocale());
        AppendLocale(builder, TryCallStaticLocale("getDefault"));
        AppendText(builder, TryGetSystemProperty("persist.sys.locale"));
        AppendText(builder, TryGetSystemProperty("persist.sys.language"));
        AppendText(builder, TryGetSystemProperty("persist.sys.country"));

        try
        {
            AppendText(builder, CultureInfo.CurrentUICulture.Name);
        }
        catch (CultureNotFoundException)
        {
        }

        return builder.ToString().ToLowerInvariant();
    }

    static AndroidJavaObject TryGetAndroidPreferredLocale()
    {
        try
        {
            using (AndroidJavaClass resourcesClass = new AndroidJavaClass("android.content.res.Resources"))
            using (AndroidJavaObject resources = resourcesClass.CallStatic<AndroidJavaObject>("getSystem"))
            using (AndroidJavaObject configuration = resources.Call<AndroidJavaObject>("getConfiguration"))
            {
                try
                {
                    using (AndroidJavaObject locales = configuration.Call<AndroidJavaObject>("getLocales"))
                    {
                        if (locales != null && locales.Call<int>("size") > 0)
                            return locales.Call<AndroidJavaObject>("get", 0);
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    return configuration.Get<AndroidJavaObject>("locale");
                }
                catch (Exception)
                {
                }
            }
        }
        catch (Exception)
        {
        }

        return null;
    }

    static AndroidJavaObject TryCallStaticLocale(string methodName)
    {
        try
        {
            using (AndroidJavaClass localeClass = new AndroidJavaClass("java.util.Locale"))
            {
                return localeClass.CallStatic<AndroidJavaObject>(methodName);
            }
        }
        catch (Exception)
        {
            return null;
        }
    }

    static string TryGetSystemProperty(string key)
    {
        try
        {
            using (AndroidJavaClass properties = new AndroidJavaClass("android.os.SystemProperties"))
            {
                return properties.CallStatic<string>("get", key, string.Empty);
            }
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    static void AppendLocale(System.Text.StringBuilder builder, AndroidJavaObject locale)
    {
        if (locale == null)
            return;

        try
        {
            AppendText(builder, locale.Call<string>("toLanguageTag"));
        }
        catch (Exception)
        {
        }

        try
        {
            AppendText(builder, locale.Call<string>("toString"));
        }
        catch (Exception)
        {
        }

        try
        {
            AppendText(builder, locale.Call<string>("getLanguage"));
            AppendText(builder, locale.Call<string>("getScript"));
            AppendText(builder, locale.Call<string>("getCountry"));
            AppendText(builder, locale.Call<string>("getVariant"));
        }
        catch (Exception)
        {
        }
        finally
        {
            locale.Dispose();
        }
    }

    static void AppendText(System.Text.StringBuilder builder, string value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        if (builder.Length > 0)
            builder.Append('|');
        builder.Append(value);
    }
#endif

    private IEnumerator LoadJSONFromFile()
    {
        string filePath = Path.Combine(Application.streamingAssetsPath, "Languages.json");
        string requestPath = filePath;
        if (requestPath.IndexOf("://", StringComparison.Ordinal) < 0)
            requestPath = new Uri(filePath).AbsoluteUri;

        using (UnityWebRequest request = UnityWebRequest.Get(requestPath))
        {
            yield return request.SendWebRequest();

            if (!string.IsNullOrEmpty(request.error))
            {
                Debug.LogError("Localization file could not be loaded: " + request.error);
                yield break;
            }

            dataAsJson = request.downloadHandler.text;
        }

        LoadLanguage(GetLanguageCode(Application.systemLanguage));
    }

    public void LoadLanguage(string languageCode)
    {
        try
        {
            languageCode = NormalizeLanguageCode(languageCode);
            AllLanguagesWrapper allData = string.IsNullOrEmpty(dataAsJson)
                ? null
                : JsonUtility.FromJson<AllLanguagesWrapper>(dataAsJson);
            allLocalizedTexts.Clear();
            sourceTextToKey.Clear();

            TextAsset sharedLocalization = Resources.Load<TextAsset>("Localization/Languages");
            if (sharedLocalization != null && !string.IsNullOrEmpty(sharedLocalization.text))
            {
                AllLanguagesWrapper sharedData = JsonUtility.FromJson<AllLanguagesWrapper>(sharedLocalization.text);
                if (sharedData != null)
                {
                    FillDictionary("en", sharedData.en);
                    FillDictionary("zh", sharedData.zh);
                    FillDictionary("zt", sharedData.zt ?? sharedData.zh_tw);
                }
            }

            FillDictionary("en", allData != null ? allData.en : null);
            FillDictionary("zh", allData != null ? allData.zh : null);
            FillDictionary("zt", allData != null ? allData.zt : (allData != null ? allData.zh_tw : null));

            if (!allLocalizedTexts.TryGetValue(languageCode, out localizedText))
            {
                currentLanguage = "en";
                if (!allLocalizedTexts.TryGetValue("en", out localizedText))
                    localizedText = new Dictionary<string, string>();
            }
            else
            {
                currentLanguage = languageCode;
            }

            BuildSourceTextIndex();
            isReady = true;
            LocalizeSceneTexts(SceneManager.GetActiveScene());
            if (OnLanguageChanged != null)
                OnLanguageChanged.Invoke();

            Debug.Log("Language loaded from device setting: " + currentLanguage);
        }
        catch (Exception exception)
        {
            Debug.LogError("Localization JSON could not be parsed: " + exception.Message);
        }
    }

    private void FillDictionary(string code, LanguageData data)
    {
        Dictionary<string, string> texts;
        if (!allLocalizedTexts.TryGetValue(code, out texts) || texts == null)
        {
            texts = new Dictionary<string, string>(StringComparer.Ordinal);
            allLocalizedTexts[code] = texts;
        }

        if (data != null && data.entries != null)
        {
            foreach (TextPair pair in data.entries)
            {
                if (pair != null && !string.IsNullOrEmpty(pair.key))
                    texts[pair.key] = pair.value ?? string.Empty;
            }
        }
    }

    private void BuildSourceTextIndex()
    {
        foreach (Dictionary<string, string> language in allLocalizedTexts.Values)
        {
            foreach (KeyValuePair<string, string> pair in language)
            {
                string source = NormalizeSource(pair.Value);
                if (!string.IsNullOrEmpty(source) && !sourceTextToKey.ContainsKey(source))
                    sourceTextToKey[source] = pair.Key;
            }
        }
    }

    public string GetLocalizedValue(string key)
    {
        return Get(key, key);
    }

    public static string Get(string key, string fallback = null)
    {
        if (Instance != null && Instance.localizedText != null)
        {
            string value;
            if (Instance.localizedText.TryGetValue(key, out value))
                return value;
        }

        return fallback ?? key;
    }

    public static string Translate(string key)
    {
        return Get(key, key);
    }

    public string FindKeyForChineseText(string chineseText)
    {
        if (string.IsNullOrEmpty(chineseText))
            return null;

        string normalized = NormalizeSource(chineseText);
        Dictionary<string, string> zhTexts;
        if (allLocalizedTexts.TryGetValue("zh", out zhTexts))
        {
            foreach (KeyValuePair<string, string> pair in zhTexts)
            {
                if (string.Equals(NormalizeSource(pair.Value), normalized, StringComparison.Ordinal))
                    return pair.Key;
            }
        }

        string key;
        return sourceTextToKey.TryGetValue(normalized, out key) ? key : null;
    }

    public static string Format(string key, string fallback, params object[] arguments)
    {
        return string.Format(Get(key, fallback), arguments);
    }

    public void LocalizeTextComponent(Text target, string explicitKey = null)
    {
        if (target == null || !isReady)
            return;

        string key = ResolveKey(explicitKey, target.text);
        if (!string.IsNullOrEmpty(key))
            target.text = Get(key, target.text);
    }

    public void LocalizeTextComponent(TMP_Text target, string explicitKey = null)
    {
        if (target == null || !isReady)
            return;

        string key = ResolveKey(explicitKey, target.text);
        if (!string.IsNullOrEmpty(key))
            target.text = Get(key, target.text);
    }

    public void LocalizeSceneTexts(Scene scene)
    {
        if (!isReady || !scene.IsValid() || !scene.isLoaded)
            return;

        Text[] legacyTexts = Resources.FindObjectsOfTypeAll<Text>();
        foreach (Text target in legacyTexts)
        {
            if (target != null && target.gameObject.scene == scene)
            {
                Localized marker = target.GetComponent<Localized>();
                string dressKey = marker != null && !string.IsNullOrEmpty(marker.key)
                    ? marker.key
                    : ResolvePracticeQuestionKey(target.text);
                LocalizeTextComponent(target, marker != null ? marker.key : dressKey);
                if (IsDressQuestionKey(dressKey))
                {
                    HideSiblingColorLabel(target.transform);
                }
            }
        }

        TMP_Text[] tmpTexts = Resources.FindObjectsOfTypeAll<TMP_Text>();
        foreach (TMP_Text target in tmpTexts)
        {
            if (target != null && target.gameObject.scene == scene)
            {
                Localized marker = target.GetComponent<Localized>();
                LocalizeTextComponent(target, marker != null ? marker.key : null);
            }
        }
    }

    private string ResolveKey(string explicitKey, string source)
    {
        if (!string.IsNullOrEmpty(explicitKey))
            return explicitKey;

        string practiceKey = ResolvePracticeQuestionKey(source);
        if (!string.IsNullOrEmpty(practiceKey))
            return practiceKey;

        string key;
        return sourceTextToKey.TryGetValue(NormalizeSource(source), out key) ? key : null;
    }

    static string ResolvePracticeQuestionKey(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return null;
        }

        string compact = source.Replace(" ", string.Empty).Replace("\n", string.Empty)
            .Replace("\r", string.Empty).Replace("\t", string.Empty);
        if (compact.IndexOf("哪两个光组合", StringComparison.Ordinal) < 0 &&
            compact.IndexOf("哪兩個光組合", StringComparison.Ordinal) < 0 &&
            compact.IndexOf("Which two lights", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return null;
        }

        if (compact.StartsWith("1.") || compact.StartsWith("1、"))
        {
            return "q1_dress";
        }

        if (compact.StartsWith("2.") || compact.StartsWith("2、"))
        {
            return "q2_dress";
        }

        if (compact.StartsWith("3.") || compact.StartsWith("3、"))
        {
            return "q3_dress";
        }

        return null;
    }

    static bool IsDressQuestionKey(string key)
    {
        return key == "q1_dress" || key == "q2_dress" || key == "q3_dress";
    }

    static void HideSiblingColorLabel(Transform question)
    {
        if (question == null || question.parent == null)
        {
            return;
        }

        Transform parent = question.parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child != null && child != question && child.name == "Text (1)")
            {
                child.gameObject.SetActive(false);
            }
        }
    }

    private static string NormalizeSource(string value)
    {
        return string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace("\r\n", "\n").Trim();
    }
}

[Serializable]
public class TextPair
{
    public string key;
    public string value;
}

[Serializable]
public class LanguageData
{
    public TextPair[] entries;
}

[Serializable]
public class AllLanguagesWrapper
{
    public LanguageData en;
    public LanguageData zh;
    public LanguageData zt;
    public LanguageData zh_tw;
}

public static class Loc
{
    public static string Get(string key, string fallback = "")
    {
        return LanguageManager.Get(key, fallback);
    }

    public static string Format(string key, string fallback, params object[] arguments)
    {
        return LanguageManager.Format(key, fallback, arguments);
    }
}
