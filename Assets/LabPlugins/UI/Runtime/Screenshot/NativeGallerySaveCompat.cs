using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class NativeGallerySaveCompat
{
    public static int AndroidApiLevel
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
                return version.GetStatic<int>("SDK_INT");
#else
            return -1;
#endif
        }
    }

    public static void ShowStatus(string message)
    {
        Debug.Log("[Screenshot] " + message);
    }

    public static string SaveImage(Texture2D texture, string folderName, string fileName, bool png, int quality = 90)
    {
        if (texture == null) throw new ArgumentNullException("texture");
        quality = Mathf.Clamp(quality, 1, 100);
        string stem = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrWhiteSpace(stem)) stem = "Screenshot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        byte[] bytes = png ? texture.EncodeToPNG() : texture.EncodeToJPG(quality);
        if (bytes == null || bytes.Length == 0) throw new InvalidOperationException("Image encoding returned no data.");
#if UNITY_ANDROID && !UNITY_EDITOR
        string result = AndroidApiLevel >= 29
            ? SaveWithMediaStore(bytes, folderName, stem, png)
            : SaveLegacyAndroid(bytes, folderName, stem, png);
        if (!string.IsNullOrEmpty(result)) return result;
        Debug.LogWarning("相册保存失败，改存到应用文件目录。");
#endif
        string directory = Path.Combine(Application.persistentDataPath, "Screenshots");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, stem + (png ? ".png" : ".jpg"));
        File.WriteAllBytes(path, bytes);
        return path;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static string SaveLegacyAndroid(byte[] bytes, string folder, string name, bool png)
    {
        try
        {
            using (AndroidJavaClass environment = new AndroidJavaClass("android.os.Environment"))
            using (AndroidJavaObject pictures = environment.CallStatic<AndroidJavaObject>("getExternalStoragePublicDirectory", "Pictures"))
            {
                string directory = Path.Combine(pictures.Call<string>("getAbsolutePath"), SanitizeFolder(folder));
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, name + (png ? ".png" : ".jpg"));
                File.WriteAllBytes(path, bytes);
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass scanner = new AndroidJavaClass("android.media.MediaScannerConnection"))
                    scanner.CallStatic("scanFile", activity, new[] { path }, new[] { png ? "image/png" : "image/jpeg" }, null);
                return path;
            }
        }
        catch (Exception error) { Debug.LogWarning("Legacy Android album save failed: " + error.Message); return null; }
    }

    private static string SaveWithMediaStore(byte[] bytes, string folder, string name, bool png)
    {
        try
        {
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (AndroidJavaClass media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
            using (AndroidJavaObject values = new AndroidJavaObject("android.content.ContentValues"))
            using (AndroidJavaObject collection = media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
            {
                values.Call("put", "_display_name", name + (png ? ".png" : ".jpg"));
                values.Call("put", "mime_type", png ? "image/png" : "image/jpeg");
                values.Call("put", "relative_path", "Pictures/" + SanitizeFolder(folder) + "/");
                PutInt(values, "is_pending", 1);
                using (AndroidJavaObject item = resolver.Call<AndroidJavaObject>("insert", collection, values))
                {
                    if (item == null) throw new InvalidOperationException("MediaStore insert returned null.");
                    bool published = false;
                    try
                    {
                        using (AndroidJavaObject output = resolver.Call<AndroidJavaObject>("openOutputStream", item))
                        {
                            if (output == null) throw new InvalidOperationException("MediaStore output stream is null.");
                            bool closed = false;
                            try
                            {
                                for (int offset = 0; offset < bytes.Length; offset += 16384)
                                {
                                    int count = Math.Min(16384, bytes.Length - offset);
                                    byte[] chunk = new byte[count];
                                    Buffer.BlockCopy(bytes, offset, chunk, 0, count);
                                    output.Call("write", chunk, 0, count);
                                }
                                output.Call("flush");
                                output.Call("close");
                                closed = true;
                            }
                            finally
                            {
                                if (!closed) { try { output.Call("close"); } catch (Exception) { } }
                            }
                        }
                        values.Call("clear");
                        PutInt(values, "is_pending", 0);
                        if (resolver.Call<int>("update", item, values, null, null) <= 0)
                            throw new InvalidOperationException("MediaStore did not publish the image.");
                        string uri = item.Call<string>("toString");
                        if (string.IsNullOrEmpty(uri)) throw new InvalidOperationException("MediaStore returned an empty URI.");
                        published = true;
                        return uri;
                    }
                    finally
                    {
                        if (!published)
                        {
                            try { resolver.Call<int>("delete", item, null, null); }
                            catch (Exception cleanupError) { Debug.LogWarning("MediaStore pending record cleanup failed: " + cleanupError.Message); }
                        }
                    }
                }
            }
        }
        catch (Exception error)
        {
            Debug.LogError("MediaStore save failed: " + error);
            return string.Empty;
        }
    }

    private static void PutInt(AndroidJavaObject values, string key, int value)
    {
        using (AndroidJavaObject boxed = new AndroidJavaObject("java.lang.Integer", value)) values.Call("put", key, boxed);
    }

    private static string SanitizeFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return "Screenshots";
        string[] parts = folder.Replace('\\', '/').Split('/');
        var safe = new List<string>();
        foreach (string part in parts)
        {
            string value = part.Trim();
            if (value.Length == 0 || value == "." || value == "..") continue;
            safe.Add(value.Replace(":", "_").Replace("\0", string.Empty));
        }
        return safe.Count == 0 ? "Screenshots" : string.Join("/", safe.ToArray());
    }
#endif
}

// Keeps coroutine hosts active, restores the original Canvas states, and serializes screenshot entries.
public sealed class ScreenshotCaptureScope : IDisposable
{
    private static bool capturing;
    private readonly List<Canvas> canvases = new List<Canvas>();
    private readonly List<bool> enabledStates = new List<bool>();
    private bool disposed;

    public static ScreenshotCaptureScope TryBegin(GameObject root)
    {
        if (capturing) return null;
        capturing = true;
        ScreenshotCaptureScope scope = new ScreenshotCaptureScope();
        try
        {
            if (root != null) scope.Hide(root);
            return scope;
        }
        catch { scope.Dispose(); throw; }
    }

    private void Hide(GameObject root)
    {
        foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
        {
            if (canvases.Contains(canvas)) continue;
            canvases.Add(canvas);
            enabledStates.Add(canvas.enabled);
            canvas.enabled = false;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        for (int i = 0; i < canvases.Count; i++)
            if (canvases[i] != null) canvases[i].enabled = enabledStates[i];
        capturing = false;
    }
}
