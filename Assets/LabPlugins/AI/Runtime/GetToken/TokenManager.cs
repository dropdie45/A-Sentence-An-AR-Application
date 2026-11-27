using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// TokenManager 单例，用于存储全局的 authToken
public class TokenManager : MonoBehaviour
{
    public static TokenManager Instance { get; private set; }

    public string authToken;
    public string expireTime; // UTC时间，ISO 8601格式，token过期时间

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}