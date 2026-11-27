using UnityEngine;

public class HuoshanKeyManager : MonoBehaviour
{
    private static HuoshanKeyManager instance;

    public static HuoshanKeyManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<HuoshanKeyManager>();
                if (instance == null)
                {
                    GameObject obj = new GameObject("HuoshanKeyManager");
                    instance = obj.AddComponent<HuoshanKeyManager>();
                }
            }
            return instance;
        }
    }

    public string appid { get; set; }
    public string token { get; set; }
    public string huoshanArk { get; set; }
    public string huoshanModel { get; set; }
    public string huoshanTtsKey { get; set; }
    public string huoshanAsrKey { get; set; }
    public bool IsLoading { get; set; }
    public bool KeyResponseReceived { get; set; }
    public bool HasTtsKeyField { get; set; }
    public bool HasAsrKeyField { get; set; }
    public string KeyRequestError { get; set; }
    public string legacyTtsUrl { get; set; } = "https://openspeech.bytedance.com/api/v1/tts";
    public string legacyTtsCluster { get; set; } = "volcano_tts";
    public string legacyAsrUrl { get; set; } = "wss://openspeech.bytedance.com/api/v3/sauc/bigmodel";
    public string legacyAsrResourceId { get; set; } = "volc.bigasr.sauc.duration";
    public bool HasLegacySpeechConfiguration
    {
        get { return !string.IsNullOrWhiteSpace(appid) && !string.IsNullOrWhiteSpace(token); }
    }
    public bool HasTtsConfiguration
    {
        get { return !string.IsNullOrWhiteSpace(huoshanTtsKey) || HasLegacySpeechConfiguration; }
    }
    public bool HasAsrConfiguration
    {
        get { return !string.IsNullOrWhiteSpace(huoshanAsrKey) || HasLegacySpeechConfiguration; }
    }

    public string GetSpeechConfigurationHint(bool synthesis)
    {
        string loginToken = TokenManager.Instance.authToken;
        if (string.IsNullOrEmpty(loginToken) || loginToken == "GUEST_TOKEN")
            return "请先登录普通账号获取语音密钥";
        if (IsLoading) return "正在获取语音密钥，请稍后重试";
        if (!string.IsNullOrEmpty(KeyRequestError)) return KeyRequestError;
        string field = synthesis ? "huoshanTtsKey" : "huoshanAsrKey";
        if (HasLegacySpeechConfiguration) return "已取得服务器 AppID/Token，可使用参考代码的语音鉴权方式";
        if (KeyResponseReceived && !(synthesis ? HasTtsKeyField : HasAsrKeyField))
            return "服务器未返回完整语音配置，请填写现有火山 AppID/Token，或新版 " + field;
        if (KeyResponseReceived)
            return "当前账号的 " + field + " 未填写，请在新版管理后台配置语音 API Key 后重新登录";
        return "尚未取得服务器语音配置，请重新登录或检查网络";
    }

    public bool HasChatConfiguration
    {
        get { return !string.IsNullOrEmpty(huoshanArk) && !string.IsNullOrEmpty(huoshanModel); }
    }

    private HuoshanKeyManager()
    {
        // 私有构造函数，确保只能通过Instance属性访问实例
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
    }
}
