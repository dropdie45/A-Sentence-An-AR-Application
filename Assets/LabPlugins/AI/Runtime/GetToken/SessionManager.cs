using System.IO;
using UnityEngine;

[System.Serializable]
public class SessionData
{
    public string token;
    public string userId;
    public string expireTime; // UTC时间，ISO 8601格式，token过期时间
    public bool isGuest;      // 是否是游客登录
    public string loginTime;  // 登录时间
}

public class SessionManager : MonoBehaviour
{
    private string filePath;

    void Awake()
    {
        // 设置文件路径
        filePath = Path.Combine(Application.persistentDataPath, "session.json");
        Debug.Log(filePath);
    }

    // 保存会话信息
    public void SaveSession(SessionData sessionData)
    {
        string json = JsonUtility.ToJson(sessionData);
        File.WriteAllText(filePath, json);
    }

    // 读取会话信息
    public SessionData LoadSession()
    {
        if (File.Exists(filePath))
        {
            string json = File.ReadAllText(filePath);
            return JsonUtility.FromJson<SessionData>(json);
        }
        else
        {
            Debug.LogWarning("Session file not found: " + filePath);
            return null;
        }
    }

    // 清除会话信息
    public void ClearSession()
    {
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }
}