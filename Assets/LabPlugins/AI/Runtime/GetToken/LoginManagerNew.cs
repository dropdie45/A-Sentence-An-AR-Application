using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;
using UnityEngine.Networking;

public class LoginManagerNew: MonoBehaviour
{
    private const string RecordingLatestUrl = "https://aiserver.arvreducation.org/unity/recording/latest";
    private const float RecordingTypeInterval = 0.03f;
    [SerializeField] private string nextScene = "AI";
    public InputField usernameInputField;
    public InputField passwordInputField;
    public Button loginButton;
    public Button guestLoginButton;
    public Text errorMessage;

    public GetKeyInfo getKeyInfo;
    private JWTAuthorize jwtTest;
    private SessionManager sessionManager;
    private SessionData sessionData = new SessionData();
    private Coroutine recordingPollingCoroutine;
    private string lastRecordingRecordKey;
    private bool hasRecordingBaseline;
    private bool recordingConfigAvailable;

    private static LoginManagerNew _instance;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(_instance.gameObject);
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        Debug.Log("进入Login");
        jwtTest = FindObjectOfType<JWTAuthorize>();
        sessionManager = FindObjectOfType<SessionManager>();
        loginButton.onClick.RemoveAllListeners();
        loginButton.onClick.AddListener(OnLoginButtonClick);
        loginButton.interactable = true;
        passwordInputField.contentType = InputField.ContentType.Password;
        passwordInputField.asteriskChar = '*';
        passwordInputField.text = "";
        ShowLoginMessage("请输入用户密码");

        if (guestLoginButton != null)
        {
            guestLoginButton.onClick.RemoveAllListeners();
            guestLoginButton.onClick.AddListener(OnGuestLoginButtonClick);
        }

