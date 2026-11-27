
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;

public class MicAutoOpen : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        if (Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            // 权限已被授予，可以使用麦克风
        }
        else
        {
            Permission.RequestUserPermission(Permission.Microphone);
        }
    }
}
