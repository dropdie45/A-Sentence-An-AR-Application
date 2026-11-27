using UnityEngine;
using TMPro;

public class ModelAnimationController : MonoBehaviour
{
    [Header("组件引用")]
    public Animator modelAnimator;      // 拖入模型的 Animator
    public TextMeshPro showMessageBack; // 拖入你的 TMP 文本框组件

    [Header("配置参数")]
    public string animParameterName = "isTalking"; // Animator 中的布尔参数名

    private string lastText = "";

    void Update()
    {
        if (showMessageBack == null || modelAnimator == null) return;

        // 获取当前文本框的内容
        string currentText = showMessageBack.text;

        // 如果当前文本不为空，且与上一帧不同（说明正在打字或刚出现）
        if (!string.IsNullOrEmpty(currentText))
        {
            // 开启说话动画
            modelAnimator.SetBool(animParameterName, true);
        }
        else
        {
            // 文本为空时，关闭说话动画
            modelAnimator.SetBool(animParameterName, false);
        }

        // 记录当前文本状态
        lastText = currentText;
    }

    /// <summary>
    /// 提供一个手动强制停止的方法，可以在 LLM 脚本的 status == 2 时调用
    /// </summary>
    public void StopTalking()
    {
        if (modelAnimator != null)
        {
            modelAnimator.SetBool(animParameterName, false);
        }
    }
}