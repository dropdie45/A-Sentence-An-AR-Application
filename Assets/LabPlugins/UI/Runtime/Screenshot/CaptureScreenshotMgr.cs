using UnityEngine;
using System.Collections;
using System;
using UnityEngine.UI;

public class CaptureScreenshotMgr : MonoBehaviour
{
    [Header("UI 绑定")]
    public GameObject canvas;
    public Text text;
    public RawImage preview;
    private Texture2D previewTexture;
    private ScreenshotCaptureScope captureScope;
    private Coroutine captureRoutine;

    public void CaptureScreenshot()
    {
        if (captureScope != null) { NativeGallerySaveCompat.ShowStatus("正在截图，请稍候"); return; }
        if (!isActiveAndEnabled) { NativeGallerySaveCompat.ShowStatus("截图组件未启用"); return; }
        captureScope = ScreenshotCaptureScope.TryBegin(canvas);
        if (captureScope == null) { NativeGallerySaveCompat.ShowStatus("已有截图任务，请稍候"); return; }
        NativeGallerySaveCompat.ShowStatus("正在截图…");
        captureRoutine = StartCoroutine(CaptureAndSave());
    }

    private IEnumerator CaptureAndSave()
    {
        Texture2D texture = null;
        string result = string.Empty;
        string error = null;
        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (NativeGallerySaveCompat.AndroidApiLevel >= 23 && NativeGallerySaveCompat.AndroidApiLevel < 29 &&
                !UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.WRITE_EXTERNAL_STORAGE"))
            {
                UnityEngine.Android.Permission.RequestUserPermission("android.permission.WRITE_EXTERNAL_STORAGE");
                float deadline = Time.realtimeSinceStartup + 15f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.WRITE_EXTERNAL_STORAGE") && Time.realtimeSinceStartup < deadline)
                    yield return null;
            }
#endif
            yield return new WaitForEndOfFrame();
            try
            {
                texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                texture.Apply();
                string name = "Screenshot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                result = NativeGallerySaveCompat.SaveImage(texture, "Screenshots", name, png: true);
                if (string.IsNullOrEmpty(result)) error = "保存接口未返回有效路径或相册 URI";
                else if (preview != null)
                {
                    if (previewTexture != null) Destroy(previewTexture);
                    previewTexture = texture;
                    preview.texture = texture;
                    texture = null;
                }
            }
            catch (Exception exception) { error = exception.Message; Debug.LogError("截图保存失败: " + exception); }
        }
        finally
        {
            if (texture != null) Destroy(texture);
            ReleaseCapture();
            captureRoutine = null;
        }
        if (error == null)
        {
            Debug.Log("截图保存成功: " + result);
            if (text != null) text.text = "截图成功，位置: " + result;
            bool localBackup = result.StartsWith(Application.persistentDataPath, StringComparison.Ordinal);
            string message = Application.platform == RuntimePlatform.Android
                ? (localBackup ? "截图已保存到应用文件目录；手机相册保存未成功" : "截图已保存到手机相册")
                : "截图已保存: " + result;
            NativeGallerySaveCompat.ShowStatus(message);
        }
        else
        {
            if (text != null) text.text = "截图失败: " + error;
            NativeGallerySaveCompat.ShowStatus("截图失败: " + error);
        }
    }

    private void ReleaseCapture()
    {
        if (captureScope != null) captureScope.Dispose();
        captureScope = null;
    }

    private void OnDisable()
    {
        if (captureRoutine != null) StopCoroutine(captureRoutine);
        captureRoutine = null;
        ReleaseCapture();
    }

    private void OnDestroy()
    {
        if (preview != null && preview.texture == previewTexture) preview.texture = null;
        if (previewTexture != null) Destroy(previewTexture);
    }
}
