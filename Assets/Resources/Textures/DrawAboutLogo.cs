using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Retained UI avoids per-event IMGUI allocations and gives touch a scaled hit area.
public class DrawAboutLogo : MonoBehaviour
{
    private GameObject overlay,details;
    private RectTransform safeRoot;
    private RawImage schoolImage;
    private UnityEngine.UI.Text expiryText,activationText;
    private Font font;
    private LanguageManager language;
    private Rect previousSafeArea;
    private int previousWidth,previousHeight;
    private float previousTap=float.NegativeInfinity;
    private bool navigating;
    private const float DoubleTapSeconds=.6f;

    private void OnEnable()
    {
        AntiPiracyLogoCache.Changed+=LogoChanged;
        if(overlay!=null)overlay.SetActive(true);
    }
    private void Start()
    {
        PlayerPrefs.SetInt("ReBack",0);
        // Match the original IMGUI default font, rather than the quiz's heavy SDF font.
        font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        BuildOverlay();LogoChanged(AntiPiracyLogoCache.Get());
        language=LanguageManager.Instance;
        if(language!=null)language.OnLanguageChanged+=RefreshText;
        RefreshText();
    }
    private void OnDisable()
    {
        AntiPiracyLogoCache.Changed-=LogoChanged;previousTap=float.NegativeInfinity;
        if(overlay!=null)overlay.SetActive(false);
    }
    private void OnDestroy()
    {
        if(language!=null)language.OnLanguageChanged-=RefreshText;
        if(overlay!=null){if(Application.isPlaying)Destroy(overlay);else DestroyImmediate(overlay);}
    }
    private void Update(){if(overlay!=null)RefreshSafeArea();}

