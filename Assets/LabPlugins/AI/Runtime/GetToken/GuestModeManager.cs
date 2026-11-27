using UnityEngine;
using System.IO;

public class GuestModeManager : MonoBehaviour
{
    public static GuestModeManager Instance { get; private set; }

    public bool IsGuestMode { get; private set; }

    private string filePath;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // 设置文件路径
        filePath = Path.Combine(Application.persistentDataPath, "session.json");

        // 检查是否是游客登录
        CheckGuestMode();
    }

    private void CheckGuestMode()
    {
        // 直接从文件读取，不依赖 SessionManager
        if (File.Exists(filePath))
        {
            string json = File.ReadAllText(filePath);
            SessionData sessionData = JsonUtility.FromJson<SessionData>(json);
            IsGuestMode = sessionData != null && sessionData.isGuest;
            Debug.Log("[GuestModeManager] 游客模式检查: " + IsGuestMode);
        }
        else
        {
            IsGuestMode = false;
            Debug.Log("[GuestModeManager] 未找到会话文件，非游客模式");
        }
    }

    // 设置游客模式（从外部调用）
    public void SetGuestMode(bool isGuest)
    {
        IsGuestMode = isGuest;
        Debug.Log("[GuestModeManager] 设置游客模式: " + isGuest);
    }

    // 清除游客模式状态（用于退出登录时）
    public void ClearGuestMode()
    {
        IsGuestMode = false;
    }
}
