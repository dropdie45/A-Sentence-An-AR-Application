using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class LogOut : MonoBehaviour
{
    public Button logoutButton;          // 普通点击按钮
    public Button longPressLogoutButton; // 专门的长按按钮
    
    private SessionManager sessionManager;
    private SessionData sessionData = new SessionData();

    private float longPressDuration = 1.5f; // 设定为 2 秒
    private float pressStartTime = 0f;
    private bool isPressing = false;

    void Start()
    {
        sessionManager = FindObjectOfType<SessionManager>();

        // 1. 普通按钮：点一下就走
        if (logoutButton != null)
        {
            logoutButton.onClick.AddListener(Logout);
        }

        // 2. 长按按钮：配置事件系统
        if (longPressLogoutButton != null)
        {
            EventTrigger trigger = longPressLogoutButton.gameObject.GetComponent<EventTrigger>();
            if (trigger == null) trigger = longPressLogoutButton.gameObject.AddComponent<EventTrigger>();

            // 监听按下
            EventTrigger.Entry pointerDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            pointerDown.callback.AddListener((data) => {
                isPressing = true;
                pressStartTime = Time.time;
                Debug.Log("开始长按计时...");
            });
            trigger.triggers.Add(pointerDown);

            // 监听抬起（用于取消计时）
            EventTrigger.Entry pointerUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            pointerUp.callback.AddListener((data) => {
                isPressing = false; 
                Debug.Log("长按中断");
            });
            trigger.triggers.Add(pointerUp);
        }
    }

    void Update()
    {
        if (isPressing)
        {
            // 只要按下时间超过持续时间，立即执行
            if (Time.time - pressStartTime >= longPressDuration)
            {
                isPressing = false; // 必须立即设为 false，防止重复进入 Logout()
                Debug.Log("长按满 2 秒，执行退出");
                Logout();
            }
        }
    }

    public void Logout()
    {
        // --- 数据清理逻辑 ---
        if (sessionManager == null) sessionManager = FindObjectOfType<SessionManager>();

        sessionData.token = "";
        sessionData.userId = "";
        if (sessionManager != null) sessionManager.SaveSession(sessionData);

        // 重置所有单例管理器
        ResetAllManagers();

        Debug.Log("<color=yellow>登出成功</color>");

        // 激活登录物体并跳场景
        LoginManagerNew loginManager = FindObjectOfType<LoginManagerNew>();
        if (loginManager != null) loginManager.gameObject.SetActive(true);

        SceneManager.LoadScene("Login");
    }

    private void ResetAllManagers()
    {
        GetKeyInfo.ClearChatConfiguration();
        if (TokenManager.Instance != null) {
            TokenManager.Instance.authToken = "";
            TokenManager.Instance.expireTime = "";
        }
        if (XinghuoKeyManager.Instance != null) {
            XinghuoKeyManager.Instance.x_appid = null;
            XinghuoKeyManager.Instance.api_secret = null;
            XinghuoKeyManager.Instance.api_key = null;
            XinghuoKeyManager.Instance.hosturl = null;
        }
        if (BaiduKeyManager.Instance != null) {
            BaiduKeyManager.Instance.api_key = null;
            BaiduKeyManager.Instance.api_secret = null;
        }
        if (HuoshanKeyManager.Instance != null) {
            HuoshanKeyManager.Instance.appid = null;
            HuoshanKeyManager.Instance.token = null;
            HuoshanKeyManager.Instance.huoshanArk = null;
            HuoshanKeyManager.Instance.huoshanModel = null;
        }
    }
}
