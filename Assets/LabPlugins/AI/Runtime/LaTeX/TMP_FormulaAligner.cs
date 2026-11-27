using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class TMP_FormulaAligner : MonoBehaviour
{
    [Header("文字组件引用")]
    public TMP_Text m_TextComponent;

    void Awake()
    {
        if (m_TextComponent == null)
            m_TextComponent = GetComponent<TMP_Text>();
    }

    /// <summary>
    /// 将公式图片移动到 3D 文字末尾
    /// </summary>
    public void AlignFormulaToEnd(RectTransform formulaRT, float xOffset = 0.5f)
    {
        if (m_TextComponent == null) return;

        m_TextComponent.ForceMeshUpdate();
        TMP_TextInfo textInfo = m_TextComponent.textInfo;
        int characterCount = textInfo.characterCount;

        if (characterCount > 0)
        {
            // 1. 获取字符信息
            TMP_CharacterInfo lastCharInfo = textInfo.characterInfo[characterCount - 1];
            if (!lastCharInfo.isVisible && characterCount > 1)
                lastCharInfo = textInfo.characterInfo[characterCount - 2];

            // 2. 禁用一切可能干扰缩放的布局组件
            var layout = formulaRT.GetComponent<LayoutElement>();
            if (layout != null) layout.enabled = false;

            // 3. 强制父子关系与层级
            formulaRT.SetParent(this.transform, false);
            formulaRT.gameObject.layer = LayerMask.NameToLayer("Default");

            // 4. 【核心修复】不改 localScale，改为改 sizeDelta (像素大小)
            // 这样即使缩放是 (1,1,1)，它在 3D 空间也会有实际的物理大小
            formulaRT.localScale = Vector3.one;
            formulaRT.sizeDelta = new Vector2(1.5f, 0.5f); // 设定一个初始的 3D 物理尺寸（米）

            // 5. 应用位置
            formulaRT.pivot = new Vector2(0, 0.5f);
            Vector3 lastCharPos = lastCharInfo.bottomRight;
            float yCenter = (lastCharInfo.ascender + lastCharInfo.descender) / 2f;

            // Z 轴给 -0.1f，确保它在文字前面
            formulaRT.localPosition = new Vector3(lastCharPos.x + xOffset, yCenter, -0.1f);

            // 6. 强制确保 Alpha 为 1
            RawImage img = formulaRT.GetComponent<RawImage>();
            if (img != null) img.color = Color.white;

            formulaRT.gameObject.SetActive(true);
            Debug.Log($"【暴力对齐】位置: {formulaRT.localPosition}, Size: {formulaRT.sizeDelta}");
        }
    }
}