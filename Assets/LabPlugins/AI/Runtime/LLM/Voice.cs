using System;
using System.Collections;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

public class Voice : MonoBehaviour
{
    [SerializeField] private bool useSmallModel = true;
    public AudioSource AS;
    [Tooltip("SeedTTS 2.0 音色 ID，从豆包语音控制台音色库复制。")]
    public string VoiceType = "zh_male_qingcang_uranus_bigtts";
    [Tooltip("豆包 V1 语音合成音色 ID。")]
    public string LegacyVoiceType = "zh_male_qingcang_mars_bigtts";
    [SerializeField] private string smallModelVoiceType = "BV061_streaming";
    [Range(0.5f, 2f)] public float SpeechSpeed = 1f;
    [HideInInspector] public string SpeechL;
    public string SpeechText;
    [HideInInspector] public string Emo;
    public LLM llm;

    [Header("豆包 SeedTTS 2.0")]
    [SerializeField] private string resourceId = "seed-tts-2.0";
    [SerializeField] private string synthesisUrl = "https://openspeech.bytedance.com/api/v3/tts/unidirectional";
    private UnityWebRequest activeRequest;
    private Coroutine synthesisRoutine;
    private AudioClip generatedClip;
    private AudioSource playbackSource;
    private TtsPcmBuffer streamingAudio;
    private const int SampleRate = 24000;
    private const int RequestTimeoutSeconds = 60;
    private const int MaxBufferedSeconds = 120;
    [Tooltip("保留字段以兼容旧场景序列化；当前使用完整非流式 AudioClip 播放以避免 Unity 2018.4 FMOD 流式回调卡顿重复。")]
    [Range(0.1f, 1f)] public float StreamPrebufferSeconds = 0.25f;
    private int generation;
    public event Action AfterPlaying;

    public void Start()
    {
        if (string.IsNullOrWhiteSpace(VoiceType)) VoiceType = "zh_male_qingcang_uranus_bigtts";
        if (SpeechSpeed <= 0f) SpeechSpeed = 1f;
        UseOtherScripts();
    }

    public void UseOtherScripts()
    {
        if (llm == null) llm = FindObjectOfType<LLM>();
        if (AS == null) AS = GetComponent<AudioSource>();
    }

    private AudioSource ResolvePlaybackSource()
    {
        foreach (LipSyncAudioBridge bridge in FindObjectsOfType<LipSyncAudioBridge>())
        {
            if (!bridge.isActiveAndEnabled || (bridge.voiceScript != null && bridge.voiceScript != this))
                continue;

            AudioSource target = bridge.targetAudioSource != null
                ? bridge.targetAudioSource : bridge.GetComponent<AudioSource>();
            if (target != null && target.isActiveAndEnabled)
                return target;
        }
        return AS != null ? AS : GetComponent<AudioSource>();
    }

    public void MergeVoice()
    {
        MergeVoice(llm == null ? string.Empty : llm.XFBackMessage);
    }

    public void MergeVoice(string text)
    {
        SpeechText = text ?? string.Empty;
        StopSpeech();
        synthesisRoutine = StartCoroutine(RunSafely(SendTTSRequest()));
    }

    private IEnumerator RunSafely(IEnumerator routine)
    {
        try
        {
            while (true)
            {
                bool hasNext;
                object next = null;
                string error = null;
                try
                {
                    hasNext = routine.MoveNext();
                    if (hasNext) next = routine.Current;
                }
                catch (Exception e) { hasNext = false; error = e.Message; }
                if (error != null)
                {
                    StopStreamPlayback();
                    Debug.LogError("豆包语音合成失败：" + error);
                }
                if (!hasNext) yield break;
                yield return next;
            }
        }
        finally
        {
            IDisposable disposable = routine as IDisposable;
            if (disposable != null) disposable.Dispose();
        }
    }

