using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    // 这里假设你的脚本名是 BBB 或者 LLM（根据你之前的代码引用）
    public LLM llm;
    public InputField userInput;

    [Header("提示词说明")]
    [Tooltip("现在提示词由 SimplePromptManager 从服务器加载并注入到 llm.m_DataList[0] 中")]
    public string note = "提示词已自动化，无需在此拼接";

    public void SendMessage()
    {
        if (llm == null || userInput == null || string.IsNullOrWhiteSpace(userInput.text)) return;
        Recognize recognition = FindObjectOfType<Recognize>();
        if (recognition != null && (recognition.IsBusy || recognition.IsStatusText(userInput.text)))
        {
            Debug.LogWarning("请等待语音识别完成后发送有效文字");
            return;
        }
        if (llm.IsReplyInProgress) return;

        // --- 核心改动 ---
        // 不再执行：string fullPrompt = promptPrefix + userInput.text;
        // 直接发送用户输入的文本。
        // 因为 SimplePromptManager 已经把“人设”存进了 llm.m_DataList，
        // 星火大模型会自动读取上下文。
        llm.Tasker(userInput.text, "", llm.GetOpenAIResponse);

        // 发送完清空输入框
        //userInput.text = "";
    }
}
