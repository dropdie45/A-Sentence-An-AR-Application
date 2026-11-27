using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class JWTAuthorize : MonoBehaviour
{
    private string serverUrl = "https://aiserver.arvreducation.org/";
    public GetKeyInfo getKeyInfo;

    
    // 登录方法，获取 authToken
    public IEnumerator Login(string username, string password)
    {
        string loginUrl = serverUrl + "user/account/token";
        WWWForm form = new WWWForm();
        form.AddField("username", username);
        form.AddField("password", password);

        UnityWebRequest www = UnityWebRequest.Post(loginUrl, form);
        yield return www.SendWebRequest();

        if (www.isNetworkError || www.isHttpError)
        {
            Debug.LogError("Failed to login: " + www.error);
            TokenManager.Instance.authToken = "";
        }
        else
        {
            string jsonResponse = www.downloadHandler.text;
            Debug.Log("Auth Token: " + jsonResponse);
            // 假设服务器返回一个 JSON 对象，包含 authToken 字段
            AuthResponse response = JsonUtility.FromJson<AuthResponse>(jsonResponse);
            string authToken = response.token;

            // 你可以将 authToken 存储在一个全局变量或单例管理器中，以便后续使用
            TokenManager.Instance.authToken = authToken;
            // 记录过期时间：12天后
            TokenManager.Instance.expireTime = DateTime.UtcNow.AddDays(12).ToString("o");
            Debug.Log("222"+TokenManager.Instance.authToken);
            getKeyInfo.SendRequestFirst();
        }
    }
    
   
    
}

// 用于解析服务器响应的类
[System.Serializable]
public class AuthResponse
{
    public string error_message;
    public string token;
}