using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System;
using System.Linq; 

/// <summary>
/// 控制一组互斥选择按钮的高亮状态及相关的流程处理。
/// 支持可变数量的按钮，无默认选中，重置时清空所有选中状态。
/// </summary>
public class GenericToggleButtonGroupController : MonoBehaviour
{
    // 【核心配置】
    [Header("互斥选择按钮配置 (点击时高亮互斥)")]
    [Tooltip("配置所有互斥选择按钮。在 Inspector 中直接绑定 Button 引用。")]
    [SerializeField]
    private List<Button> toggleButtons = new List<Button>();

    [Header("功能按钮配置 (点击时不高亮)")]
    [Tooltip("所有功能性按钮 (点击时不改变互斥高亮状态)")]
    [SerializeField]
    public List<Button> actionButtons = new List<Button>();

    // 【新增功能：关联其他模块实例】
    [Header("关联其他模块实例")]
    [Tooltip("需要与此控制器流程关联的其他 MonoBehaviour 实例，例如流程管理器、UI 提示控制器等。")]
    [SerializeField]
    private List<MonoBehaviour> associatedModules = new List<MonoBehaviour>();
    // 您可以通过 GetAssociatedModules() 方法在外部访问这些实例

    [Header("按钮高亮颜色配置")]
    [Tooltip("按钮正常状态颜色")]
    [SerializeField]
    private Color buttonNormalColor = Color.white;
    [Tooltip("按钮选中高亮颜色")]
    [SerializeField]
    private Color buttonHighlightColor = new Color(0, 1, 1); // 青色

    // ********** 通用流程回调 **********

    [Header("流程事件回调")]
    [Tooltip("当一个互斥选择按钮被选中时触发 (Button)")]
    public Action<Button> OnToggleSelected;
    [Tooltip("当重置或其他功能按钮被点击时触发 (Button)")]
    public Action<Button> OnActionClicked;

    // 私有状态变量
    private Button _selectedButton; // 当前选中的按钮

    private void Start()
    {
        // 注册按钮事件
        RegisterButtonEvents();

        // 初始状态：清空所有选中状态
        ResetAllButtonColors();
        _selectedButton = null;
    }

    /// <summary>
    /// 注册所有按钮的点击事件
    /// </summary>
    private void RegisterButtonEvents()
    {
        // 注册互斥选择按钮事件
        foreach (var button in toggleButtons)
        {
            // 确保按钮不为空
            if (button != null)
            {
                var currentButton = button;
                currentButton.onClick.AddListener(() => OnToggleButtonClick(currentButton));
            }
        }

        // 注册功能按钮事件
        foreach (var button in actionButtons)
        {
            if (button != null)
            {
                var currentButton = button;
                currentButton.onClick.AddListener(() => OnActionButtonClick(currentButton));
            }
        }
    }

    /// <summary>
    /// 互斥选择按钮点击处理：支持再次点击取消高亮
    /// </summary>
    private void OnToggleButtonClick(Button clickedButton)
    {
        // 情况 A：点击的是当前已经选中的按钮 -> 取消选中（反选）
        if (_selectedButton == clickedButton)
        {
            SetButtonBackgroundColor(_selectedButton, buttonNormalColor);
            _selectedButton = null;

            // 触发选中事件，传入 null 或特定处理，视业务需求而定
            OnToggleSelected?.Invoke(null);
        }
        // 情况 B：点击的是新按钮 -> 切换选中
        else
        {
            // 取消上一个按钮的高亮
            if (_selectedButton != null)
            {
                SetButtonBackgroundColor(_selectedButton, buttonNormalColor);
            }

            // 设置新按钮高亮
            SetButtonBackgroundColor(clickedButton, buttonHighlightColor);
            _selectedButton = clickedButton;

            // 触发选中事件
            OnToggleSelected?.Invoke(clickedButton);
        }
    }

    /// <summary>
    /// 功能按钮点击处理：点击时不会修改 _selectedButton 状态
    /// </summary>
    private void OnActionButtonClick(Button clickedButton)
    {
        // 只有当你明确在 actionButtons 中点击了“重置”按钮时，才会清空高亮
        // 如果只是普通功能按钮，此处的逻辑不会触碰 _selectedButton 和颜色
        if (actionButtons.Count > 0 && actionButtons[0] == clickedButton)
        {
            ResetSelectionState();
        }

        // 触发功能点击事件
        OnActionClicked?.Invoke(clickedButton);
    }

    /// <summary>
    /// 重置所有互斥选择按钮的状态
    /// </summary>
    public void ResetSelectionState()
    {
        // 1. 移除所有互斥选择按钮的高亮
        ResetAllButtonColors();

        // 2. 清除当前选中状态
        _selectedButton = null;
    }

    #region 工具方法

    /// <summary>
    /// 设置指定按钮背景颜色
    /// </summary>
    private void SetButtonBackgroundColor(Button targetButton, Color targetColor)
    {
        if (targetButton == null) return;

        // 此处假设是直接修改 Button 所在的 Image 组件的颜色。
        Image buttonImage = targetButton.GetComponent<Image>();
        if (buttonImage != null)
        {
            buttonImage.color = targetColor;
        }
        else
        {
            Debug.LogWarning($"按钮 {targetButton.name} 未找到 Image 组件用于设置背景色。");
        }
    }

    /// <summary>
    /// 将所有互斥选择按钮的颜色重置为正常颜色
    /// </summary>
    private void ResetAllButtonColors()
    {
        foreach (var button in toggleButtons)
        {
            SetButtonBackgroundColor(button, buttonNormalColor);
        }
    }

    /// <summary>
    /// 获取当前选中的按钮。
    /// </summary>
    /// <returns>当前选中的按钮实例，如果未选中则返回 null。</returns>
    public Button GetCurrentSelectedButton()
    {
        return _selectedButton;
    }
    
    // 【新增工具方法：获取关联模块】

    /// <summary>
    /// 获取关联的其他模块实例列表。
    /// </summary>
    /// <returns>所有关联模块的 List<MonoBehaviour>。</returns>
    public List<MonoBehaviour> GetAssociatedModules()
    {
        return associatedModules;
    }

    /// <summary>
    /// 获取指定类型的关联模块实例。
    /// </summary>
    /// <typeparam name="T">要获取的模块类型。</typeparam>
    /// <returns>第一个找到的指定类型的模块实例，如果没有找到则返回 null。</returns>
    public T GetAssociatedModule<T>() where T : MonoBehaviour
    {
        // 使用 Linq 的 OfType<T>() 筛选出特定类型的实例，并取第一个
        return associatedModules.OfType<T>().FirstOrDefault();
    }
    
    #endregion
}