        // 检查是否已登录（普通登录或游客登录）
        CheckAutoLogin();
    }

    private bool CheckAutoLogin()
    {
        SessionData loadedSessionData = sessionManager.LoadSession();

        if (loadedSessionData == null)
        {
            return false;
        }

        // 检查是否是游客登录
        if (loadedSessionData.isGuest)
        {
            GetKeyInfo.ClearChatConfiguration();
            Debug.Log("游客登录状态，直接跳转到主场景");
            LoadNextScene();
            return true;
        }

        usernameInputField.text = loadedSessionData.userId ?? "";

        // 检查普通登录的Token
        if (string.IsNullOrEmpty(loadedSessionData.token))
        {
            return false;
        }

        // 检查 token 是否过期
        DateTime expireTime;
        if (!DateTime.TryParse(loadedSessionData.expireTime,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out expireTime)
            || DateTime.UtcNow >= expireTime.ToUniversalTime())
        {
            Debug.Log("Token 已过期或有效期无效，清除并停留在登录页");
            sessionManager.ClearSession();
            ShowLoginMessage("登录信息已过期，请重新登录");
            return false;
        }

        // 仅显示固定掩码，不保存或恢复真实密码。
        passwordInputField.text = "*****";
        SetLoginInProgress(true);
        StartCoroutine(AutoLoginAndLoadScene(loadedSessionData));
        return true;
    }

    private void ShowLoginMessage(string message)
    {
        errorMessage.text = message;
        errorMessage.gameObject.SetActive(true);
    }

    private void SetLoginInProgress(bool inProgress)
    {
        usernameInputField.interactable = !inProgress;
        passwordInputField.interactable = !inProgress;
        loginButton.interactable = !inProgress;
        if (guestLoginButton != null)
        {
            guestLoginButton.interactable = !inProgress;
        }
        if (inProgress)
        {
            ShowLoginMessage("正在登录中…");
        }
    }

    private IEnumerator AutoLoginAndLoadScene(SessionData loadedSessionData)
    {
        // 先让登录界面完成绘制，提示不受 Time.timeScale 影响。
        yield return null;
        yield return new WaitForSecondsRealtime(0.5f);

        // 设置游客模式为 false（正常登录）
        GuestModeManager guestModeManager = FindObjectOfType<GuestModeManager>();
        if (guestModeManager == null)
        {
            GameObject guestManagerObj = new GameObject("GuestModeManager");
            guestModeManager = guestManagerObj.AddComponent<GuestModeManager>();
        }
        guestModeManager.SetGuestMode(false);

        TokenManager.Instance.authToken = loadedSessionData.token;
        TokenManager.Instance.expireTime = loadedSessionData.expireTime;
        getKeyInfo.SendRequestFirst();
        LoadNextScene();
        StartRecordingLatestPolling(loadedSessionData.userId);
    }

    private void OnGuestLoginButtonClick()
    {
        StopRecordingLatestPolling();
        GetKeyInfo.ClearChatConfiguration();
        Debug.Log("游客登录");

        // 生成游客用户ID
        string guestUserId = "Guest_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);

        // 创建游客会话数据
        SessionData guestSession = new SessionData
        {
            userId = guestUserId,
            isGuest = true,
            loginTime = DateTime.UtcNow.ToString("O")
        };

        // 保存游客会话
        sessionManager.SaveSession(guestSession);

        // 设置TokenManager（游客登录不需要token，但设置一个标识）
        TokenManager.Instance.authToken = "GUEST_TOKEN";
        TokenManager.Instance.expireTime = DateTime.UtcNow.AddYears(1).ToString("O");

        // 设置游客模式
        GuestModeManager guestModeManager = FindObjectOfType<GuestModeManager>();
        if (guestModeManager == null)
        {
            GameObject guestManagerObj = new GameObject("GuestModeManager");
            guestModeManager = guestManagerObj.AddComponent<GuestModeManager>();
        }
        guestModeManager.SetGuestMode(true);

        // 跳转到目标场景
        LoadNextScene();
    }

    private void OnLoginButtonClick()
    {
        StopRecordingLatestPolling();
        string username = usernameInputField.text;
        string password = passwordInputField.text;

        if (jwtTest == null)
        {
            Debug.LogError("JWTAuthorize 组件未找到，请确认登录场景中已挂载该脚本");
            ShowLoginMessage("登录组件初始化失败，请重启应用");
            return;
        }

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            ShowLoginMessage("请输入账号和密码");
            return;
        }

        SetLoginInProgress(true);
        StartCoroutine(LoginAndLoadScene(username, password));
    }

    private IEnumerator LoginAndLoadScene(string username, string password)
    {
        // 调用 JwtTest 中的 Login 协程
        yield return StartCoroutine(jwtTest.Login(username, password));

        sessionData.token = TokenManager.Instance.authToken;
        sessionData.userId = username;
        sessionData.expireTime = TokenManager.Instance.expireTime; // 保存过期时间
        // 保存会话信息
        sessionManager.SaveSession(sessionData);
        // 检查Token是否成功获取到
        if (!string.IsNullOrEmpty(TokenManager.Instance.authToken))
        {
            // 设置游客模式为 false（正常登录）
            GuestModeManager guestModeManager = FindObjectOfType<GuestModeManager>();
            if (guestModeManager == null)
            {
                GameObject guestManagerObj = new GameObject("GuestModeManager");
                guestModeManager = guestManagerObj.AddComponent<GuestModeManager>();
            }
            guestModeManager.SetGuestMode(false);

            getKeyInfo.SendRequestFirst();
            // 切换到下一个场景
            LoadNextScene();
            StartRecordingLatestPolling(username);
        }
        else
        {
            ShowLoginMessage("用户名或密码输入错误");
            SetLoginInProgress(false);
        }
    }

    private void LoadNextScene()
    {
        if (!Application.CanStreamedLevelBeLoaded(nextScene))
        {
            Debug.LogError("登录目标场景未加入 Build Settings: " + nextScene);
            SetLoginInProgress(false);
            ShowLoginMessage("登录目标场景未加入 Build Settings");
            return;
        }
        SceneManager.LoadScene(nextScene);
    }

    private void StartRecordingLatestPolling(string username)
    {
        StopRecordingLatestPolling();
        lastRecordingRecordKey = null;
        hasRecordingBaseline = false;
        recordingConfigAvailable = true;
        recordingPollingCoroutine = StartCoroutine(RecordingLatestPolling(username));
    }

    private void StopRecordingLatestPolling()
    {
        if (recordingPollingCoroutine == null) return;
        StopCoroutine(recordingPollingCoroutine);
        recordingPollingCoroutine = null;
    }

    private IEnumerator RecordingLatestPolling(string username)
    {
        while (recordingConfigAvailable && !string.IsNullOrEmpty(username) && IsCurrentSessionUser(username))
        {
            yield return StartCoroutine(LoadRecordingLatestReply(username));
            yield return new WaitForSeconds(3f);
        }
        recordingPollingCoroutine = null;
    }

    private bool IsCurrentSessionUser(string username)
    {
        if (sessionManager == null) sessionManager = FindObjectOfType<SessionManager>();
        if (sessionManager == null) return false;
        SessionData currentSession = sessionManager.LoadSession();
        return currentSession != null && !currentSession.isGuest
            && string.Equals(currentSession.userId, username, StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerator LoadRecordingLatestReply(string username)
    {
        yield return null;
        yield return new WaitForSeconds(0.5f);
        string requestUrl = RecordingLatestUrl + "?username=" + UnityWebRequest.EscapeURL(username);
        using (UnityWebRequest request = UnityWebRequest.Get(requestUrl))
        {
            if (!string.IsNullOrEmpty(TokenManager.Instance.authToken))
                request.SetRequestHeader("Authorization", "Bearer " + TokenManager.Instance.authToken);
            yield return request.SendWebRequest();
            if (request.isNetworkError || request.isHttpError)
            {
                Debug.LogWarning("读取recording最新回复失败: " + request.error);
                yield break;
            }

            RecordingLatestResponse response = null;
            try { response = JsonUtility.FromJson<RecordingLatestResponse>(request.downloadHandler.text); }
            catch (Exception e) { Debug.LogWarning("解析recording回复失败: " + e.Message); }
            if (response == null || response.error_message != "success")
            {
                if (response == null || string.IsNullOrEmpty(response.targetUsername)) recordingConfigAvailable = false;
                Debug.LogWarning("读取recording最新回复失败: " + (response == null ? request.downloadHandler.text : response.error_message));
                yield break;
            }

            string recordKey = response.chatLogId > 0 ? response.chatLogId.ToString() : response.assistantMessage;
            if (!hasRecordingBaseline)
            {
                hasRecordingBaseline = true;
                lastRecordingRecordKey = recordKey;
                yield break;
            }
            if (string.IsNullOrEmpty(response.assistantMessage) || recordKey == lastRecordingRecordKey) yield break;

            LLM llm = null;
            for (int i = 0; i < 20; i++)
            {
                llm = FindObjectOfType<LLM>();
                if (llm != null && llm.ShowMessageBack != null) break;
                yield return new WaitForSeconds(0.25f);
            }
            if (llm == null || llm.ShowMessageBack == null)
            {
                Debug.LogWarning("未找到用于显示recording回复的LLM文本框");
                yield break;
            }
            if (llm.SendMessage1 != null) llm.SendMessage1.text = response.userMessage ?? string.Empty;
            yield return new WaitForSeconds(0.5f);
            yield return StartCoroutine(TypeRecordingAssistantMessage(llm, response.assistantMessage));
            lastRecordingRecordKey = recordKey;
        }
    }

    private IEnumerator TypeRecordingAssistantMessage(LLM llm, string message)
    {
        if (llm == null || llm.ShowMessageBack == null) yield break;
        llm.ShowMessageBack.text = string.Empty;
        if (string.IsNullOrEmpty(message)) yield break;
        for (int i = 0; i < message.Length; i++)
        {
            llm.ShowMessageBack.text += message[i];
            yield return new WaitForSeconds(RecordingTypeInterval);
        }
    }

    [Serializable]
    private class RecordingLatestResponse
    {
        public string error_message;
        public string targetUsername;
        public long chatLogId;
        public string userMessage;
        public string assistantMessage;
    }
}
