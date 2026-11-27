using System;
using System.Collections.Generic;
using Common;
using HuaweiARUnitySDK;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public interface IARExperiment
{
    bool CatalystEnabled { get; }
    bool CanIncreaseTemperature { get; }
    bool CanDecreaseTemperature { get; }
    bool CanIncreaseConcentration { get; }
    bool CanDecreaseConcentration { get; }
    string Status { get; }
    void ChangeTemperature(int step);
    void ChangeConcentration(int step);
    void ToggleCatalyst();
}

[DefaultExecutionOrder(-100)]
public sealed class ARExperimentPlacementController : MonoBehaviour
{
    public ARWorldTrackingConfig worldConfig;
    public Camera previewCamera;
    public TrackedPlaneVisualizer planePrefab;
    public GameObject sceneExperimentRoot;
    public TMP_Text initialHint;
    public TMP_Text statusText;
    public Button[] controls;
    public Image catalystHighlight;

    public event Action<GameObject> OnExperimentPlaced;

    private const string ScanHintKey = "crr_scan_hint";
    private const string ScanHint = "请扫描平面";
    private const string ShadowCatcherName = "ARShadowCatcher";
    private const string BaseContactShadowName = "ARBaseContactShadow";
    private static readonly int ShadowLightStrength = Shader.PropertyToID("_ARShadowLightStrength");
    private static readonly int BoxHalfSizeProperty = Shader.PropertyToID("_BoxHalfSize");
    private IARExperiment experiment;
    private string lastStatus;
    private string currentHintKey;
    private string currentHintFallback;
    private bool controlsAvailable;
    private CanvasGroup[] controlGroups;
    private Renderer[] shadowRenderers;
    private float smoothedShadowDistance;
    private Light shadowLight;
    private CommandBuffer shadowMapBinding;

#if UNITY_ANDROID && !UNITY_EDITOR
    private const string CameraPermission = "android.permission.CAMERA";
    private static bool sharedSessionCreated;
    private static bool sharedSessionResumed;
    private static ARAnchor sharedAnchor;
    private static bool preserveSessionOnNextDestroy;

    private readonly List<ARPlane> planes = new List<ARPlane>();
    private readonly HashSet<ARPlane> visualizedPlanes = new HashSet<ARPlane>();
    private readonly List<TrackedPlaneVisualizer> visualizers = new List<TrackedPlaneVisualizer>();
    private ARAnchor anchor;
    private ModelManipulator manipulator;
    private bool placedContentVisible = true;
    private Vector2Int displaySize;
    private ScreenOrientation orientation;
    private int previousSleepTimeout;
    private bool syncedPlanes;
    private bool paused;
    private bool installRequested;
    private bool permissionPending;
    private bool failed;
    private bool started;
#endif

    public static void PrepareForSceneSwitch()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        preserveSessionOnNextDestroy = true;
#endif
    }

    private void Awake()
    {
        ConfigureShadows();
        shadowRenderers = Array.FindAll(GetComponentsInChildren<Renderer>(true),
            renderer => renderer.gameObject.name != ShadowCatcherName &&
                renderer.gameObject.name != BaseContactShadowName &&
                !(renderer.transform is RectTransform));
        controlGroups = new CanvasGroup[controls.Length];
        for (int i = 0; i < controls.Length; i++)
            controlGroups[i] = controls[i].GetComponent<CanvasGroup>();
#if UNITY_ANDROID && !UNITY_EDITOR
        manipulator = GetComponent<ModelManipulator>();
        SetPlacedContentActive(false);
        sceneExperimentRoot.SetActive(false);
#elif !UNITY_EDITOR
        sceneExperimentRoot.SetActive(false);
#endif
    }

    private void Start()
    {
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.OnLanguageChanged += HandleLanguageChanged;
        SetControls(false);
#if UNITY_EDITOR
        ActivateExperiment();
#elif UNITY_ANDROID
        started = true;
        previousSleepTimeout = Screen.sleepTimeout;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        if (!paused)
            StartOrResumeSession();
#else
        ShowLocalizedHint("crr_android_only", "请在支持 Huawei AR Engine 的 Android 设备上运行");
#endif
    }

    private void HandleLanguageChanged()
    {
        if (initialHint && initialHint.gameObject.activeSelf && !string.IsNullOrEmpty(currentHintKey))
            initialHint.text = Loc.Get(currentHintKey, currentHintFallback);
        lastStatus = null;
        RefreshStatus();
    }

    private void Update()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AsyncTask.Update();
        if (!sharedSessionResumed)
            return;

        try
        {
            UpdateDisplayGeometry();
            ARSession.Update();
            if (anchor == null && ARFrame.GetTrackingState() == ARTrackable.TrackingState.TRACKING)
            {
                DrawPlanes();
                if (Input.touchCount == 1)
                {
                    Touch touch = Input.GetTouch(0);
                    if (touch.phase == TouchPhase.Began && !ModelManipulator.IsOverUi(touch.position, touch.fingerId))
                        TryPlaceOnTrackable(touch);
                }
            }
        }
        catch (ARDeadlineExceededException)
        {
            // A blocking frame can time out. Poll the next frame normally.
        }
        catch (Exception error)
        {
            FailSession(error);
        }
