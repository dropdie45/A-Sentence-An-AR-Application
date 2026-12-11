using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StartIn : MonoBehaviour {
	public  string SceneName;
	public GameObject tanchuang;
    public GameObject backButton;

	// Use this for initialization
	void Start () {

        backButton.SetActive(false);
		//到期弹窗
		tanchuang.SetActive(false);
		//激活之后直接进入第一个场景
		long LocalTime=ConvertDateTimeInt (System.DateTime.Now);
		if (PlayerPrefs.GetInt ("ActiveState") == 1) {
			long activeTime = 0;
			long expireTime = 0;
			bool hasValidWindow = long.TryParse(PlayerPrefs.GetString("ActiveTime"), out activeTime) &&
				long.TryParse(PlayerPrefs.GetString("ExpireTime"), out expireTime);
			if (!hasValidWindow) {
				PlayerPrefs.SetInt("ActiveState", 0);
				PlayerPrefs.Save();
				GameObject.Find("ImageCover").transform.localScale = Vector3.zero;
				return;
			}
			if ((LocalTime +1)<= expireTime&&(LocalTime +1)>=activeTime) {
				GameObject.Find("ImageCover").transform.localScale=new Vector3(9,10,5);

				//到期时间小于3天时提示，否则直接进入
				if(expireTime-LocalTime<86400 * 3){
					tanchuang.SetActive(true);
					tanchuang.transform.localScale = new Vector3 (4.5f,2.5f,4.5f); 
					Text txt1 = GameObject.Find("Attention").GetComponent<Text> ();
					txt1.text = Loc.Format("anti_remind_soon", "提醒您软件使用码({0}*)即将到期，到期时间:\n", PlayerPrefs.GetString("XuLieHaoFirst5"));
					Text txt2 = GameObject.Find("AttentionDate").GetComponent<Text> ();
					txt2.text = ConvertDateTime(expireTime) + "\n" + Loc.Get("contact_email", "请联系ar@bnu.edu.cn");
				}else{
                    if(PlayerPrefs.GetInt("ReBack")==0)
                    {
                        SceneManager.LoadScene(SceneName);

                    }
                    else //停在当前页面 并且需要隐藏黑色面板
                    {
                        GameObject.Find("ImageCover").transform.localScale = new Vector3(0, 0, 0);
                        backButton.SetActive(true);
                        GameObject.Find("Start").GetComponent<Button>().interactable = false;
                        GameObject.Find("Button").GetComponent<Button>().interactable = true;
                    }
                }
			}
		}
	}
	
	// Update is called once per frame
	void Update () {
		if (PlayerPrefs.GetInt ("ActiveState") == 1) {
			//验证成功后必须等到图片下载完成才能进入场景，否则按钮为灰色
			if(Http.SchoolLogo!=null)
            {
				
                if (PlayerPrefs.GetInt("ReBack") == 1)//从场景来的
                {

                    GameObject.Find("Start").GetComponent<Button>().interactable = false;
                    GameObject.Find("Button").GetComponent<Button>().interactable = true;
                }
                else
                {
                    GameObject.Find("Start").GetComponent<Button>().interactable = true;
                    GameObject.Find("Button").GetComponent<Button>().interactable = false;
                }
            }

		}
			//验证失败不能进入场景
		else {
			GameObject.Find ("Start").GetComponent<Button> ().interactable = false;
			if(GameObject.Find("Button").GetComponent<Http>().count == 0)
            {
				GameObject.Find("Button").GetComponent<Button>().interactable = true;
			}else
            {
				GameObject.Find("Button").GetComponent<Button>().interactable = false;

				DateTime endTime = DateTime.Now;
				if(GetSubSeconds(GameObject.Find("Button").GetComponent<Http>().starttime, endTime) > 1)
                {
					GameObject.Find("Button").GetComponent<Button>().interactable = true;

				}
			}
		}
	}

	public void OnClick(){
		//如果当前为激活状态，则载入第一个场景
		if(PlayerPrefs.GetInt ("ActiveState") == 1 ){ PlayerPrefs.SetInt("ReBack", 0); SceneManager.LoadScene (SceneName);}
		//如果当前为失效状态，则将弹窗隐藏
		if(PlayerPrefs.GetInt ("ActiveState") == 0){GameObject.Find ("TanChuang").transform.localScale = Vector3.zero;}
	}

    //激活页面按钮方法

    public void ReActive()
    {
        if(PlayerPrefs.GetInt("ActiveState") == 1)
        {
            GameObject.Find("ImageCover").transform.localScale = Vector3.zero;
            GameObject.Find("TanChuang").transform.localScale = Vector3.zero;
            Debug.Log(PlayerPrefs.GetInt("ReBack"));
            if (PlayerPrefs.GetInt("ReBack") == 1)
            {
                backButton.SetActive(true);
            }
        }
    }

	//将普通时间转化为时间戳的方法
	public static long ConvertDateTimeInt(System.DateTime time)
	{
		//double intResult = 0;
		System.DateTime startTime = TimeZone.CurrentTimeZone.ToLocalTime(new System.DateTime(1970,1,1,0,0,0,0));
		//intResult = (time- startTime).TotalMilliseconds;
		long t = (time.Ticks - startTime.Ticks)/10000000; 
		return t;
	}
		//将时间戳转化为普通时间
	public static String ConvertDateTime(long time)
	{
		DateTime startTime = TimeZone.CurrentTimeZone.ToLocalTime (new DateTime (1970, 1, 1));
		DateTime dt = startTime.AddSeconds (time);
		string t = dt.ToString ("yyyy/MM/dd HH:mm:ss");
		return t;
	}

	public int GetSubSeconds(DateTime startTimer, DateTime endTimer)
	{
		TimeSpan startSpan = new TimeSpan(startTimer.Ticks);

		TimeSpan nowSpan = new TimeSpan(endTimer.Ticks);

		TimeSpan subTimer = nowSpan.Subtract(startSpan).Duration();

		////返回间隔秒数（不算差的分钟和小时等，仅返回秒与秒之间的差）
		//return subTimer.Seconds;

		//返回相差时长（算上分、时的差值，返回相差的总秒数）
		return (int)subTimer.TotalSeconds;
	}

}
