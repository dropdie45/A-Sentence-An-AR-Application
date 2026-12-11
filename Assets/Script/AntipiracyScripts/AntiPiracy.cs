using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class AntiPiracy : MonoBehaviour {
	//AR防盗版系统客户端获取时间逻辑
	/*
	上次启动的本地时间"NOW"
	激活时间"ActiveTIme"，为字符串
	激活状态“ActiveState”，为字符串
	到期时间“ExpireTime”，为字符串
	*/
	// public static string NetTime;    //网络时间
	public static long LocalTime;    //本地时间
	public GameObject tanchuang;
	// Use this for initialization
	void Start () {
		//如果当前系统时间大于获取本地时间，则将当前系统时间写在内存中
		//如果当前系统时间小于上次打开的时间，设置状态为未激活，需要调整时间重新激活
		LocalTime=ConvertDateTimeInt (System.DateTime.Now);
		long lastOpenTime;
		if(long.TryParse(PlayerPrefs.GetString("NOW"), out lastOpenTime) && LocalTime < lastOpenTime){
			PlayerPrefs.SetInt ("ActiveState", 0);
			GameObject.Find("ImageCover").transform.localScale=new Vector3(0,0,0);
			tanchuang.SetActive(false);
		}
		//如果当前系统时间大于过期时间，则软件失效
		long expireTime;
		if(long.TryParse(PlayerPrefs.GetString("ExpireTime"), out expireTime) && LocalTime > expireTime){
			PlayerPrefs.SetInt ("ActiveState", 0);
			tanchuang.SetActive(true);
			Text txt1 = GameObject.Find("Attention").GetComponent<Text> ();
			txt1.text = Loc.Format("anti_remind_expired", "提醒您软件使用码({0}*)已经到期，到期时间:\n", PlayerPrefs.GetString("XuLieHaoFirst5"));
			Text txt2 = GameObject.Find("AttentionDate").GetComponent<Text> ();
			txt2.text = DrawAboutLogo.ConvertDateTime(expireTime) + "\n" + Loc.Get("contact_email", "请联系ar@bnu.edu.cn");
		}
		PlayerPrefs.SetString("NOW", LocalTime.ToString());
		PlayerPrefs.Save();

	}
	
	// Update is called once per frame
	void Update () {

		//如果本地时间不在服务器端返回的有效期时间范围内则弹窗退出
		LocalTime=ConvertDateTimeInt (System.DateTime.Now);
		PlayerPrefs.SetString ("NOW", LocalTime.ToString());
	}

	//将普通时间转化为时间戳的方法
	public static long ConvertDateTimeInt(System.DateTime time)
	{
		System.DateTime startTime = TimeZone.CurrentTimeZone.ToLocalTime(new System.DateTime(1970,1,1,0,0,0,0));
		long t = (time.Ticks - startTime.Ticks)/10000000; //除10000调整为13位
		return t;
	}
}