    public IEnumerator SendTTSRequest()
    {
        string text = SpeechText;
        if (string.IsNullOrWhiteSpace(text)) yield break;
        HuoshanKeyManager keys = HuoshanKeyManager.Instance;
        if (!(useSmallModel ? keys.HasLegacySpeechConfiguration : keys.HasTtsConfiguration) && !keys.IsLoading)
            GetKeyInfo.RequestKeys();
        float deadline = Time.realtimeSinceStartup + 31f;
        while (keys.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;
        if (useSmallModel && (keys.IsLoading || !keys.HasLegacySpeechConfiguration))
        {
            Debug.LogError("豆包小模型语音合成需要服务器配置 AppID 和 Access Token。");
            yield break;
        }
        if (keys.IsLoading || !keys.HasTtsConfiguration)
        {
            Debug.LogError("豆包语音合成配置不可用：" + keys.GetSpeechConfigurationHint(true));
            yield break;
        }
        bool legacy = useSmallModel || string.IsNullOrWhiteSpace(keys.huoshanTtsKey);
        string speaker = useSmallModel ? smallModelVoiceType : (legacy ? LegacyVoiceType : VoiceType);
        if (string.IsNullOrWhiteSpace(speaker))
        { Debug.LogError("豆包语音合成音色 ID 为空。"); yield break; }

        int version = generation;
        JObject payload = legacy ? null : new JObject
        {
            ["user"] = new JObject { ["uid"] = SystemInfo.deviceUniqueIdentifier },
            ["req_params"] = new JObject
            {
                ["text"] = text,
                ["speaker"] = speaker.Trim(),
                ["audio_params"] = new JObject
                {
                    ["format"] = "pcm",
                    ["sample_rate"] = 24000,
                    ["speech_rate"] = Mathf.RoundToInt((Mathf.Clamp(SpeechSpeed, 0.5f, 2f) - 1f) * 100f)
                },
                ["additions"] = "{}"
            }
        };
        if (legacy)
        {
            payload = new JObject
            {
                ["app"] = new JObject
                {
                    ["appid"] = keys.appid, ["token"] = keys.token, ["cluster"] = keys.legacyTtsCluster
                },
                ["user"] = new JObject { ["uid"] = SystemInfo.deviceUniqueIdentifier },
                ["audio"] = new JObject
                {
                    ["voice_type"] = speaker.Trim(), ["encoding"] = "pcm", ["rate"] = SampleRate,
                    ["speed_ratio"] = Mathf.Clamp(SpeechSpeed, 0.5f, 2f), ["volume_ratio"] = 1f, ["pitch_ratio"] = 1f
                },
                ["request"] = new JObject
                {
                    ["reqid"] = Guid.NewGuid().ToString(), ["text"] = text,
                    ["text_type"] = "plain", ["operation"] = "query"
                }
            };
            Debug.Log("豆包语音合成使用服务器 AppID/Token 兼容路径（与参考代码一致）");
        }
        for (int attempt = 0; attempt < 2; attempt++)
        {
            using (UnityWebRequest request = new UnityWebRequest(legacy ? keys.legacyTtsUrl : synthesisUrl, "POST"))
            {
                activeRequest = request;
                try
                {
                    request.timeout = RequestTimeoutSeconds;
                    request.SetRequestHeader("Content-Type", "application/json");
                    if (legacy) request.SetRequestHeader("Authorization", "Bearer;" + keys.token);
                    else
                    {
                        request.SetRequestHeader("X-Api-Key", keys.huoshanTtsKey);
                        request.SetRequestHeader("X-Api-Resource-Id", resourceId);
                        request.SetRequestHeader("X-Api-Request-Id", Guid.NewGuid().ToString());
                    }
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)));
                    TtsPcmBuffer audio = new TtsPcmBuffer(SampleRate * MaxBufferedSeconds);
                    streamingAudio = audio;
                    request.downloadHandler = legacy ? (DownloadHandler)new DownloadHandlerBuffer() : new TtsStreamDownloadHandler(audio);
                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        if (version != generation) yield break;
                        if (audio.Error != null)
                        {
                            request.Abort();
                            throw new InvalidOperationException(audio.Error);
                        }
                        yield return null;
                    }
                    if (version != generation) yield break;
                    Debug.Log("豆包语音合成响应完成，HTTP " + request.responseCode + "，路径=" + (legacy ? "AppID/Token" : "API Key"));
                    if (audio.Error != null) throw new InvalidOperationException(audio.Error);
                    if (request.isNetworkError || request.isHttpError)
                    {
                        StopStreamPlayback();
                        string logId = request.GetResponseHeader("X-Tt-Logid");
                        string trace = string.IsNullOrEmpty(logId) ? string.Empty : "，LogID=" + logId;
                        if (request.responseCode == 403 && useSmallModel && attempt == 0 &&
                            !string.IsNullOrWhiteSpace(LegacyVoiceType) && speaker.Trim() != LegacyVoiceType.Trim())
                        {
                            Debug.LogWarning("豆包拒绝了天才童声请求（HTTP 403），请检查 AppID 的小模型服务和音色权限。本次使用原 V1 音色重试" + trace);
                            speaker = LegacyVoiceType;
                            payload["audio"]["voice_type"] = speaker.Trim();
                            payload["request"]["reqid"] = Guid.NewGuid().ToString();
                            continue;
                        }
                        Debug.LogError("豆包语音合成请求失败（HTTP " + request.responseCode + "），音色=" + speaker.Trim() + trace + "：" + request.error);
                        yield break;
                    }

                    if (legacy)
                    {
                        JObject response = JObject.Parse(request.downloadHandler.text);
                        int code = (int?)response["code"] ?? -1;
                        if (code != 0 && code != 3000)
                            throw new InvalidOperationException("豆包兼容合成服务错误 " + code + "：" + (string)response["message"]);
                        string encoded = (string)response["data"];
                        if (string.IsNullOrEmpty(encoded)) throw new FormatException("合成服务没有返回音频");
                        byte[] pcm = Convert.FromBase64String(encoded);
                        if (pcm.Length == 0 || pcm.Length % 2 != 0) throw new FormatException("合成音频不是完整的 PCM16 数据");
                        Debug.Log("豆包语音合成收到音频，PCM 字节数=" + pcm.Length);
                        audio.AddPcm(pcm);
                        audio.End();
                    }

                    if (!audio.HasEnded) throw new FormatException("合成响应未收到结束标记");
                    if (!audio.HasAudio) throw new FormatException("合成响应不包含音频");
                    float[] pcmSamples = audio.ToArray();
                    Debug.Log("豆包语音合成完成，文本长度=" + text.Length + "，音频秒数=" +
                        (pcmSamples.Length / (double)SampleRate).ToString("F2"));
                    StartClipPlayback(pcmSamples);
                    while (version == generation)
                    {
                        if (playbackSource == null || !playbackSource.isActiveAndEnabled) break;
                        if (!playbackSource.isPlaying && !AudioListener.pause) break;
                        yield return null;
                    }
                    if (version != generation) yield break;
                    StopStreamPlayback();
                    AfterPlaying?.Invoke();
                }
                finally
                {
                    if (activeRequest == request) activeRequest = null;
                }
            }
            yield break;
        }
    }

    private void StartClipPlayback(float[] pcmSamples)
    {
        if (pcmSamples == null || pcmSamples.Length == 0)
            throw new FormatException("合成响应不包含音频");
        AudioSource source = ResolvePlaybackSource();
        if (source == null || !source.isActiveAndEnabled)
            throw new InvalidOperationException("角色语音播放源未启用，请检查模型是否激活");

        OVRLipSyncContext lipSync = source.GetComponent<OVRLipSyncContext>();
        if (lipSync != null) lipSync.audioLoopback = true;

        if (generatedClip != null) Destroy(generatedClip);
        generatedClip = AudioClip.Create("DoubaoSeedTts2", pcmSamples.Length, 1, SampleRate, false);
        generatedClip.SetData(pcmSamples, 0);

        source.Stop();
        source.clip = generatedClip;
        originalLoop = source.loop;
        originalPitch = source.pitch;
        playbackSource = source;
        source.loop = false;
        source.pitch = 1f;
        source.time = 0f;
        source.Play();
        Debug.Log("豆包语音开始播放，播放源=" + source.gameObject.name + "，采样数=" + pcmSamples.Length + "，采样率=" + SampleRate + "，静音=" + source.mute + "，音量=" + source.volume);
    }

    private bool originalLoop;
    private float originalPitch;

    private void StopStreamPlayback()
    {
        if (playbackSource != null)
        {
            playbackSource.Stop();
            playbackSource.loop = originalLoop;
            playbackSource.pitch = originalPitch;
            if (playbackSource.clip == generatedClip) playbackSource.clip = null;
        }
        playbackSource = null;
        if (streamingAudio != null) streamingAudio.Cancel();
        streamingAudio = null;
        if (generatedClip != null) Destroy(generatedClip);
        generatedClip = null;
    }

    // 只保存尚未播放的采样，音频线程不调用 Unity API、不分配数组。
    private sealed class TtsPcmBuffer
    {
        private readonly object gate = new object();
        private readonly float[] samples;
        private int read, write, count;
        private int pendingByte = -1;
        private bool ended, cancelled, hasAudio;
        private string error;
        private long totalSamples;

        public TtsPcmBuffer(int capacity) { samples = new float[capacity]; }
        public int BufferedSamples { get { lock (gate) return count; } }
        public bool HasEnded { get { lock (gate) return ended; } }
        public bool HasAudio { get { lock (gate) return hasAudio; } }
        public string Error { get { lock (gate) return error; } }
        public long TotalSamples { get { lock (gate) return totalSamples; } }

        public void AddPcm(byte[] bytes)
        {
            lock (gate)
            {
                if (cancelled || error != null) return;
                if (ended) throw new FormatException("结束标记之后收到音频");
                int required = (bytes.Length + (pendingByte >= 0 ? 1 : 0)) / 2;
                if (required > samples.Length - count) throw new InvalidOperationException("语音播放缓冲超过 " + MaxBufferedSeconds + " 秒，请重试");
                foreach (byte value in bytes)
                {
                    if (pendingByte < 0) { pendingByte = value; continue; }
                    samples[write] = (short)(pendingByte | (value << 8)) / 32768f;
                    write = (write + 1) % samples.Length;
                    count++;
                    hasAudio = true;
                    pendingByte = -1;
                }
                totalSamples += required;
            }
        }

        public void End()
        {
            lock (gate)
            {
                if (pendingByte >= 0) throw new FormatException("合成音频不是完整的 PCM16 数据");
                ended = true;
            }
        }

        public void Fail(string message) { lock (gate) { error = message; count = 0; } }
        public void Cancel() { lock (gate) { cancelled = true; count = 0; } }

        public float[] ToArray()
        {
            lock (gate)
            {
                if (cancelled || error != null || count <= 0) return new float[0];
                float[] result = new float[count];
                for (int i = 0; i < count; i++)
                    result[i] = samples[(read + i) % samples.Length];
                return result;
            }
        }
    }

    private sealed class TtsStreamDownloadHandler : DownloadHandlerScript
    {
        private readonly TtsPcmBuffer audio;
        private readonly Decoder decoder = new UTF8Encoding(false, true).GetDecoder();
        private readonly StringBuilder pending = new StringBuilder();
        private readonly char[] characters = new char[32768];

        public TtsStreamDownloadHandler(TtsPcmBuffer audio) : base(new byte[32768]) { this.audio = audio; }

        protected override bool ReceiveData(byte[] data, int length)
        {
            if (data == null || length == 0) return true;
            try
            {
                int offset = 0;
                while (offset < length)
                {
                    int bytesUsed, charsUsed;
                    bool completed;
                    decoder.Convert(data, offset, length - offset, characters, 0, characters.Length,
                        false, out bytesUsed, out charsUsed, out completed);
                    offset += bytesUsed;
                    ProcessCharacters(charsUsed);
                }
                return audio.Error == null;
            }
            catch (Exception e) { audio.Fail(e.Message); return false; }
        }

        private void ProcessCharacters(int length)
        {
            for (int i = 0; i < length; i++)
            {
                if (characters[i] == '\n') ParseLine();
                else
                {
                    pending.Append(characters[i]);
                    if (pending.Length > 4 * 1024 * 1024) throw new FormatException("合成响应单行过大");
                }
            }
        }

        private void ParseLine()
        {
            string line = pending.ToString().Trim();
            pending.Length = 0;
            if (line.Length == 0) return;
            JObject chunk = JObject.Parse(line);
            if (chunk["code"] == null) throw new FormatException("合成响应缺少状态码");
            int code = (int)chunk["code"];
            if (code == 20000000) { audio.End(); return; }
            if (code != 0) throw new InvalidOperationException("合成服务错误 " + code + "：" + (string)chunk["message"]);
            string data = (string)chunk["data"];
            if (!string.IsNullOrEmpty(data)) audio.AddPcm(Convert.FromBase64String(data));
        }

        protected override void CompleteContent()
        {
            try
            {
                byte[] empty = new byte[0];
                ProcessCharacters(decoder.GetChars(empty, 0, 0, characters, 0, true));
                ParseLine();
                if (!audio.HasEnded) audio.Fail("合成响应未收到结束标记");
            }
            catch (Exception e) { audio.Fail(e.Message); }
        }
    }

    public void StopSpeech()
    {
        ++generation;
        if (synthesisRoutine != null) StopCoroutine(synthesisRoutine);
        synthesisRoutine = null;
        if (activeRequest != null) { activeRequest.Abort(); activeRequest.Dispose(); activeRequest = null; }
        StopStreamPlayback();
    }

    private void OnDisable() { StopSpeech(); }
    private void OnDestroy()
    {
        StopSpeech();
    }
}
