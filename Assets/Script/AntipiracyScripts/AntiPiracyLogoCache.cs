using System;
using UnityEngine;

// Keep one bounded GPU texture across scenes; never read Base64 while drawing.
public static class AntiPiracyLogoCache
{
    public const int MaxDimension=256;
    private static bool loaded;
    private static Texture2D cached;
    public static event Action<Texture2D> Changed;

    public static Texture2D Get()
    {
        if(loaded&&cached!=null)return cached;
        loaded=true;
        string data=PlayerPrefs.GetString("Logo",string.Empty);
        if(!string.IsNullOrEmpty(data)&&data!="null")
        {
            try {return Store(Convert.FromBase64String(data));}
            catch(Exception){Debug.LogWarning("学校 logo 无法读取，保留原记录并使用空白标识。");}
        }
        return SetEmpty(false);
    }
    public static Texture2D Store(byte[] bytes)
    {
        Texture2D decoded=null,small=null;
        try
        {
            decoded=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(bytes==null||bytes.Length==0||!decoded.LoadImage(bytes,false))throw new ArgumentException("Invalid logo image");
            if(decoded.width>MaxDimension||decoded.height>MaxDimension)
            {
                float scale=Mathf.Min((float)MaxDimension/decoded.width,(float)MaxDimension/decoded.height);
                small=Resize(decoded,Mathf.Max(1,Mathf.RoundToInt(decoded.width*scale)),Mathf.Max(1,Mathf.RoundToInt(decoded.height*scale)));
            }
            else {small=decoded;decoded=null;}
            // Migrate legacy preferences so cold starts also decode a small image.
            PlayerPrefs.SetString("Logo",Convert.ToBase64String(small.EncodeToPNG()));PlayerPrefs.Save();
            small.name="Cached school logo (bounded)";small.wrapMode=TextureWrapMode.Clamp;small.filterMode=FilterMode.Bilinear;
            small.Apply(false,true);
            var result=small;small=null;Replace(result);return result;
        }
        finally {Release(decoded);Release(small);}
    }
    public static Texture2D SetEmpty(bool persist)
    {
        var empty=new Texture2D(1,1,TextureFormat.RGBA32,false);empty.SetPixel(0,0,Color.clear);empty.Apply(false,true);
        if(persist){PlayerPrefs.SetString("Logo","null");PlayerPrefs.Save();}
        Replace(empty);return empty;
    }
    private static Texture2D Resize(Texture2D source,int width,int height)
    {
        var previous=RenderTexture.active;
        var target=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
        Texture2D result=null;
        try
        {
            Graphics.Blit(source,target);RenderTexture.active=target;
            result=new Texture2D(width,height,TextureFormat.RGBA32,false);
            result.ReadPixels(new Rect(0,0,width,height),0,0,false);result.Apply(false,false);return result;
        }
        catch {Release(result);throw;}
        finally {RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);}
    }
    private static void Replace(Texture2D texture)
    {
        var old=cached;cached=texture;loaded=true;
        if(Changed!=null)Changed(texture);
        if(old!=texture)Release(old);
    }
    private static void Release(UnityEngine.Object value)
    {if(value!=null){if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}}
}
