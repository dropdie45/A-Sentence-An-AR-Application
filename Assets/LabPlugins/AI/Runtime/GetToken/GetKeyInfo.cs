using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

public class GetKeyInfo : MonoBehaviour
{
    private const string ServerUrl = "https://aiserver.arvreducation.org/user/key/get";
    private static Coroutine activeRequest;
    private static string loadingToken;
    private static int requestVersion;

    public void SendRequestFirst()
    {
        RequestKeys();
    }

    public static void ClearChatConfiguration()
    {
        HuoshanKeyManager manager = HuoshanKeyManager.Instance;
        ++requestVersion;
        if (activeRequest != null) manager.StopCoroutine(activeRequest);
        activeRequest = null;
        loadingToken = null;
        manager.IsLoading = false;
        manager.huoshanArk = null;
        manager.huoshanModel = null;
        manager.huoshanTtsKey = null;
        manager.huoshanAsrKey = null;
        manager.appid = null;
        manager.token = null;
        manager.KeyResponseReceived = false;
        manager.HasTtsKeyField = false;
        manager.HasAsrKeyField = false;
        manager.KeyRequestError = null;
    }

    public static void RequestKeys()
    {
        string token = TokenManager.Instance.authToken;
        if (string.IsNullOrEmpty(token) || token == "GUEST_TOKEN") return;
        HuoshanKeyManager manager = HuoshanKeyManager.Instance;
        if (activeRequest != null && loadingToken == token) return;
        if (activeRequest != null) manager.StopCoroutine(activeRequest);

        manager.huoshanArk = null;
        manager.huoshanModel = null;
        manager.huoshanTtsKey = null;
        manager.huoshanAsrKey = null;
        manager.IsLoading = true;
        manager.appid = null;
        manager.token = null;
        manager.KeyResponseReceived = false;
        manager.HasTtsKeyField = false;
        manager.HasAsrKeyField = false;
        manager.KeyRequestError = null;
        loadingToken = token;
        int version = ++requestVersion;
        // 密钥管理器跨场景存活，登录跳转不会中断密钥获取。
        activeRequest = manager.StartCoroutine(SendRequest(token, version, manager));
    }

