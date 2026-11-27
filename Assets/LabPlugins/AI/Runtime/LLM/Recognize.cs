using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class Recognize : MonoBehaviour
{
    private const int SampleRate = 16000;

    [Header("豆包流式语音识别 2.0")]
    [SerializeField] private string resourceId = "volc.seedasr.sauc.duration";
    [SerializeField] private string websocketUrl =
        "wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async";

    [Header("录音")]
    [Tooltip("双向流式模式推荐使用 200 毫秒分包。")]
    [Range(100, 200)]
    [SerializeField] private int audioChunkMilliseconds = 200;

    [SerializeField] private int recordBufferSeconds = 60;
    [Tooltip("松开按钮后的句尾补录时长，毫秒。")]
    [Range(100, 1000)] public int tailMilliseconds = 200;
    [Range(5, 20)] public float finalResultTimeoutSeconds = 15f;
    [Range(0.1f, 1f)] public float minimumRecordingSeconds = 0.2f;
    [Range(0f, 0.05f)] public float minimumAudioPeak = 0.002f;

    public AudioSource source;
    public InputField resultText;

    // 保留字段以兼容已有场景数据；豆包 2.0 会自动处理中英文及常见方言。
    [HideInInspector] public int LanguageSwitch;

    private AudioClip recordingClip;
    private string currentDeviceName = null;
    private int lastReadPosition;
    private bool isRecording;
    private bool sessionRunning;
    private bool readyStatusDisplayed;
    private string lastRecognizedText = string.Empty;
    private DoubaoStreamingAsrClient asrClient;
    private bool isFinishing;
    private float recordingStartedAt;
    private float buttonReleasedAt;
    private float finalDeadline;
    private float recordedPeak;
    private long capturedFrames;
    private int sessionVersion;
    private Coroutine tailRoutine;
    private string statusText;
    public bool IsBusy { get { return sessionRunning; } }
    public string FinalTranscript { get; private set; }
    public event Action<string> FinalTranscriptReceived;
    public bool IsStatusText(string value) { return !string.IsNullOrEmpty(statusText) && value == statusText; }

    private void Start()
    {
        if (source == null) source = GetComponent<AudioSource>();
    }

    private void SetTranscript(string text)
    {
        statusText = null;
        if (resultText != null) resultText.text = text;
    }

    private void Update()
    {
        if (isRecording)
        {
            try { CaptureAvailableAudio(false, false); }
            catch (Exception)
            {
                SetResult("录音读取失败，请检查麦克风后重试");
                FinishSession();
            }
            if (!isFinishing && Time.realtimeSinceStartup - recordingStartedAt >= Mathf.Max(10, recordBufferSeconds) - 1f)
                EndRecord();
        }

        if (sessionRunning && !isRecording && finalDeadline > 0f && Time.realtimeSinceStartup >= finalDeadline)
        {
            SetResult("语音识别结果等待超时，请重试");
            FinishSession();
        }

        if (asrClient == null)
        {
            return;
        }

        if (asrClient.IsReady && !readyStatusDisplayed && isRecording && !isFinishing)
        {
            readyStatusDisplayed = true;
            SetResult("正在识别，请说话…");
        }

        DoubaoStreamingAsrClient.ClientEvent clientEvent;
        while (asrClient != null && asrClient.TryDequeueEvent(out clientEvent))
        {
            if (!string.IsNullOrEmpty(clientEvent.Error))
            {
                Debug.LogError("豆包流式语音识别失败：" + clientEvent.Error);
                SetResult("语音识别失败：" + clientEvent.Error);
                FinishSession();
                continue;
            }

            if (!string.IsNullOrWhiteSpace(clientEvent.Text))
            {
                lastRecognizedText = clientEvent.Text;
                SetTranscript(lastRecognizedText);
            }

            if (clientEvent.IsFinal)
            {
                if (string.IsNullOrEmpty(lastRecognizedText))
                {
                    SetResult("未识别到有效语音，请重试");
                }

                string transcript = lastRecognizedText;
                if (!string.IsNullOrEmpty(transcript))
                {
                    FinalTranscript = transcript;
                    SetTranscript(transcript);
                }
                FinishSession();
                if (!string.IsNullOrEmpty(transcript)) FinalTranscriptReceived?.Invoke(transcript);
            }
        }
    }

    public void StartRecord()
    {
        if (isRecording || sessionRunning)
        {
            return;
        }

        LLM chat = FindObjectOfType<LLM>();
        if (chat != null && chat.IsReplyInProgress)
        {
            SetResult("AI 正在回复，请等待本轮完成后录音");
            return;
        }

        HuoshanKeyManager keys = HuoshanKeyManager.Instance;
        string apiKey = keys.huoshanAsrKey;
        if (!keys.HasAsrConfiguration)
        {
            if (!HuoshanKeyManager.Instance.IsLoading) GetKeyInfo.RequestKeys();
            if (HuoshanKeyManager.Instance.IsLoading)
            {
                SetResult("正在获取语音密钥，请稍后重新按住录音");
                return;
            }
            string hint = HuoshanKeyManager.Instance.GetSpeechConfigurationHint(false);
            SetResult(hint);
            Debug.LogError("豆包语音识别配置不可用：" + hint);
            return;
        }

        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            Application.RequestUserAuthorization(UserAuthorization.Microphone);
            SetResult("请允许麦克风权限后重新按住录音");
            return;
        }

        if (Microphone.devices.Length == 0)
        {
            SetResult("未检测到麦克风");
            return;
        }

        lastReadPosition = 0;
        lastRecognizedText = string.Empty;
        readyStatusDisplayed = false;
        recordedPeak = 0f;
        capturedFrames = 0;
        FinalTranscript = string.Empty;
        finalDeadline = 0f;
        isFinishing = false;
        ++sessionVersion;
        recordingStartedAt = Time.realtimeSinceStartup;
        currentDeviceName = Microphone.devices[0];
        try
        {
            int minimumRate, maximumRate;
            Microphone.GetDeviceCaps(currentDeviceName, out minimumRate, out maximumRate);
            int requestedRate = maximumRate > 0 ? Mathf.Clamp(SampleRate, minimumRate, maximumRate) : SampleRate;
            recordingClip = Microphone.Start(currentDeviceName, true,
                Mathf.Max(10, recordBufferSeconds), requestedRate);
        }
        catch (Exception)
        {
            SetResult("麦克风启动失败，请检查设备与权限");
            FinishSession();
            return;
        }
        if (recordingClip == null)
        {
            SetResult("麦克风启动失败");
            FinishSession();
            return;
        }

        if (recordingClip.frequency <= 0 || recordingClip.channels <= 0)
        {
            SetResult("麦克风返回了无效采样格式");
            Microphone.End(currentDeviceName);
            FinishSession();
            return;
        }

        FindObjectOfType<Voice>()?.StopSpeech();
        asrClient = new DoubaoStreamingAsrClient();
        if (!string.IsNullOrWhiteSpace(apiKey))
            asrClient.Begin(websocketUrl.Trim(), apiKey.Trim(), resourceId.Trim(),
                SystemInfo.deviceUniqueIdentifier + "-" + sessionVersion);
        else
            asrClient.BeginLegacy(keys.legacyAsrUrl, keys.appid, keys.token, keys.legacyAsrResourceId,
                SystemInfo.deviceUniqueIdentifier + "-" + sessionVersion);
        sessionRunning = true;
        isRecording = true;
        SetResult("正在连接豆包语音识别…");
    }

    public void EndRecord()
    {
        if (!isRecording || isFinishing)
        {
            return;
        }

        isFinishing = true;
        buttonReleasedAt = Time.realtimeSinceStartup;
        SetResult("正在收录句尾…");
        tailRoutine = StartCoroutine(FinalizeRecording(sessionVersion));
    }

    private IEnumerator FinalizeRecording(int version)
    {
        yield return new WaitForSecondsRealtime(Mathf.Clamp(tailMilliseconds, 100, 1000) / 1000f);
        tailRoutine = null;
        if (version != sessionVersion || !isRecording || asrClient == null) yield break;
        byte[] finalPcm = null;
        bool captureFailed = false;
        try { finalPcm = CaptureAvailableAudio(true, true); }
        catch (Exception) { captureFailed = true; }
        if (captureFailed)
        {
            SetResult("录音读取失败，请检查麦克风后重试");
            FinishSession();
            yield break;
        }
        Microphone.End(currentDeviceName);
        isRecording = false;
        isFinishing = false;
        float actualSeconds = recordingClip == null ? 0f : capturedFrames / (float)recordingClip.frequency;
        if (recordingClip != null) Destroy(recordingClip);
        recordingClip = null;

        if (buttonReleasedAt - recordingStartedAt < minimumRecordingSeconds || actualSeconds < minimumRecordingSeconds)
        {
            SetResult("录音过短，请按住按钮说完一句话");
            FinishSession();
            yield break;
        }
        if (recordedPeak < minimumAudioPeak)
        {
            SetResult("未检测到有效声音，请检查麦克风后重试");
            FinishSession();
            yield break;
        }

        if (asrClient != null)
        {
            asrClient.CompleteAudio(finalPcm);
            finalDeadline = Time.realtimeSinceStartup + Mathf.Clamp(finalResultTimeoutSeconds, 5f, 20f);
            SetResult("正在生成最终识别结果…");
        }
    }

    /// <summary>
    /// 读取尚未发送的麦克风环形缓冲区。
    /// 结束录音时保留最后一包，由客户端作为协议负包发送。
    /// </summary>
    private byte[] CaptureAvailableAudio(bool flushAll, bool reserveLastPacket)
    {
        if (recordingClip == null || asrClient == null)
        {
            return null;
        }

        int currentPosition = Microphone.GetPosition(currentDeviceName);
        if (currentPosition < 0)
        {
            return null;
        }

        int availableSamples = currentPosition >= lastReadPosition
            ? currentPosition - lastReadPosition
            : recordingClip.samples - lastReadPosition + currentPosition;
        int chunkSamples = recordingClip.frequency * Mathf.Clamp(audioChunkMilliseconds, 100, 200) / 1000;
        byte[] reservedPacket = null;

        while (availableSamples >= chunkSamples || (flushAll && availableSamples > 0))
        {
            int samplesToRead = flushAll
                ? Mathf.Min(chunkSamples, availableSamples)
                : chunkSamples;
            float[] samples = ReadMicrophoneSamples(lastReadPosition, samplesToRead);
            byte[] pcm = ConvertToPcm16(samples, recordingClip.channels, recordingClip.frequency);
            capturedFrames += samplesToRead;

            if (reserveLastPacket)
            {
                if (reservedPacket != null)
                {
                    asrClient.EnqueueAudio(reservedPacket);
                }

                reservedPacket = pcm;
            }
            else
            {
                asrClient.EnqueueAudio(pcm);
            }

            lastReadPosition = (lastReadPosition + samplesToRead) % recordingClip.samples;
            availableSamples -= samplesToRead;
        }

        return reservedPacket;
    }

    private float[] ReadMicrophoneSamples(int startPosition, int sampleFrames)
    {
        int channels = recordingClip.channels;
        float[] result = new float[sampleFrames * channels];
        int firstPartFrames = Mathf.Min(sampleFrames,
            recordingClip.samples - startPosition);
        float[] firstPart = new float[firstPartFrames * channels];
        if (!recordingClip.GetData(firstPart, startPosition))
            throw new InvalidOperationException("Unable to read microphone samples");
        Array.Copy(firstPart, 0, result, 0, firstPart.Length);

        int remainingFrames = sampleFrames - firstPartFrames;
        if (remainingFrames > 0)
        {
            float[] secondPart = new float[remainingFrames * channels];
            if (!recordingClip.GetData(secondPart, 0))
                throw new InvalidOperationException("Unable to read microphone samples");
            Array.Copy(secondPart, 0, result, firstPart.Length, secondPart.Length);
        }

        return result;
    }

    private byte[] ConvertToPcm16(float[] samples, int channels, int sourceRate)
    {
        int frameCount = samples.Length / channels;
        float[] mono = new float[frameCount];

        for (int frame = 0; frame < frameCount; frame++)
        {
            float monoSample = 0f;
            for (int channel = 0; channel < channels; channel++)
            {
                monoSample += samples[frame * channels + channel];
            }

            monoSample = Mathf.Clamp(monoSample / channels, -1f, 1f);
            mono[frame] = monoSample;
            recordedPeak = Mathf.Max(recordedPeak, Mathf.Abs(monoSample));
        }
        int outputFrames = sourceRate == SampleRate ? frameCount : Mathf.RoundToInt(frameCount * (float)SampleRate / sourceRate);
        byte[] pcm = new byte[outputFrames * 2];
        for (int i = 0; i < outputFrames; i++)
        {
            float position = i * (sourceRate / (float)SampleRate);
            int left = Mathf.Min(frameCount - 1, Mathf.FloorToInt(position));
            int right = Mathf.Min(frameCount - 1, left + 1);
            float value = Mathf.Lerp(mono[left], mono[right], position - left);
            short encoded = (short)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * short.MaxValue);
            pcm[2 * i] = (byte)(encoded & 0xff);
            pcm[2 * i + 1] = (byte)((encoded >> 8) & 0xff);
        }
        return pcm;
    }

    private void FinishSession()
    {
        ++sessionVersion;
        if (tailRoutine != null) StopCoroutine(tailRoutine);
        tailRoutine = null;
        if ((isRecording || recordingClip != null) && Microphone.IsRecording(currentDeviceName)) Microphone.End(currentDeviceName);
        isRecording = false;
        isFinishing = false;
        finalDeadline = 0f;
        if (recordingClip != null) Destroy(recordingClip);
        recordingClip = null;
        DoubaoStreamingAsrClient activeClient = asrClient;
        asrClient = null;
        sessionRunning = false;
        readyStatusDisplayed = false;

        if (activeClient != null)
        {
            activeClient.Dispose();
        }
    }

    public void CancelRecord()
    {
        FinishSession();
        if (resultText != null && IsStatusText(resultText.text)) resultText.text = string.Empty;
        statusText = null;
    }

    private void SetResult(string text)
    {
        if (LanguageManager.Instance != null)
        {
            string key = LanguageManager.Instance.FindKeyForChineseText(text);
            if (key != null) text = LanguageManager.Translate(key);
            else if (text.StartsWith("语音识别失败："))
                text = LanguageManager.Translate("asr_failed") + text.Substring("语音识别失败：".Length);
        }
        statusText = text;
        if (resultText != null)
        {
            resultText.text = text;
        }
    }

    private void OnDisable() { FinishSession(); }

    private void OnDestroy()
    {
        if (isRecording)
        {
            Microphone.End(currentDeviceName);
            isRecording = false;
        }

        FinishSession();
    }
}

