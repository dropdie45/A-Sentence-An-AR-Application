using UnityEngine;
using UnityEngine.UI;
using TMPro; // 必须引入这个命名空间才能控制 TextMeshPro

public class PausePlaybackController : MonoBehaviour
{
    [Header("按钮")]
    public Button pauseButton;

    [Header("语音播放")]
    public AudioSource voiceAudioSource;

    [Header("模型动画")]
    public Animator modelAnimator;
    public string talkingParamName = "Texting";

    [Header("UI 文本")]
    // 如果你使用的是原生 Text，请将 TextMeshProUGUI 改为 Text
    public TextMeshPro tmpInputField;
    public InputField userInput;

    private void Start()
    {
        if (pauseButton != null)
        {
            pauseButton.onClick.AddListener(OnPauseButtonClick);
        }
    }

    /// <summary>
    /// 点击暂停按钮：停止语音、停止动画、停止录音、清空文本
    /// </summary>
    public void OnPauseButtonClick()
    {
        FindObjectOfType<Voice>()?.StopSpeech();
        FindObjectOfType<Recognize>()?.CancelRecord();
        // 1) 停止模型语音播放
        if (voiceAudioSource != null && voiceAudioSource.isPlaying)
        {
            voiceAudioSource.Stop();
        }

        // 2) 停止模型说话动作
        if (modelAnimator != null)
        {
            modelAnimator.SetBool(talkingParamName, false);
        }

        // 3) 如果正在录音，也停止录音
        if (Microphone.IsRecording(null) || Microphone.IsRecording(""))
        {
            Microphone.End(null);
            Microphone.End("");
        }

        // 4) 清空 TMP 文本框内容
        if (tmpInputField != null)
        {
            tmpInputField.text = string.Empty;
        }
        if (userInput != null) userInput.text = string.Empty;

        Debug.Log("已暂停：语音、动作、录音已停止，文本框已清空。");
    }
}
