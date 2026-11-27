using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using System.Text.RegularExpressions;

public class LatexRenderer : MonoBehaviour
{
    [Header("UI 引用")]
    public RawImage formulaDisplay; 
    
    [Header("对齐组件")]
    public TMP_FormulaAligner aligner;

    [Header("配置")]
    public Color fontColor = Color.white; 

    private string apiBase = "https://latex.codecogs.com/png.latex?";

    public void RenderFormula(string fullText)
    {
        // 正则匹配 $$...$$ 或 $...$
        Match match = Regex.Match(fullText, @"\$\$(.*?)\$\$|\$(.*?)\$");
        if (match.Success)
        {
            string latex = !string.IsNullOrEmpty(match.Groups[1].Value) ? match.Groups[1].Value : match.Groups[2].Value;
            StartCoroutine(GetLatexTexture(latex.Trim()));
        }
    }

    IEnumerator GetLatexTexture(string latex)
    {
        string urlParams = $"\\dpi{{150}}\\bg_transparent \\color{{White}} {latex}";
        string requestUrl = apiBase + UnityWebRequest.EscapeURL(urlParams);

        using (UnityWebRequest www = UnityWebRequestTexture.GetTexture(requestUrl))
        {
            yield return www.SendWebRequest();

            // 修正后的兼容性判断
            if (www.isNetworkError || www.isHttpError)
            {
                Debug.LogError("LaTeX 下载失败: " + www.error);
            }
            else
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(www);
                formulaDisplay.texture = texture;
                formulaDisplay.color = Color.white;
                //formulaDisplay.SetNativeSize();

                if (aligner != null)
                {
                    aligner.AlignFormulaToEnd(formulaDisplay.rectTransform);
                }
            }
        }
    }
}