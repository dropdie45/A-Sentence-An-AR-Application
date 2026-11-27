using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SceneSwitcherUI installs its highlight listeners in Start and clears runtime listeners first.
[DefaultExecutionOrder(100)]
public sealed class ExperimentSceneSwitcher : MonoBehaviour
{
    private const string H2O2IconResource = "SceneIcons/icon_scene_h2o2";
    private const string ReactionRateIconResource = "SceneIcons/icon_scene_reaction_rate";
    private const string IconChildName = "SceneIcon";

    public SceneSwitcherUI sceneSwitcher;

    private void Awake()
    {
        SceneSwitcherUI.currentHighlightIndex = -1;
    }

    private void Start()
    {
        sceneSwitcher.sceneButtons[0].onClick.AddListener(OpenH2O2);
        sceneSwitcher.sceneButtons[1].onClick.AddListener(OpenReactionRate);
        ApplyButtonIcon(sceneSwitcher.sceneButtons[0], H2O2IconResource);
        ApplyButtonIcon(sceneSwitcher.sceneButtons[1], ReactionRateIconResource);
    }

    private static void ApplyButtonIcon(Button button, string resourcePath)
    {
        if (!button)
            return;

        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (!sprite)
            return;

        Image targetImage = button.image;
        if (!targetImage)
            return;

        foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
            label.enabled = false;

        foreach (Text label in button.GetComponentsInChildren<Text>(true))
            label.enabled = false;

        Transform existing = button.transform.Find(IconChildName);
        if (existing)
            existing.gameObject.SetActive(false);

        targetImage.sprite = sprite;
        targetImage.type = Image.Type.Simple;
        targetImage.preserveAspect = true;
        targetImage.color = Color.white;
    }

    private void OpenH2O2()
    {
        Load("H2O2Decomposition");
    }

    private void OpenReactionRate()
    {
        Load("ReactionRate");
    }

    private static void Load(string sceneName)
    {
        if (SceneManager.GetActiveScene().name == sceneName)
            return;

        ARExperimentPlacementController.PrepareForSceneSwitch();
        SceneManager.LoadScene(sceneName);
    }
}
