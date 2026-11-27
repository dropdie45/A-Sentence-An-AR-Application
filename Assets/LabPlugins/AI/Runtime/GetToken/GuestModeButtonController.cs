using UnityEngine;
using UnityEngine.UI;

public class GuestModeButtonController : MonoBehaviour
{
    [Header("目标按钮")]
    public Button targetButton;

    [Header("游客模式下的样式")]
    public Color disabledColor = Color.gray;
    public bool hideOnGuestMode = false; // 是否改为隐藏而不是变灰

    private Color originalNormalColor;

    private void Start()
    {
        if (targetButton == null)
        {
            Debug.LogError("[GuestModeButtonController] 未设置目标按钮");
            return;
        }

        // 保存原始颜色
        originalNormalColor = targetButton.colors.normalColor;

        // 延迟一帧执行，确保 GuestModeManager 已初始化
        Invoke(nameof(UpdateButtonState), 0.1f);
    }

    private void UpdateButtonState()
    {
        if (GuestModeManager.Instance == null)
        {
            Debug.LogWarning("[GuestModeButtonController] GuestModeManager 实例不存在");
            return;
        }

        bool isGuestMode = GuestModeManager.Instance.IsGuestMode;
        Debug.Log("[GuestModeButtonController] 游客模式状态: " + isGuestMode + ", 按钮: " + targetButton.name);

        if (isGuestMode)
        {
            // 游客模式：禁用按钮
            targetButton.interactable = false;

            if (hideOnGuestMode)
            {
                // 隐藏按钮
                targetButton.gameObject.SetActive(false);
                Debug.Log("[GuestModeButtonController] 按钮已隐藏: " + targetButton.name);
            }
            else
            {
                // 变灰显示
                ColorBlock colors = targetButton.colors;
                colors.normalColor = disabledColor;
                colors.disabledColor = disabledColor;
                targetButton.colors = colors;
                Debug.Log("[GuestModeButtonController] 按钮已变灰: " + targetButton.name);
            }
        }
        else
        {
            // 非游客模式：恢复正常
            targetButton.interactable = true;
            targetButton.gameObject.SetActive(true);

            ColorBlock colors = targetButton.colors;
            colors.normalColor = originalNormalColor;
            targetButton.colors = colors;
            Debug.Log("[GuestModeButtonController] 按钮恢复正常: " + targetButton.name);
        }
    }

    // 如果需要动态刷新（比如登录状态改变后），可以调用此方法
    public void RefreshButtonState()
    {
        UpdateButtonState();
    }
}