    private static IEnumerator SendRequest(string token, int version, HuoshanKeyManager manager)
    {
        try
        {
            using (UnityWebRequest request = UnityWebRequest.Get(ServerUrl))
            {
                request.timeout = 30;
                request.SetRequestHeader("Authorization", "Bearer " + token);
                yield return request.SendWebRequest();

                // 账号已切换或退出时，丢弃旧账号的响应。
                if (version != requestVersion || TokenManager.Instance.authToken != token) yield break;
                if (request.isNetworkError || request.isHttpError)
                {
                    manager.KeyRequestError = "获取服务器密钥失败（HTTP " + request.responseCode + "）：" + request.error;
                    Debug.LogError("获取服务器密钥失败: " + request.error);
                    if (request.responseCode == 401)
                    {
                        FindObjectOfType<SessionManager>()?.ClearSession();
                        TokenManager.Instance.authToken = string.Empty;
                        SceneManager.LoadScene("Login");
                    }
                    yield break;
                }

                UserData userData = null;
                try
                {
                    JObject configuration = JObject.Parse(request.downloadHandler.text);
                    userData = configuration.ToObject<UserData>();
                    manager.HasTtsKeyField = configuration.Property("huoshanTtsKey") != null;
                    manager.HasAsrKeyField = configuration.Property("huoshanAsrKey") != null;
                }
                catch (Exception)
                {
                    manager.KeyRequestError = "服务器密钥响应格式无效，请检查后端接口";
                    Debug.LogError(manager.KeyRequestError);
                }
                if (userData == null)
                {
                    if (manager.KeyRequestError == null) manager.KeyRequestError = "服务器未返回账号密钥配置";
                    Debug.LogError("服务器未返回密钥配置");
                    yield break;
                }

                XinghuoKeyManager.Instance.x_appid = userData.xinghuoappid;
                XinghuoKeyManager.Instance.api_secret = userData.xinghuoapiSecret;
                XinghuoKeyManager.Instance.api_key = userData.xinghuoapiKey;
                XinghuoKeyManager.Instance.hosturl = userData.xinghuoUrl;
                BaiduKeyManager.Instance.api_key = userData.baiduApikey;
                BaiduKeyManager.Instance.api_secret = userData.baiduSecretkey;
                manager.appid = FirstNotEmpty(userData.doubaoAppId, userData.doubaoAppid, userData.doubao_appid, userData.huoshanAppid);
                manager.token = FirstNotEmpty(userData.doubaoAccessKey, userData.doubaoToken, userData.doubao_token, userData.huoshanToken);
                manager.legacyTtsUrl = FirstNotEmpty(userData.doubaoTtsUrl, userData.doubao_tts_url, "https://openspeech.bytedance.com/api/v1/tts");
                manager.legacyTtsCluster = FirstNotEmpty(userData.doubaoTtsCluster, userData.doubao_tts_cluster, "volcano_tts");
                manager.legacyAsrUrl = FirstNotEmpty(userData.doubaoStreamingAsrUrl, userData.doubao_streaming_asr_url, "wss://openspeech.bytedance.com/api/v3/sauc/bigmodel");
                manager.legacyAsrResourceId = FirstNotEmpty(userData.doubaoStreamingAsrResourceId, userData.doubao_streaming_asr_resource_id, "volc.bigasr.sauc.duration");
                manager.huoshanArk = userData.huoshanArk == null ? null : userData.huoshanArk.Trim();
                manager.huoshanModel = userData.huoshanModel == null ? null : userData.huoshanModel.Trim();
                manager.huoshanTtsKey = userData.huoshanTtsKey == null ? null : userData.huoshanTtsKey.Trim();
                manager.huoshanAsrKey = userData.huoshanAsrKey == null ? null : userData.huoshanAsrKey.Trim();
                manager.KeyResponseReceived = true;
                if (!manager.HasChatConfiguration)
                    Debug.LogWarning("服务器密钥中缺少 huoshanArk 或 huoshanModel，请配置火山方舟密钥和模型 ID");
                else
                    Debug.Log("已获取火山方舟密钥配置");
            }
        }
        finally
        {
            if (version == requestVersion)
            {
                manager.IsLoading = false;
                activeRequest = null;
                loadingToken = null;
                if (manager.KeyResponseReceived)
                {
                    if (!manager.HasTtsConfiguration)
                        Debug.LogWarning(manager.GetSpeechConfigurationHint(true));
                    if (!manager.HasAsrConfiguration)
                        Debug.LogWarning(manager.GetSpeechConfigurationHint(false));
                }
            }
        }
    }

    private static string FirstNotEmpty(params string[] values)
    {
        foreach (string value in values)
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        return null;
    }
}

[Serializable]
public class UserData
{
    public int id;
    public string username;
    public string xinghuoappid;
    public string xinghuoapiSecret;
    public string xinghuoapiKey;
    public string xinghuoUrl;
    public string baiduApikey;
    public string baiduSecretkey;
    public string huoshanAppid;
    public string huoshanToken;
    public string huoshanArk;
    public string huoshanModel;
    public string huoshanTtsKey;
    public string huoshanAsrKey;
    public string doubaoAppId, doubaoAppid, doubao_appid;
    public string doubaoAccessKey, doubaoToken, doubao_token;
    public string doubaoTtsUrl, doubao_tts_url, doubaoTtsCluster, doubao_tts_cluster;
    public string doubaoStreamingAsrUrl, doubao_streaming_asr_url;
    public string doubaoStreamingAsrResourceId, doubao_streaming_asr_resource_id;
    public string createtime;
    public string modifytime;
}
