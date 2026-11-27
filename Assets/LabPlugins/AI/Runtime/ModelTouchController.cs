using UnityEngine;

public class ModelTouchController : MonoBehaviour
{
    // 旋转和缩放参数
    public float rotateSpeed = 0.3f;
    public float scaleSpeed = 0.01f;
    public float minScale = 0.3f;
    public float maxScale = 2.0f;

    // 触摸相关
    private Vector2 lastTouchPos;
    private float lastTouchDist;
    private bool isRotating = false;

    // 鼠标相关
    private Vector3 lastMousePos;
    private bool isMouseRotating = false;

    void Update()
    {
#if UNITY_EDITOR || UNITY_STANDALONE
        HandleMouse();
#endif
        HandleTouch();
    }

    // PC端鼠标操作
    void HandleMouse()
    {
        // 鼠标左键拖动旋转
        if (Input.GetMouseButtonDown(0))
        {
            lastMousePos = Input.mousePosition;
            isMouseRotating = true;
        }
        else if (Input.GetMouseButton(0) && isMouseRotating)
        {
            Vector3 delta = Input.mousePosition - lastMousePos;
            transform.Rotate(0, -delta.x * rotateSpeed, 0, Space.World);
            lastMousePos = Input.mousePosition;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isMouseRotating = false;
        }

        // 鼠标滚轮缩放
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.01f)
        {
            float scaleFactor = 1 + scroll;
            Vector3 newScale = transform.localScale * scaleFactor;
            newScale = Vector3.Max(newScale, Vector3.one * minScale);
            newScale = Vector3.Min(newScale, Vector3.one * maxScale);
            transform.localScale = newScale;
        }
    }

    // 移动端触摸操作
    void HandleTouch()
    {
        if (Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);

            // 单指旋转
            if (touch.phase == TouchPhase.Began)
            {
                lastTouchPos = touch.position;
                isRotating = true;
            }
            else if (touch.phase == TouchPhase.Moved && isRotating)
            {
                Vector2 delta = touch.position - lastTouchPos;
                transform.Rotate(0, -delta.x * rotateSpeed, 0, Space.World);
                lastTouchPos = touch.position;
            }
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                isRotating = false;
            }
        }
        else if (Input.touchCount == 2)
        {
            // 双指缩放
            Touch touch0 = Input.GetTouch(0);
            Touch touch1 = Input.GetTouch(1);

            Vector2 pos0 = touch0.position;
            Vector2 pos1 = touch1.position;

            float curDist = Vector2.Distance(pos0, pos1);

            if (touch0.phase == TouchPhase.Began || touch1.phase == TouchPhase.Began)
            {
                lastTouchDist = curDist;
            }
            else
            {
                float deltaDist = curDist - lastTouchDist;
                float scaleFactor = 1 + deltaDist * scaleSpeed;

                Vector3 newScale = transform.localScale * scaleFactor;
                newScale = Vector3.Max(newScale, Vector3.one * minScale);
                newScale = Vector3.Min(newScale, Vector3.one * maxScale);
                transform.localScale = newScale;

                lastTouchDist = curDist;
            }
        }
    }
}