    private void BuildOverlay()
    {
        if(EventSystem.current==null&&FindObjectOfType<EventSystem>()==null)
            new GameObject("Logo EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
        overlay=new GameObject("防盗标识与激活入口",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=6000;
        var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,800);scaler.matchWidthOrHeight=.5f;
        safeRoot=new GameObject("屏幕安全区域",typeof(RectTransform)).GetComponent<RectTransform>();safeRoot.SetParent(overlay.transform,false);
        RefreshSafeArea();
        var logoButton=MakeButton(safeRoot,"防盗标识",new Vector2(1,0),new Vector2(-56,56),new Vector2(92,92));
        var logo=Raw(logoButton.transform,"标识图",Resources.Load<Texture2D>("Textures/logo"));
        Stretch(logo.rectTransform,6);logoButton.onClick.AddListener(ToggleAbout);
        schoolImage=Raw(safeRoot,"学校 logo",null);
        Position(schoolImage.rectTransform,new Vector2(1,0),new Vector2(-152,56),new Vector2(84,84));
        details=new GameObject("关于与激活入口",typeof(RectTransform));details.transform.SetParent(safeRoot,false);
        Stretch(details.GetComponent<RectTransform>(),0);
        var background=Raw(details.transform,"关于图片",Resources.Load<Texture2D>("Textures/bg_about"));
        Position(background.rectTransform,new Vector2(1,0),new Vector2(-420,386),new Vector2(800,570));
        expiryText=Text(details.transform,"激活信息",30,Color.gray);
        var expiryRect=expiryText.rectTransform;expiryRect.anchorMin=new Vector2(0,1);expiryRect.anchorMax=new Vector2(.72f,1);
        expiryRect.pivot=new Vector2(0,1);expiryRect.anchoredPosition=new Vector2(16,-16);expiryRect.sizeDelta=new Vector2(-32,150);
        expiryText.alignment=TextAnchor.UpperLeft;
        var activate=MakeButton(details.transform,"激活界面（双击）",Vector2.one,new Vector2(-92f,-15.6f),new Vector2(160,56));
        activate.targetGraphic.color=Color.clear;
        activationText=Text(activate.transform,"文字",30,Color.gray);Stretch(activationText.rectTransform,8);
        activate.onClick.AddListener(ActivationClicked);details.SetActive(false);
    }
    private void RefreshSafeArea()
    {
        var safe=Screen.safeArea;
        if(previousWidth==Screen.width&&previousHeight==Screen.height&&previousSafeArea==safe)return;
        previousWidth=Screen.width;previousHeight=Screen.height;previousSafeArea=safe;
        safeRoot.anchorMin=new Vector2(safe.xMin/Mathf.Max(1,Screen.width),safe.yMin/Mathf.Max(1,Screen.height));
        safeRoot.anchorMax=new Vector2(safe.xMax/Mathf.Max(1,Screen.width),safe.yMax/Mathf.Max(1,Screen.height));
        safeRoot.offsetMin=safeRoot.offsetMax=Vector2.zero;
    }
    private void LogoChanged(Texture2D texture)
    {
        if(schoolImage==null)return;
        schoolImage.texture=texture;
        float aspect=texture!=null&&texture.height>0?(float)texture.width/texture.height:1;
        schoolImage.rectTransform.sizeDelta=aspect>=1?new Vector2(84,84/aspect):new Vector2(84*aspect,84);
    }
    private void ToggleAbout()
    {previousTap=float.NegativeInfinity;RefreshText();details.SetActive(!details.activeSelf);}
    private void RefreshText()
    {
        if(expiryText==null)return;
        long expire;string display=long.TryParse(PlayerPrefs.GetString("ExpireTime",string.Empty),out expire)?ConvertDateTime(expire):"--";
        expiryText.text=Loc.Format("about_expire","到期时间：{0}\n序列号前五位：{1}\n当前版本号：{2}",display,PlayerPrefs.GetString("XuLieHaoFirst5"),Application.version);
        activationText.text=Loc.Get("about_activate","激活界面");
    }
    private void ActivationClicked()
    {
        if(navigating||!RegisterActivationTap(Time.realtimeSinceStartup))return;
        navigating=true;PlayerPrefs.SetInt("ReBack",1);PlayerPrefs.Save();SceneManager.LoadScene("Anti-piracy");
    }
    private bool RegisterActivationTap(float now)
    {
        bool doubleTap=now>=previousTap&&now-previousTap<=DoubleTapSeconds;
        previousTap=doubleTap?float.NegativeInfinity:now;return doubleTap;
    }
    private static Button MakeButton(Transform parent,string name,Vector2 anchor,Vector2 position,Vector2 size)
    {
        var root=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button));root.transform.SetParent(parent,false);
        Position(root.GetComponent<RectTransform>(),anchor,position,size);
        root.GetComponent<Image>().color=Color.clear;return root.GetComponent<Button>();
    }
    private static RawImage Raw(Transform parent,string name,Texture texture)
    {
        var image=new GameObject(name,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();image.transform.SetParent(parent,false);
        image.texture=texture;image.raycastTarget=false;return image;
    }
    private UnityEngine.UI.Text Text(Transform parent,string name,int size,Color color)
    {
        var text=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
        text.transform.SetParent(parent,false);text.font=font;text.fontSize=size;
        text.fontStyle=FontStyle.Normal;text.color=color;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
        text.lineSpacing=1f;text.supportRichText=false;text.resizeTextForBestFit=false;
        text.horizontalOverflow=HorizontalWrapMode.Overflow;text.verticalOverflow=VerticalWrapMode.Overflow;
        // No SDF material, outline, shadow, synthetic bold or custom character spacing.
        return text;
    }
    private static void Position(RectTransform rect,Vector2 anchor,Vector2 position,Vector2 size)
    {rect.anchorMin=rect.anchorMax=anchor;rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=position;rect.sizeDelta=size;}
    private static void Stretch(RectTransform rect,float padding)
    {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(padding,padding);rect.offsetMax=new Vector2(-padding,-padding);}
    public static string ConvertDateTime(long time)
    {return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(time).ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss");}
}
