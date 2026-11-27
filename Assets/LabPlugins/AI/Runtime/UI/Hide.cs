using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class Hide : MonoBehaviour
{
    [Header("显隐控制引用")]
    public GameObject role;
    public GameObject text_tmp;
    public GameObject send_button;
    public GameObject recognize_button;
    public GameObject recognize_text;
    public GameObject stop;

    [Header("限制条件: 指定 Canvas")]
    [Tooltip("当这个 Canvas 处于显示状态时，本按钮禁用射线检测")]
    public GameObject targetCanvas;

    [Header("AI 按钮启用条件")]
    [Tooltip("拖入由本项目指定的场景 GameObject。对象在层级中激活后才允许点击 AI 按钮；留空时按钮禁用。")]
    [SerializeField] private GameObject requiredVisibleObject;

    [Header("限制条件: 游客模式")]
    public bool hideOnGuestMode = false;
    public Color disabledColor = Color.gray;

    private Button selfButton;
    private bool is_ai_active = false;
    private Color originalNormalColor;

    void Awake()
    {
        selfButton = GetComponent<Button>();
        originalNormalColor = selfButton.colors.normalColor;
    }

    void OnEnable()
    {
        RefreshButtonState();
    }

    void Start()
    {
        // 初始状态：隐藏 AI 相关元素
        ToggleAiCanvas(false);

        RefreshButtonState();
    }

    void Update()
    {
        RefreshButtonState();
    }

    /// <summary>
    /// 核心状态刷新逻辑
    /// </summary>
    public void RefreshButtonState()
    {
        if (selfButton == null) return;

        // 检查游客模式状态
        bool isGuestMode = false;
        if (GuestModeManager.Instance != null)
        {
            isGuestMode = GuestModeManager.Instance.IsGuestMode;
        }

        // 检查目标 Canvas 状态
        bool isTargetCanvasVisible = (targetCanvas != null && targetCanvas.activeInHierarchy);

        bool isRequiredObjectVisible = requiredVisibleObject != null && requiredVisibleObject.activeInHierarchy;
        bool canInteract = isRequiredObjectVisible && !isGuestMode && !isTargetCanvasVisible;

        // 应用交互状态（interactable 为 false 时，射线检测自动失效）
        if (selfButton.interactable != canInteract)
        {
            selfButton.interactable = canInteract;
        }

        // 处理游客模式下的特殊视觉表现
        if (isGuestMode)
        {
            if (hideOnGuestMode)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
            }
            else
            {
                ApplyDisabledStyle(true);
            }
        }
        else
        {
            // 非游客模式下，即使因为 targetCanvas 禁用，也不一定非要变灰（根据需求调整）
            // 这里恢复原始颜色
            ApplyDisabledStyle(false);
            if (hideOnGuestMode && !gameObject.activeSelf) gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// 供按钮点击调用的切换方法
    /// </summary>
    public void HideAiCanvas()
    {
        if (!isActiveAndEnabled || selfButton == null) return;
        RefreshButtonState();
        if (!selfButton.isActiveAndEnabled || !selfButton.IsInteractable()) return;

        ToggleAiCanvas(!is_ai_active);
    }

    private void ToggleAiCanvas(bool state)
    {
        is_ai_active = state;

        if (role != null) role.SetActive(state);
        if (text_tmp != null) text_tmp.SetActive(state);
        if (send_button != null) send_button.SetActive(state);
        if (recognize_button != null) recognize_button.SetActive(state);
        if (recognize_text != null) recognize_text.SetActive(state);
        if (stop != null) stop.SetActive(state);

        Debug.Log($"[AI面板] 当前显示状态: {state}");
    }

    private void ApplyDisabledStyle(bool useDisabled)
    {
        ColorBlock colors = selfButton.colors;
        colors.normalColor = useDisabled ? disabledColor : originalNormalColor;
        // 强制禁用状态也使用目标颜色
        colors.disabledColor = useDisabled ? disabledColor : colors.disabledColor;
        selfButton.colors = colors;
    }
}
