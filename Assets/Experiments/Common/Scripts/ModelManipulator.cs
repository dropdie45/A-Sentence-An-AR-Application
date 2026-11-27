using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ModelManipulator : MonoBehaviour
{
    private readonly HashSet<int> modelFingers = new HashSet<int>();
    private Vector3 initialScale;
    private int previousFingerCount;
    public float UserYaw { get; private set; }
#if UNITY_EDITOR
    private bool dragging;
    private float mouseX;
#endif

    private void Awake()
    {
        initialScale = transform.localScale;
    }

    private void OnDisable()
    {
        modelFingers.Clear();
        previousFingerCount = 0;
#if UNITY_EDITOR
        dragging = false;
#endif
    }

    private void Update()
    {
        int count = Input.touchCount;
        if (count == 0)
            modelFingers.Clear();
        for (int i = 0; i < count; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began && !IsOverUi(touch.position, touch.fingerId))
                modelFingers.Add(touch.fingerId);
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                modelFingers.Remove(touch.fingerId);
        }

        if (count == previousFingerCount && count > 0 && count <= 2)
        {
            Touch first = Input.GetTouch(0);
            if (modelFingers.Contains(first.fingerId) && !IsOverUi(first.position, first.fingerId))
            {
                if (count == 1 && first.phase == TouchPhase.Moved)
                    Rotate(first.deltaPosition.x);
                else if (count == 2)
                {
                    Touch second = Input.GetTouch(1);
                    if (modelFingers.Contains(second.fingerId) && !IsOverUi(second.position, second.fingerId))
                    {
                        float before = Vector2.Distance(first.position - first.deltaPosition,
                            second.position - second.deltaPosition);
                        if (before > 1f)
                            Scale(Vector2.Distance(first.position, second.position) / before);
                    }
                }
            }
        }
        previousFingerCount = count;

#if UNITY_EDITOR
        if (count == 0)
            UpdateMouse();
#endif
    }

#if UNITY_EDITOR
    private void UpdateMouse()
    {
        bool overUi = IsOverUi(Input.mousePosition, -1);
        if (Input.GetMouseButtonDown(0))
        {
            dragging = !overUi;
            mouseX = Input.mousePosition.x;
        }
        if (dragging && Input.GetMouseButton(0) && !overUi)
            Rotate(Input.mousePosition.x - mouseX);
        mouseX = Input.mousePosition.x;
        if (!overUi && Input.mouseScrollDelta.y != 0)
            Scale(Mathf.Pow(1.12f, Input.mouseScrollDelta.y));
    }
#endif

    private void Rotate(float pixels)
    {
        float deltaYaw = -pixels * 180f / Mathf.Max(1, Screen.width);
        UserYaw += deltaYaw;
        transform.Rotate(Vector3.up, deltaYaw, Space.Self);
    }

    private void Scale(float factor)
    {
        float ratio = transform.localScale.x / initialScale.x;
        transform.localScale = initialScale * Mathf.Clamp(ratio * factor, 0.5f, 2f);
    }

    internal static bool IsOverUi(Vector2 position, int pointerId)
    {
        EventSystem events = EventSystem.current;
        if (!events)
            return false;
        if (events.IsPointerOverGameObject(pointerId))
            return true;

        // Placement runs before the EventSystem updates its cache for a new touch.
        UiHits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = position, pointerId = pointerId }, UiHits);
        foreach (RaycastResult hit in UiHits)
        {
            if (hit.module is GraphicRaycaster)
                return true;
        }
        return false;
    }

    private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();
}
