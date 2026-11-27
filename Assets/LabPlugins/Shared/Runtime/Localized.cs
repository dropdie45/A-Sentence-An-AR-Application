using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Optional explicit localization key for a Text or TMP_Text object.</summary>
public class Localized : MonoBehaviour
{
    public string key;

    private Text legacyText;
    private TMP_Text tmpText;

    private void Awake()
    {
        legacyText = GetComponent<Text>();
        tmpText = GetComponent<TMP_Text>();
    }

    private void Start()
    {
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.OnLanguageChanged += UpdateText;

        UpdateText();
    }

    private void OnDestroy()
    {
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.OnLanguageChanged -= UpdateText;
    }

    public void UpdateText()
    {
        if (LanguageManager.Instance == null)
            return;

        LanguageManager.Instance.LocalizeTextComponent(legacyText, key);
        LanguageManager.Instance.LocalizeTextComponent(tmpText, key);

        if (key == "q1_dress" || key == "q2_dress" || key == "q3_dress")
        {
            Transform parent = transform.parent;
            if (parent == null)
            {
                return;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child != transform && child.name == "Text (1)")
                {
                    child.gameObject.SetActive(false);
                }
            }
        }
    }
}
