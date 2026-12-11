using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InputFieldClear : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
    }

    // Start is called before the first frame update
    void Start()
    {
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Select()
    {
        if(GameObject.Find("InputField1").GetComponent<InputField>().textComponent.text != "" && PlayerPrefs.GetInt("ActiveState") == 0)
        {
            GameObject.Find("InputField1").GetComponent<InputField>().text = "";
        }
    }
}