#endif
        RefreshStatus();
    }

    private void ConfigureShadows()
    {
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowProjection = ShadowProjection.CloseFit;
        QualitySettings.shadowCascades = 0;
        QualitySettings.shadowNearPlaneOffset = 0.5f;
        QualitySettings.shadowDistance = 3.5f;
        smoothedShadowDistance = QualitySettings.shadowDistance;

        foreach (Light light in FindObjectsOfType<Light>())
        {
            if (!light.enabled || light.type != LightType.Directional)
                continue;
            light.shadows = LightShadows.Soft;
            light.shadowResolution = LightShadowResolution.VeryHigh;
            light.shadowBias = 0.008f;
            light.shadowNormalBias = 0.12f;
            light.shadowNearPlane = 0.1f;
            light.shadowStrength = 0.72f;
            if (!shadowLight || light.intensity > shadowLight.intensity)
                shadowLight = light;
        }
    }

    private void UpdateShadowDistance()
    {
        if (!sceneExperimentRoot || !sceneExperimentRoot.activeInHierarchy)
            return;
        Camera activeCamera = Camera.main;
        if (!activeCamera || !activeCamera.isActiveAndEnabled)
            activeCamera = previewCamera;
        if (!activeCamera || !activeCamera.isActiveAndEnabled)
            return;

        Bounds bounds = new Bounds(sceneExperimentRoot.transform.position, Vector3.zero);
        bool hasBounds = false;
        foreach (Renderer renderer in shadowRenderers)
        {
            if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
                bounds.Encapsulate(renderer.bounds);
        }
        float radius = hasBounds ? bounds.extents.magnitude : sceneExperimentRoot.transform.lossyScale.magnitude * 0.5f;
        float target = Mathf.Clamp(Vector3.Distance(activeCamera.transform.position, bounds.center) + radius * 2.2f, 1.8f, 6.0f);
        smoothedShadowDistance = Mathf.Lerp(smoothedShadowDistance, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
        if (Mathf.Abs(QualitySettings.shadowDistance - smoothedShadowDistance) > 0.05f)
            QualitySettings.shadowDistance = smoothedShadowDistance;
    }

#if !UNITY_ANDROID || UNITY_EDITOR
    private void LateUpdate()
    {
        UpdateShadowDistance();
    }
#endif

    public void IncreaseTemperature()
    {
        experiment?.ChangeTemperature(1);
        RefreshStatus();
    }

    public void DecreaseTemperature()
    {
        experiment?.ChangeTemperature(-1);
        RefreshStatus();
    }

    public void IncreaseConcentration()
    {
        experiment?.ChangeConcentration(1);
        RefreshStatus();
    }

    public void DecreaseConcentration()
    {
        experiment?.ChangeConcentration(-1);
        RefreshStatus();
    }

    public void ToggleCatalyst()
    {
        experiment?.ToggleCatalyst();
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        if (experiment == null)
            return;
        string status = experiment.Status;
        if (status != lastStatus)
        {
            statusText.text = status;
            lastStatus = status;
        }
        RefreshControls();
    }

    private void SetControls(bool available)
    {
        controlsAvailable = available;
        RefreshControls();
    }

    private void RefreshControls()
    {
        bool available = controlsAvailable && experiment != null && sceneExperimentRoot.activeInHierarchy;
        // Same order as the right-hand rail in ExperimentSceneBuilder.BuildControls.
        SetControl(0, available && experiment.CanIncreaseTemperature);
        SetControl(1, available && experiment.CanDecreaseTemperature);
        SetControl(2, available && experiment.CanIncreaseConcentration);
        SetControl(3, available && experiment.CanDecreaseConcentration);
        SetControl(4, available);
        catalystHighlight.enabled = available && experiment.CatalystEnabled;
    }

    private void SetControl(int index, bool enabled)
    {
        controls[index].interactable = enabled;
        if (controlGroups[index])
        {
            float alpha = enabled ? 1f : 0.45f;
            if (controlGroups[index].alpha != alpha)
                controlGroups[index].alpha = alpha;
        }
    }

    private void ShowLocalizedHint(string key, string fallback)
    {
        currentHintKey = key;
        currentHintFallback = fallback;
        ShowHint(Loc.Get(key, fallback));
    }

    private void ShowHint(string text)
    {
        initialHint.text = text;
        initialHint.gameObject.SetActive(true);
    }

    private void ActivateExperiment()
    {
        sceneExperimentRoot.SetActive(true);
        EnsureGroundShadowCatcher();
        experiment = sceneExperimentRoot.GetComponent<IARExperiment>();
        initialHint.gameObject.SetActive(false);
        SetControls(true);
        RefreshStatus();
        OnExperimentPlaced?.Invoke(sceneExperimentRoot);
    }

    private void EnsureGroundShadowCatcher()
    {
        Material material = Resources.Load<Material>(ShadowCatcherName);
        if (!material)
            return;

        Transform character = transform.Find("模型");
        if (character && character.gameObject.activeInHierarchy)
        {
            foreach (Renderer renderer in character.GetComponentsInChildren<Renderer>())
            {
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    renderer.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        // Use a single shared shadow-catcher plane under the placement root covering both the
        // experiment apparatus and 师小E, eliminating overlapping transparent double shadows.
        EnsureSingleGroundShadowCatcher(transform, material);
        EnsureBaseContactShadow();

        if (shadowLight && shadowMapBinding == null)
        {
            // A transparent receiver is absent from the camera depth used by screen-space shadows.
            shadowMapBinding = new CommandBuffer { name = "AR ground directional shadow map" };
            shadowMapBinding.SetGlobalTexture("_ARShadowMap", BuiltinRenderTextureType.CurrentActive);
            shadowMapBinding.SetGlobalFloat(ShadowLightStrength, shadowLight.shadowStrength);
            shadowLight.AddCommandBuffer(LightEvent.AfterShadowMap, shadowMapBinding);
            Camera.onPreCull += ResetShadowMap;
        }
    }

    private static void ResetShadowMap(Camera camera)
    {
        // A camera with no visible casters may skip the light's shadow-map event.
        Shader.SetGlobalFloat(ShadowLightStrength, 0f);
    }

    private static void EnsureSingleGroundShadowCatcher(Transform root, Material material)
    {
        if (root.Find(ShadowCatcherName))
            return;

        Bounds localBounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer.name == ShadowCatcherName || renderer.name == BaseContactShadowName ||
                renderer.transform is RectTransform || renderer.GetComponent<TextMesh>())
                continue;

            Transform boundsTransform = renderer.transform;
            Bounds meshBounds;
            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned && skinned.sharedMesh)
            {
                meshBounds = skinned.localBounds;
                if (skinned.rootBone)
                    boundsTransform = skinned.rootBone;
            }
            else if (renderer is MeshRenderer)
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh)
                    continue;
                meshBounds = filter.sharedMesh.bounds;
            }
            else
            {
                continue;
            }

            if (meshBounds.size.sqrMagnitude == 0f)
                continue;

            Matrix4x4 toRoot = root.worldToLocalMatrix * boundsTransform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 point = toRoot.MultiplyPoint3x4(corner);
                if (!hasBounds)
                {
                    localBounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
                else
                    localBounds.Encapsulate(point);
            }
        }
        if (!hasBounds)
            return;

        GameObject catcher = GameObject.CreatePrimitive(PrimitiveType.Quad);
        catcher.name = ShadowCatcherName;
        DestroyImmediate(catcher.GetComponent<Collider>());
        catcher.transform.SetParent(root, false);
        catcher.transform.localPosition = new Vector3(localBounds.center.x, localBounds.min.y + 0.0008f, localBounds.center.z);
        catcher.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        float width = Mathf.Max(localBounds.size.x, 0.25f) * 2.0f;
        float depth = Mathf.Max(localBounds.size.z, 0.25f) * 2.0f;
        catcher.transform.localScale = new Vector3(width, depth, 1f);
        MeshRenderer catcherRenderer = catcher.GetComponent<MeshRenderer>();
        catcherRenderer.sharedMaterial = material;
        catcherRenderer.shadowCastingMode = ShadowCastingMode.Off;
        catcherRenderer.receiveShadows = true;
    }

    private void EnsureBaseContactShadow()
    {
        if (!sceneExperimentRoot)
            return;

        Transform root = sceneExperimentRoot.transform;
        if (root.Find(BaseContactShadowName))
            return;

        Material contactMaterial = Resources.Load<Material>(BaseContactShadowName);
        if (!contactMaterial)
            return;

        // Scene 1: hug the rectangular experiment bench ("实验台").
        // Scene 2: hug the reaction chamber cube/frame base.
        Transform target = root.Find("实验台");
        if (!target)
            target = root;

        Bounds localBounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer.name == ShadowCatcherName || renderer.name == BaseContactShadowName ||
                renderer.transform is RectTransform || renderer.GetComponent<TextMesh>() ||
                renderer.GetComponent<Rigidbody>() != null)
                continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh)
                continue;
            Bounds meshBounds = filter.sharedMesh.bounds;
            if (meshBounds.size.sqrMagnitude == 0f)
                continue;

            Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 point = toRoot.MultiplyPoint3x4(corner);
                if (!hasBounds)
                {
                    localBounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
                else
                    localBounds.Encapsulate(point);
            }
        }
        if (!hasBounds)
            return;

        float baseW = Mathf.Max(localBounds.size.x, 0.12f);
        float baseD = Mathf.Max(localBounds.size.z, 0.12f);
        float pad = Mathf.Clamp(Mathf.Min(baseW, baseD) * 0.24f, 0.045f, 0.11f);
        float quadW = baseW + pad * 2f;
        float quadD = baseD + pad * 2f;

        GameObject shadowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        shadowQuad.name = BaseContactShadowName;
        DestroyImmediate(shadowQuad.GetComponent<Collider>());
        shadowQuad.transform.SetParent(root, false);
        shadowQuad.transform.localPosition = new Vector3(localBounds.center.x, localBounds.min.y + 0.0004f, localBounds.center.z);
        shadowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadowQuad.transform.localScale = new Vector3(quadW, quadD, 1f);

        MeshRenderer rendererOut = shadowQuad.GetComponent<MeshRenderer>();
        rendererOut.sharedMaterial = contactMaterial;
        rendererOut.shadowCastingMode = ShadowCastingMode.Off;
        rendererOut.receiveShadows = false;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetVector(BoxHalfSizeProperty, new Vector4((baseW * 0.5f) / quadW, (baseD * 0.5f) / quadD, 0f, 0f));
        rendererOut.SetPropertyBlock(block);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void OnApplicationPause(bool isPaused)
    {
        paused = isPaused;
        if (!started || failed)
            return;
        if (paused && sharedSessionResumed)
        {
            try
            {
                ARSession.Pause();
                sharedSessionResumed = false;
            }
            catch (Exception error)
            {
                FailSession(error);
            }
        }
        else if (!paused)
        {
            StartOrResumeSession();
        }
    }

    private void StartOrResumeSession()
    {
        if (paused || permissionPending || failed)
            return;

        try
        {
            bool newSession = !sharedSessionCreated;
            if (newSession)
            {
                AREnginesSelector selector = AREnginesSelector.Instance;
                if ((selector.CheckDeviceExecuteAbility() & AREnginesAvaliblity.HUAWEI_AR_ENGINE) == 0)
                {
                    failed = true;
                    ShowLocalizedHint("crr_ar_unsupported", "此设备不支持 Huawei AR Engine");
                    return;
                }
                selector.SetAREngine(AREnginesType.HUAWEI_AR_ENGINE);
                if (AREnginesApk.Instance.RequestInstall(!installRequested) == ARInstallStatus.INSTALL_REQUESTED)
                {
                    installRequested = true;
                    ShowLocalizedHint("crr_ar_install", "请安装 Huawei AR Engine 后返回实验");
                    return;
                }
                if (!AndroidPermissionsRequest.IsPermissionGranted(CameraPermission))
                {
                    permissionPending = true;
                    AndroidPermissionsRequest.RequestPermission(new[] { CameraPermission }).ThenAction(result =>
                    {
                        if (!this)
                            return;
                        permissionPending = false;
                        if (result.IsAllGranted)
                            StartOrResumeSession();
                        else
                        {
                            failed = true;
                            ShowLocalizedHint("crr_camera_permission", "请启用相机权限后重载实验");
                        }
                    });
                    return;
                }

                ARSession.CreateSession();
                sharedSessionCreated = true;
                ARSession.Config(worldConfig);
            }

            if (!sharedSessionResumed)
            {
                ARSession.Resume();
                sharedSessionResumed = true;
            }
            if (newSession)
                ARSession.SetCameraTextureNameAuto();

            displaySize = Vector2Int.zero;
            UpdateDisplayGeometry();
            if (anchor != null)
                return;

            if (sharedAnchor != null)
            {
                if (sharedAnchor.GetTrackingState() != ARTrackable.TrackingState.STOPPED)
                {
                    AttachExperiment(sharedAnchor);
                    return;
                }
                sharedAnchor = null;
            }

            ShowLocalizedHint(ScanHintKey, ScanHint);
        }
        catch (Exception error)
        {
            FailSession(error);
        }
    }

    private void UpdateDisplayGeometry()
    {
        var size = new Vector2Int(Screen.width, Screen.height);
        if (size != displaySize || Screen.orientation != orientation)
        {
            displaySize = size;
            orientation = Screen.orientation;
            ARSession.SetDisplayGeometry(size.x, size.y);
        }
    }

    private void DrawPlanes()
    {
        // The native session may already contain planes found in the previous scene.
        ARFrame.GetTrackables(planes, syncedPlanes ? ARTrackableQueryFilter.NEW : ARTrackableQueryFilter.ALL);
        syncedPlanes = true;
        foreach (ARPlane plane in planes)
        {
            if (plane.GetARPlaneType() != ARPlane.ARPlaneType.HORIZONTAL_UPWARD_FACING ||
                plane.GetTrackingState() == ARTrackable.TrackingState.STOPPED ||
                plane.GetSubsumedBy() != null || !visualizedPlanes.Add(plane))
                continue;
            TrackedPlaneVisualizer visualizer = Instantiate(planePrefab);
            visualizer.Initialize(plane);
            visualizers.Add(visualizer);
        }
    }

    private void TryPlaceOnTrackable(Touch touch)
    {
        foreach (ARHitResult hit in ARFrame.HitTest(touch))
        {
            ARPlane plane = hit.GetTrackable() as ARPlane;
            if (!IsPlaceablePlane(plane, hit.HitPose))
                continue;
            ARAnchor placedAnchor;
            try
            {
                placedAnchor = hit.CreateAnchor();
            }
            catch (ARNotTrackingException)
            {
                continue;
            }
            if (placedAnchor == null)
                continue;

            sharedAnchor = placedAnchor;
            AttachExperiment(placedAnchor);
            ClearPlanes();
            return;
        }
    }

    private void AttachExperiment(ARAnchor placedAnchor)
    {
        anchor = placedAnchor;
        ApplyAnchorPose(anchor.GetPose());
        SetPlacedContentActive(true);
        ActivateExperiment();
    }

    private void ApplyAnchorPose(Pose pose)
    {
        float yaw = manipulator ? manipulator.UserYaw : 0f;
        transform.SetPositionAndRotation(pose.position, pose.rotation * Quaternion.Euler(0f, yaw, 0f));
    }

    private void SetPlacedContentActive(bool active)
    {
        placedContentVisible = active;
        for (int i = 0; i < transform.childCount; i++)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.activeSelf != active)
                child.SetActive(active);
        }
        if (manipulator)
            manipulator.enabled = active;
    }

    private static bool IsPlaceablePlane(ARPlane plane, Pose pose)
    {
        return plane != null && plane.GetTrackingState() == ARTrackable.TrackingState.TRACKING &&
            plane.GetARPlaneType() == ARPlane.ARPlaneType.HORIZONTAL_UPWARD_FACING && plane.IsPoseInPolygon(pose);
    }

    private void LateUpdate()
    {
        UpdateShadowDistance();
        if (!sharedSessionResumed || anchor == null)
            return;
        try
        {
            bool tracked = anchor.GetTrackingState() == ARTrackable.TrackingState.TRACKING;
            if (tracked)
                ApplyAnchorPose(anchor.GetPose());
            if (placedContentVisible != tracked)
            {
                SetPlacedContentActive(tracked);
                SetControls(tracked);
            }
        }
        catch (Exception error)
        {
            FailSession(error);
        }
    }

    private void ClearPlanes()
    {
        foreach (TrackedPlaneVisualizer visualizer in visualizers)
        {
            if (visualizer)
            {
                visualizer.gameObject.SetActive(false);
                Destroy(visualizer.gameObject);
            }
        }
        visualizers.Clear();
        visualizedPlanes.Clear();
        planes.Clear();
    }

    private void FailSession(Exception error)
    {
        failed = true;
        SetControls(false);
        ShowLocalizedHint("crr_ar_failed", "AR 初始化或跟踪失败，请检查 AR 服务和相机权限后重载实验");
        Debug.LogWarning(error.ToString(), this);
        StopSession();
    }

    private void StopSession()
    {
        preserveSessionOnNextDestroy = false;
        sharedSessionResumed = false;
        ClearPlanes();
        SetPlacedContentActive(false);
        try
        {
            if (sharedAnchor != null)
                sharedAnchor.Detach();
        }
        catch (Exception error)
        {
            Debug.LogWarning(error.ToString(), this);
        }
        finally
        {
            sharedAnchor = null;
            anchor = null;
        }
        if (sharedSessionCreated)
        {
            sharedSessionCreated = false;
            try
            {
                ARSession.Stop();
            }
            catch (Exception error)
            {
                Debug.LogWarning(error.ToString(), this);
            }
        }
    }
    private void OnApplicationQuit()
    {
        StopSession();
    }
#endif

    private void OnDestroy()
    {
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.OnLanguageChanged -= HandleLanguageChanged;
        if (shadowMapBinding != null)
        {
            Camera.onPreCull -= ResetShadowMap;
            if (shadowLight)
                shadowLight.RemoveCommandBuffer(LightEvent.AfterShadowMap, shadowMapBinding);
            shadowMapBinding.Release();
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        if (preserveSessionOnNextDestroy)
        {
            preserveSessionOnNextDestroy = false;
            ClearPlanes();
        }
        else
        {
            StopSession();
        }
        if (started)
            Screen.sleepTimeout = previousSleepTimeout;
#endif
        OnExperimentPlaced = null;
    }
}
