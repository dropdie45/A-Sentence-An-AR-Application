using UnityEngine;

public class LipSyncAudioBridge : MonoBehaviour
{
    [Header("设置源和目标")]
    public Voice voiceScript;            // 引用你提供的 Voice 脚本
    public AudioSource targetAudioSource; // 角色模型上的 AudioSource
}
