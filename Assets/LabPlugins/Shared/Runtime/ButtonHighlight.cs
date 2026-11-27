using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonHighlight : MonoBehaviour
{
    [Header("颜色配置")]
    public Color normalColor = Color.white;  // 默认白色
    public Color highlightColor = Color.yellow; // 点击后的黄色

    private Button _button;
    private Image _buttonImage;
    private bool _isHighlighted = false; // 记录当前是否处于高亮状态

    void Awake()
    {
        // 获取按钮组件及其对应的 Image 组件
        _button = GetComponent<Button>();
        _buttonImage = GetComponent<Image>();

        // 初始化按钮颜色
        if (_buttonImage != null)
        {
            _buttonImage.color = normalColor;
        }

        // 绑定点击事件
        _button.onClick.AddListener(ToggleHighlight);
    }

    public void ToggleHighlight()
    {
        if (_buttonImage == null) return;

        // 切换状态
        _isHighlighted = !_isHighlighted;

        // 根据状态设置颜色
        _buttonImage.color = _isHighlighted ? highlightColor : normalColor;

        Debug.Log($"按钮状态: {(_isHighlighted ? "已高亮" : "已恢复默认")}");
    }

    /// <summary>
    /// 提供一个外部强制重置的方法（可选）
    /// </summary>
    public void ResetColor()
    {
        _isHighlighted = false;
        _buttonImage.color = normalColor;
    }
}