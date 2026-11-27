using UnityEngine;

public class VoiceAnimationSync : MonoBehaviour
{
    [Header("组件引用")]
    public Animator modelAnimator;   // 模型的 Animator
    public AudioSource voiceSource;  // 播放语音的 AudioSource

    [Header("配置参数")]
    public string animParameterName = "isTalking"; // Animator 中的布尔参数名

    void Update()
    {
        if (modelAnimator == null || voiceSource == null) return;

        // 直接根据 AudioSource 是否正在播放来控制动画
        // 只要声音在响，isTalking 就为 true；声音停止，立刻变为 false
        if (voiceSource.isPlaying)
        {
            modelAnimator.SetBool(animParameterName, true);
        }
        else
        {
            modelAnimator.SetBool(animParameterName, false);
        }
    }
}