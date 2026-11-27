using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshPro))]
[DefaultExecutionOrder(100)]
public sealed class BillboardLabel : MonoBehaviour
{
    public BillboardLabel avoidOverlapWith;

    private Camera previewCamera;
    private TMP_Text label;
    private Vector3 restPosition;
    private Quaternion facing;
    private bool hasFacing;
    private float lift;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
        restPosition = transform.localPosition;
        var placement = GetComponentInParent<ARExperimentPlacementController>();
        if (placement)
            previewCamera = placement.previewCamera;
    }

    private void LateUpdate()
    {
        Camera camera = Camera.main;
        if (!camera)
            camera = previewCamera;
        if (!camera)
            return;

        Vector3 origin = transform.parent.TransformPoint(restPosition);
        // TextMeshPro reads correctly from its local -Z side.
        Vector3 forward = origin - camera.transform.position;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.000001f)
        {
            forward = camera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.000001f)
                return;
        }

        float blend = 1f - Mathf.Exp(-16f * Time.deltaTime);
        Quaternion target = Quaternion.LookRotation(forward, Vector3.up);
        if (!hasFacing || Quaternion.Angle(facing, target) >= 85f)
            facing = target;
        else
            facing = Quaternion.Slerp(facing, target, blend);
        transform.rotation = facing;
        hasFacing = true;

        if (avoidOverlapWith && avoidOverlapWith.label)
        {
            float requiredLift = LabelLift(camera, origin);
            lift = Mathf.Lerp(lift, requiredLift, blend);
            transform.position = origin + Vector3.up * lift;
        }
    }

    private float LabelLift(Camera camera, Vector3 origin)
    {
        if (camera.WorldToViewportPoint(origin).z <= 0f ||
            camera.WorldToViewportPoint(avoidOverlapWith.transform.position).z <= 0f)
            return 0f;

        Rect own = ViewportRect(camera, label, origin);
        Rect other = ViewportRect(camera, avoidOverlapWith.label, avoidOverlapWith.transform.position);
        const float padding = 0.006f;
        if (own.xMin > other.xMax + padding || other.xMin > own.xMax + padding ||
            own.yMax < other.yMin - padding || own.yMin > other.yMax + padding)
            return 0f;

        // Convert the required vertical clearance back into a world-space label offset.
        const float sampleHeight = 0.05f;
        float viewportRise = camera.WorldToViewportPoint(origin + Vector3.up * sampleHeight).y -
            camera.WorldToViewportPoint(origin).y;
        return viewportRise > 0.0001f
            ? Mathf.Clamp((other.yMax + padding - own.yMin) * sampleHeight / viewportRise, 0f, 0.12f)
            : 0f;
    }

    private static Rect ViewportRect(Camera camera, TMP_Text text, Vector3 origin)
    {
        Bounds bounds = text.textBounds;
        Vector2 min = Vector2.one * float.PositiveInfinity;
        Vector2 max = Vector2.one * float.NegativeInfinity;
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 vertex = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                (corner & 2) == 0 ? bounds.min.y : bounds.max.y, bounds.center.z);
            Vector2 point = camera.WorldToViewportPoint(origin + text.transform.TransformVector(vertex));
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
