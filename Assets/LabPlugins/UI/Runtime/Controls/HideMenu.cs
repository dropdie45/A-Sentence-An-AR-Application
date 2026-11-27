using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 控制 UI 元素（菜单和控制按钮组）的可见性，并根据程序内部状态和外部关联物体的状态动态调整可见性。
/// 适用于实现“收起/展开”或“普通模式/特殊模式”等 UI 切换逻辑。
/// </summary>
public class HideMenu : MonoBehaviour
{
    // ==========================================================
    // 序列化字段 (Inspector 配置)
    // ==========================================================

    [Header("UI 关联配置")]
    [Tooltip("主菜单或需要整体切换可见性的 GameObject")]
    public GameObject sceneButtons;

    [Tooltip("一组受控按钮。通常包含模式切换按钮和功能按钮。")]
    public GameObject[] controlButtons;

    [Tooltip("与 controlButtons 后续元素（从索引 2 开始）动态关联的 GameObject 组。")]
    public GameObject[] linkedObjects;

    // ==========================================================
    // 私有状态
    // ==========================================================

    [Tooltip("当前的模式状态。true 表示特殊/隐藏/收起状态，false 表示普通/显示/展开状态。")]
    bool currentStateOn = false; // 替换 cameraModeOn 为更通用的 currentStateOn

    // ==========================================================
    // 核心方法
    // ==========================================================

    /// <summary>
    /// 切换当前的状态模式 (currentStateOn) 并相应地更新所有关联 UI 元素的可见性。
    /// 这个方法通常绑定到切换按钮的 onClick 事件。
    /// </summary>
    public void toggleMode() // 替换 toggleCameraMode 为更通用的 toggleMode
    {
        Debug.Log("Toggle Button Clicked.");

        // 切换模式状态
        currentStateOn = !currentStateOn;

        // 1. 主 UI 容器/菜单的可见性与状态取反
        // (currentStateOn 为 true 时，sceneButtons 隐藏)
        if (sceneButtons != null)
        {
            sceneButtons.SetActive(!currentStateOn);
        }

        // ==========================================================
        // 控制按钮可见性逻辑
        // ==========================================================

        // 2. 处理 controlButtons 的前两个元素 (索引 0 和 1)
        // 这些按钮的可见性与主 UI 容器同步。
        if (controlButtons.Length > 0 && controlButtons[0] != null)
        {
            controlButtons[0].SetActive(!currentStateOn);
        }
        if (controlButtons.Length > 1 && controlButtons[1] != null)
        {
            controlButtons[1].SetActive(!currentStateOn);
        }

        // 3. 处理 controlButtons 的后续元素 (索引 2 及以后)
        int linkedObjectIndex = 0;
        for (int i = 2; i < controlButtons.Length; i++)
        {
            if (controlButtons[i] == null) continue;

            if (linkedObjectIndex < linkedObjects.Length && linkedObjects[linkedObjectIndex] != null)
            {
                // 核心逻辑：
                // 1. currentStateOn 必须为 false（即菜单是展开状态）
                // 2. 对应的关联物体（如孔2物体）必须是激活的 (activeInHierarchy)
                bool isLinkedObjectActive = linkedObjects[linkedObjectIndex].activeInHierarchy;

                bool shouldBeActive = !currentStateOn && isLinkedObjectActive;

                controlButtons[i].SetActive(shouldBeActive);

                linkedObjectIndex++;
            }
            else
            {
                // 安全回退逻辑
                controlButtons[i].SetActive(!currentStateOn);
            }
        }

        // ==========================================================

        // 4. 模式切换按钮的视觉反馈 (自身旋转)
        // 切换模式时，将自身图标旋转 180 度作为视觉反馈。
        if (currentStateOn)
        {
            // 首次点击 (进入特殊状态)：翻转到 180 度
            this.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
        }
        else
        {
            // 第二次点击 (返回普通状态)：回到 0 度
            this.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }
    }
}