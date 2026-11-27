using UnityEngine;

public class BaiduKeyManager : MonoBehaviour
{
    private static BaiduKeyManager instance;

    public static BaiduKeyManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<BaiduKeyManager>();
                if (instance == null)
                {
                    GameObject obj = new GameObject("BaiduKeyManager");
                    instance = obj.AddComponent<BaiduKeyManager>();
                }
            }
            return instance;
        }
    }

    public string api_secret { get; set; }
    public string api_key { get; set; }

    private BaiduKeyManager()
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