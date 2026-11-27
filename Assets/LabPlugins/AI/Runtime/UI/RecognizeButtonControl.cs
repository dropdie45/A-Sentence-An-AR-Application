using UnityEngine;
using UnityEngine.EventSystems;

public class RecognizeButtonControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{

    public Recognize SpeechScript;
    private void Start()
    {
        if (SpeechScript == null) SpeechScript = FindObjectOfType<Recognize>();

    }
    public void OnPointerDown(PointerEventData eventData)//按下开始录音
    {
        if (SpeechScript != null) SpeechScript.StartRecord();
    }
    public void OnPointerUp(PointerEventData eventData)//松开结束录音
    {
        if (SpeechScript != null) SpeechScript.EndRecord();


    }

    private void OnDisable()
    {
        if (SpeechScript != null) SpeechScript.CancelRecord();
    }



}
