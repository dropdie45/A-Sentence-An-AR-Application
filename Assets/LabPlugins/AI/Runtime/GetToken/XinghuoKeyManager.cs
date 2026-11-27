using UnityEngine;

public class XinghuoKeyManager : MonoBehaviour
{
    private static XinghuoKeyManager instance;

    public static XinghuoKeyManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<XinghuoKeyManager>();
                if (instance == null)
                {
                    GameObject obj = new GameObject("KeyManager");
                    instance = obj.AddComponent<XinghuoKeyManager>();
                }
            }
            return instance;
        }
    }

    public string x_appid { get; set; }
    public string api_secret { get; set; }
    public string api_key { get; set; }
    public string hosturl { get; set; }

    private XinghuoKeyManager()
    {
        // 私有构造函数，确保只能通过Instance属性访问实例
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
    }
}
/*在其他场景进行使用
// 设置值
KeyManager.Instance.XinghuoKey = "yourXinghuoKey";
KeyManager.Instance.HuoshanKey = "yourHuoshanKey";
KeyManager.Instance.BaiduKey = "yourBaiduKey";

// 获取值
string xinghuoKey = KeyManager.Instance.XinghuoKey;
string huoshanKey = KeyManager.Instance.HuoshanKey;
string baiduKey = KeyManager.Instance.BaiduKey;

*/