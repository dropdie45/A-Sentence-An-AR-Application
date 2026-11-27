using UnityEngine;
using System.Collections;

public class TeacherAnimationController : MonoBehaviour
{
    [Header("组件引用")]
    public Animator animator;
    public AudioSource voiceSource;

    [Header("Animator 参数名")]
    public string talkBoolParam = "Texting"; // 控制 Texting 的布尔值
    public string waveTriggerParam = "Waving"; // 对应 Waving 的 Trigger 或布尔值

    [Header("配置")]
    public float waveDuration = 2.0f;

    private bool isInitialWavingDone = false;

    void OnEnable()
    {
        // 每次激活时重置状态
        isInitialWavingDone = false;
        StartCoroutine(PlayInitialSequence());
    }

    IEnumerator PlayInitialSequence()
    {
        // 1. 触发挥手动作
        // 建议在 Animator 中将 Waving 连线到 Any State，或默认第一步
        animator.SetBool(waveTriggerParam, true);

        // 2. 挥手持续时间
        yield return new WaitForSeconds(waveDuration);

        // 3. 停止挥手，此时 Animator 会自动根据连线返回默认的橙色 Idle 状态
        animator.SetBool(waveTriggerParam, false);
        isInitialWavingDone = true;
    }

    void Update()
    {
        if (animator == null || voiceSource == null || !isInitialWavingDone) return;

        // 音频播放控制 Texting 状态
        // 只要声音在响，isTalking 为 true；声音停止，isTalking 为 false
        // 当 isTalking 为 false 时，由于没有其他触发条件，Animator 会自动回到橙色默认状态（Idle）
        if (voiceSource.isPlaying)
        {
            animator.SetBool(talkBoolParam, true);
        }
        else
        {
            animator.SetBool(talkBoolParam, false);
        }
    }
}