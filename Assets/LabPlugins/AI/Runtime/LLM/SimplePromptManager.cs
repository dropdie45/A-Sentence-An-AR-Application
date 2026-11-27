using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json.Linq;

public class SimplePromptManager : MonoBehaviour
{
    [Header("1. 网络配置")]
    private string serverUrl = "https://aiserver.arvreducation.org/user/prompt/getlist/";

    [Header("2. 筛选配置")]
    [Tooltip("在服务器返回的列表中筛选此名称，如：李白")]
    public string targetRoleName;

    [Header("3. 脚本引用")]
    [Tooltip("将挂载了 LLM 脚本的物体拖到这里")]
    public LLM llmScript;

    // 内部存储字典
    private Dictionary<string, string> promptDictionary = new Dictionary<string, string>();

    [Serializable]
    public class RoleData { public string role; public string prompt; }
    [Serializable]
    public class RoleDataList { public List<RoleData> roleList; }

    void Start()
    {
        // 自动触发请求
        if (TokenManager.Instance != null && !string.IsNullOrEmpty(TokenManager.Instance.authToken))
        {
            RefreshAndRequest();
        }
        else
        {
            Debug.LogError("TokenManager 未就绪或 authToken 为空！");
        }
    }

    public void RefreshAndRequest()
    {
        promptDictionary.Clear();
        StartCoroutine(SendRequest());
    }

    IEnumerator SendRequest()
    {
        UnityWebRequest www = UnityWebRequest.Get(serverUrl);
        www.SetRequestHeader("Authorization", "Bearer " + TokenManager.Instance.authToken);

        yield return www.SendWebRequest();

        if (www.isNetworkError || www.isHttpError)
        {
            Debug.LogError("获取 Prompt 失败: " + www.error);
        }
        else
        {
            string jsonText = www.downloadHandler.text;
            RoleDataList dataList = JsonUtility.FromJson<RoleDataList>("{\"roleList\":" + jsonText + "}");

            if (dataList != null && dataList.roleList != null)
            {
                foreach (var data in dataList.roleList)
                {
                    if (!promptDictionary.ContainsKey(data.role))
                        promptDictionary.Add(data.role, data.prompt);
                }

                Debug.Log($"成功下载并解析了 {promptDictionary.Count} 条数据。");

                // 下载完立刻执行筛选
                ApplySelectedPrompt();
            }
        }
    }

    private void ApplySelectedPrompt()
    {
        if (promptDictionary.ContainsKey(targetRoleName))
        {
            string finalPrompt = promptDictionary[targetRoleName];

            if (llmScript != null)
            {
                llmScript.m_DataList.Clear();

                // --- 修改点：将 role 改为 system ---
                // system 角色在 AI 逻辑中权重最高，专门用于设定背景和规则
                llmScript.m_DataList.Add(new LLM.Content()
                {
                    role = "system",
                    content = finalPrompt
                });
                // ----------------------------------

                Debug.Log($"<color=cyan>角色 [{targetRoleName}] 已作为 System 注入。</color>");
            }
        }
    }
}