using UnityEngine;
using UnityEngine.UI;

public class SceneSwitcherUI : MonoBehaviour
{
    /// <summary> 当前高亮的按钮索引：0 = 三孔实验，1 = 单孔实验，-1 = 无高亮 </summary>
    public static int currentHighlightIndex = -1;

    /// <summary> 单孔模式对应的按钮索引 </summary>
    public const int SingleStreamModeButtonIndex = 1;

    [Header("切换按钮")]
    public Button[] sceneButtons;

    [Header("默认设置")]
    [Tooltip("首次启动时默认高亮的按钮索引（如 0 或 1）。设置为 -1 则不默认高亮。")]
    public int defaultHighlightIndex = 0; // 新增：默认高亮索引

    [Header("高亮颜色")]
    public Color highlightColor = Color.yellow;

    [Header("特殊功能按钮设置")]
    [Tooltip("指定数组中哪个按钮点击后，会取消所有高亮状态（包括自身）。设置为 -1 表示没有。")]
    public int resetHighlightButtonIndex = -1;

    private Color normalColor;

    void Start()
    {
        if (sceneButtons.Length == 0)
        {
            Debug.LogError("SceneSwitcherUI 缺少按钮引用！");
            return;
        }

        // 记录按钮原始颜色
        normalColor = sceneButtons[0].colors.normalColor;

        // 绑定点击事件
        for (int i = 0; i < sceneButtons.Length; i++)
        {
            int idx = i;
            Button btn = sceneButtons[i];
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => OnButtonClick(idx));
        }

        // --- 核心修改：执行默认高亮逻辑 ---
        if (defaultHighlightIndex >= 0 && defaultHighlightIndex < sceneButtons.Length)
        {
            // 模拟点击默认按钮
            OnButtonClick(defaultHighlightIndex);
        }
        else
        {
            // 否则初始状态为全部普通
            UpdateHighlightStates();
        }
    }

    private void OnButtonClick(int clickedIndex)
    {
        // 特殊重置按钮逻辑
        if (clickedIndex == resetHighlightButtonIndex)
        {
            if (currentHighlightIndex != -1)
            {
                currentHighlightIndex = -1;
                UpdateHighlightStates();
            }
            Debug.Log($"重置按钮被点击，所有高亮取消。");
            return;
        }

        // 如果点击的已经是当前高亮，则忽略
        if (currentHighlightIndex == clickedIndex) return;

        // 更新状态并重绘 UI
        currentHighlightIndex = clickedIndex;
        UpdateHighlightStates();
    }

    private void UpdateHighlightStates()
    {
        for (int i = 0; i < sceneButtons.Length; i++)
        {
            Button btn = sceneButtons[i];
            ColorBlock cb = btn.colors;
            bool isHighlighted = (i == currentHighlightIndex);

            if (isHighlighted)
            {
                btn.interactable = false; // 高亮时不可再次点击
                cb.normalColor = highlightColor;
                cb.highlightedColor = highlightColor;
                cb.disabledColor = highlightColor;
            }
            else
            {
                btn.interactable = true;
                cb.normalColor = normalColor;
                cb.highlightedColor = normalColor;
                cb.disabledColor = new Color(normalColor.r, normalColor.g, normalColor.b, 0.5f);
            }

            btn.colors = cb;
        }
    }
}