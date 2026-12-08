using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Serialization;
using UnityEngine.XR;

/// <summary>
/// 실제 XR 장치(헤드셋·컨트롤러)의 포즈를 관 내부 시점과 프로젝트 손 리그에 적용합니다.
///
/// 보정 방식
/// - 머리: 헤드셋이 바라보는 좌우 방향만 관의 발 쪽에 맞춥니다. 위아래·옆 기울기는 실제 중력을 그대로 따르므로
///   보정하는 순간 고개를 숙이거나 기울이고 있어도 수평이 틀어지지 않습니다.
/// - 손 위치: 실제 머리에 대한 실제 손의 위치를 그대로 옮깁니다(몸 기준 1:1). 앱 시작 때 컨트롤러가 책상 위에 있었더라도
///   손에 쥐는 순간부터 제자리에 보입니다.
/// - 손 회전: 보정하는 순간의 컨트롤러 방향을 손 리그의 기본 방향으로 봅니다.
/// - 다시 맞추기: 시작 트리거를 눌러 깨어날 때(Title → WakingUp)와, Meta 버튼 길게 누르기로 정면을 다시 맞출 때.
/// - 관 안 제한: 시점과 손목이 관 내부 경계(여유 거리 포함)를 넘지 않습니다. 쥔 물체는 잡기 컴포넌트가 따로 관 안에 둡니다.
/// </summary>
[DefaultExecutionOrder(32000)]
public sealed class ControllerHandPoseBridge : MonoBehaviour
{
    [Header("손 루트 대상")]
    [FormerlySerializedAs("leftWrist")]
    [SerializeField] private Transform leftHandRoot;
    [FormerlySerializedAs("rightWrist")]
    [SerializeField] private Transform rightHandRoot;

    [Header("추적 설정")]
    [Tooltip("머리에서 손까지의 실제 거리에 곱하는 배율입니다. 1이면 실제와 같습니다.")]
    [SerializeField, Min(0f)] private float positionScale = 1f;
    [SerializeField] private bool applyRotation = true;
    [Tooltip("컨트롤러 기준점(손잡이 가운데)에서 손목까지의 거리(m, 컨트롤러 좌표). 손이 실제보다 앞에 보이면 z를 음수로 조금 줄입니다.")]
    [SerializeField] private Vector3 controllerToWristOffset = Vector3.zero;

    [Header("관 안 제한")]
    [Tooltip("켜면 시점과 손목이 관 내부를 벗어나지 않게 합니다.")]
    [SerializeField] private bool keepInsideCoffin = true;
    [Tooltip("비워 두면 같은 오브젝트의 PcSimulatorHandControls에 연결된 관 내부 BoxCollider를 씁니다.")]
    [SerializeField] private BoxCollider coffinInterior;
    [Tooltip("시점(눈)이 관 벽·뚜껑·바닥에서 떨어져 있어야 하는 거리(m)")]
    [SerializeField, Range(0f, 0.2f)] private float headWallMargin = 0.08f;
    [Tooltip("손목이 관 벽·뚜껑·바닥에서 떨어져 있어야 하는 거리(m)")]
    [SerializeField, Range(0f, 0.2f)] private float handWallMargin = 0.05f;

    [Header("다시 맞추기")]
    [Tooltip("시작 트리거를 눌러 깨어날 때 머리 방향·위치와 손 회전을 다시 맞춥니다.")]
    [SerializeField] private bool recalibrateOnWakeUp = true;
    [Tooltip("헤드셋에서 정면을 다시 맞추면(Meta 버튼 길게 누르기) 따라서 다시 맞춥니다.")]
    [SerializeField] private bool recalibrateOnRecenter = true;

    [Header("VR 근거리 표시")]
    [Tooltip("VR 세션 동안 카메라 근거리 클립면을 이 값으로 낮춥니다. 손 프리팹 카메라 기본값 0.3m에서는 관 뚜껑·벽·손이 잘려 보입니다.")]
    [SerializeField] private bool overrideVrNearClipPlane = true;
    [SerializeField, Range(0.01f, 0.3f)] private float vrNearClipPlane = 0.03f;

    private readonly HandCalibration leftCalibration = new();
    private readonly HandCalibration rightCalibration = new();
    private readonly List<XRInputSubsystem> subscribedInputSubsystems = new();
    private static readonly List<XRInputSubsystem> inputSubsystemBuffer = new();

    private Camera trackingCamera;
    private TrackedPoseDriver cameraPoseDriver;
    private Transform cameraParent;
    private Transform leftWrist;
    private Transform rightWrist;
    private GameFlowManager gameFlow;
    private Pose cameraStartPose;
    private Pose headStartPose;
    private Quaternion yawAlignment = Quaternion.identity;
    private bool headCalibrated;
    private bool recalibrateRequested;
    private string recalibrateReason;
    private bool cameraDriverWasEnabled;
    private bool nearClipOverridden;
    private float originalNearClipPlane;

    private sealed class HandCalibration
    {
        internal bool calibrated;
        internal Quaternion restRotation;
        internal bool restRotationCaptured;
        internal Quaternion rotationOffset = Quaternion.identity;
    }

    private void Awake()
    {
        PcSimulatorHandControls pcControls = GetComponent<PcSimulatorHandControls>();
        if (pcControls != null)
        {
            if (coffinInterior == null)
                coffinInterior = pcControls.PlayArea;
            leftWrist = pcControls.LeftHandPoseAnchor;
            rightWrist = pcControls.RightHandPoseAnchor;
        }

        // 손 리그의 기본 회전(보정 순간의 컨트롤러 방향에 대응시킬 방향)을 추적이 시작되기 전에 저장합니다.
        CaptureRestRotation(leftHandRoot, leftCalibration);
        CaptureRestRotation(rightHandRoot, rightCalibration);

        trackingCamera = pcControls != null ? pcControls.TrackingCamera : null;
        if (trackingCamera == null)
            return;

        Transform cameraTransform = trackingCamera.transform;
        cameraParent = cameraTransform.parent;
        cameraStartPose = new Pose(cameraTransform.localPosition, cameraTransform.localRotation);
        cameraPoseDriver = trackingCamera.GetComponent<TrackedPoseDriver>();
    }

    private void Start()
    {
        gameFlow = FindAnyObjectByType<GameFlowManager>();
        if (gameFlow != null)
            gameFlow.StateChanged += OnGameStateChanged;
    }

    private void OnEnable()
    {
        Application.onBeforeRender += ApplyBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= ApplyBeforeRender;
        UnsubscribeRecenter();
        RestoreHeadTracking();
    }

    private void OnDestroy()
    {
        if (gameFlow != null)
            gameFlow.StateChanged -= OnGameStateChanged;
    }

    private void LateUpdate()
    {
        if (ShouldRunVrBridge())
            ApplyTracking();
        else
            RestoreHeadTracking();
    }

    [BeforeRenderOrder(32000)]
    private void ApplyBeforeRender()
    {
        if (ShouldRunVrBridge())
            ApplyTracking();
    }

    private static bool ShouldRunVrBridge()
    {
#if UNITY_EDITOR
        // OpenXR 로더나 가상 HMD만 활성인 PC에서는 시뮬레이터 손 포즈를 덮어쓰지 않습니다.
        return PcSimulatorHandControls.IsPhysicalXRDeviceActive();
#else
        return true;
#endif
    }

    /// <summary>다음 프레임에 머리 방향·위치와 손 회전을 다시 맞춥니다.</summary>
    public void RequestRecalibration(string reason)
    {
        recalibrateRequested = true;
        recalibrateReason = reason;
    }

    private void OnGameStateChanged(GameFlowManager.GameState state)
    {
        if (recalibrateOnWakeUp && state == GameFlowManager.GameState.WakingUp)
            RequestRecalibration("시작 트리거");
    }

    private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
    {
        if (recalibrateOnRecenter)
            RequestRecalibration("헤드셋 정면 다시 맞춤");
    }

    private void ApplyTracking()
    {
        if (!ApplyHeadPose())
            return;

        ApplyHandPose(XRNode.LeftHand, leftHandRoot, leftWrist, leftCalibration);
        ApplyHandPose(XRNode.RightHand, rightHandRoot, rightWrist, rightCalibration);
    }

    private bool ApplyHeadPose()
    {
        if (trackingCamera == null || trackingCamera.transform.parent != cameraParent ||
            !TryReadPose(XRNode.Head, out Pose headPose))
            return headCalibrated;

        if (!headCalibrated)
        {
            CalibrateHead(headPose, "처음 헤드셋 인식");
            if (cameraPoseDriver != null)
            {
                cameraDriverWasEnabled = cameraPoseDriver.enabled;
                cameraPoseDriver.enabled = false;
            }

            ApplyVrNearClipPlane();
            SubscribeRecenter();
        }
        else if (recalibrateRequested)
        {
            CalibrateHead(headPose, recalibrateReason);
            leftCalibration.calibrated = false;
            rightCalibration.calibrated = false;
        }

        recalibrateRequested = false;

        Vector3 localPosition = MapTrackingPointToCameraSpace(headPose.position);
        if (keepInsideCoffin && cameraParent != null)
        {
            Vector3 world = cameraParent.TransformPoint(localPosition);
            Vector3 clamped = ClampInsideCoffin(world, headWallMargin);
            localPosition = cameraParent.InverseTransformPoint(clamped);
        }

        trackingCamera.transform.SetLocalPositionAndRotation(localPosition, yawAlignment * headPose.rotation);
        return true;
    }

    private void CalibrateHead(Pose headPose, string reason)
    {
        headStartPose = headPose;
        Quaternion cameraYaw = YawOnly(cameraStartPose.rotation);
        Quaternion headYaw = YawOnly(headPose.rotation);
        yawAlignment = cameraYaw * Quaternion.Inverse(headYaw);
        headCalibrated = true;
        Debug.Log($"[XR 추적] 시점 맞춤({reason}): 좌우 {yawAlignment.eulerAngles.y:F0}도 회전, " +
                  $"헤드셋 기울기 위아래 {SignedAngle(headPose.rotation.eulerAngles.x):F0}도·옆 {SignedAngle(headPose.rotation.eulerAngles.z):F0}도는 그대로 둠", this);
    }

    /// <summary>
    /// 헤드셋 추적 공간의 점을 카메라 부모 공간으로 옮깁니다. 보정한 순간의 머리 위치가 카메라 시작 위치에 옵니다.
    /// </summary>
    private Vector3 MapTrackingPointToCameraSpace(Vector3 trackingPoint)
    {
        return cameraStartPose.position + yawAlignment * (trackingPoint - headStartPose.position);
    }

    private void ApplyHandPose(XRNode node, Transform hand, Transform wrist, HandCalibration calibration)
    {
        if (hand == null || !TryReadPose(node, out Pose devicePose))
            return;

        Quaternion parentRotation = cameraParent != null ? cameraParent.rotation : Quaternion.identity;
        Quaternion controllerWorldRotation = parentRotation * yawAlignment * devicePose.rotation;

        if (!calibration.calibrated)
        {
            if (!calibration.restRotationCaptured)
                CaptureRestRotation(hand, calibration);
            calibration.rotationOffset = Quaternion.Inverse(controllerWorldRotation) * calibration.restRotation;
            calibration.calibrated = true;
            Debug.Log($"[XR 추적] {node} 컨트롤러 방향을 손의 기본 방향으로 맞췄습니다.", this);
        }

        // 실제 머리에 대한 실제 손 위치를 그대로 옮깁니다.
        Vector3 headTracking = headStartPose.position;
        Vector3 offsetFromHead = (devicePose.position - headTracking) * positionScale;
        Vector3 wristTracking = headTracking + offsetFromHead + devicePose.rotation * controllerToWristOffset;
        Vector3 wristLocal = MapTrackingPointToCameraSpace(wristTracking);
        Vector3 wristWorld = cameraParent != null ? cameraParent.TransformPoint(wristLocal) : wristLocal;
        if (keepInsideCoffin)
            wristWorld = ClampInsideCoffin(wristWorld, handWallMargin);

        Quaternion rotation = applyRotation ? controllerWorldRotation * calibration.rotationOffset : hand.rotation;
        hand.rotation = rotation;

        // 손 루트(팔)를 옮겨 손목이 목표 위치에 오게 합니다. 손목을 모르면 손 루트를 바로 옮깁니다.
        Vector3 wristNow = wrist != null && wrist.IsChildOf(hand) ? wrist.position : hand.position;
        hand.position += wristWorld - wristNow;
    }

    private void CaptureRestRotation(Transform hand, HandCalibration calibration)
    {
        if (hand == null)
            return;
        calibration.restRotation = hand.rotation;
        calibration.restRotationCaptured = true;
    }

    private Vector3 ClampInsideCoffin(Vector3 world, float margin)
    {
        if (coffinInterior == null)
            return world;

        Transform frame = coffinInterior.transform;
        Vector3 scale = frame.lossyScale;
        Vector3 local = frame.InverseTransformPoint(world) - coffinInterior.center;
        Vector3 half = coffinInterior.size * 0.5f;
        local.x = ClampAxis(local.x, half.x, margin, scale.x);
        local.y = ClampAxis(local.y, half.y, margin, scale.y);
        local.z = ClampAxis(local.z, half.z, margin, scale.z);
        return frame.TransformPoint(local + coffinInterior.center);
    }

    private static float ClampAxis(float value, float half, float marginWorld, float scale)
    {
        float absScale = Mathf.Abs(scale) > 0.0001f ? Mathf.Abs(scale) : 1f;
        float limit = Mathf.Max(0f, half - marginWorld / absScale);
        return Mathf.Clamp(value, -limit, limit);
    }

    /// <summary>
    /// 회전에서 좌우(Y축) 방향만 남깁니다. 정면이 거의 위·아래를 보면(누워서 천장을 보는 자세)
    /// 머리 위쪽(정수리) 방향으로 몸의 발 쪽을 판단합니다.
    /// </summary>
    private static Quaternion YawOnly(Quaternion rotation)
    {
        Vector3 forward = rotation * Vector3.forward;
        Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
        if (flat.sqrMagnitude < 0.09f)
        {
            Vector3 up = rotation * Vector3.up;
            // 위를 보면 정수리가 머리 쪽을 향하므로 발 쪽은 그 반대, 아래를 보면 정수리가 발 쪽을 향합니다.
            flat = Vector3.ProjectOnPlane(forward.y > 0f ? -up : up, Vector3.up);
        }

        if (flat.sqrMagnitude < 0.0001f)
            return Quaternion.identity;
        return Quaternion.LookRotation(flat.normalized, Vector3.up);
    }

    private static float SignedAngle(float degrees) => degrees > 180f ? degrees - 360f : degrees;

    private void SubscribeRecenter()
    {
        if (subscribedInputSubsystems.Count > 0)
            return;

        SubsystemManager.GetSubsystems(inputSubsystemBuffer);
        foreach (XRInputSubsystem subsystem in inputSubsystemBuffer)
        {
            subsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
            subscribedInputSubsystems.Add(subsystem);
        }
    }

    private void UnsubscribeRecenter()
    {
        foreach (XRInputSubsystem subsystem in subscribedInputSubsystems)
        {
            if (subsystem != null)
                subsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
        }

        subscribedInputSubsystems.Clear();
    }

    private void RestoreHeadTracking()
    {
        leftCalibration.calibrated = false;
        rightCalibration.calibrated = false;
        recalibrateRequested = false;
        if (!headCalibrated)
            return;

        headCalibrated = false;
        if (trackingCamera != null && trackingCamera.transform.parent == cameraParent)
            trackingCamera.transform.SetLocalPositionAndRotation(cameraStartPose.position, cameraStartPose.rotation);
        if (cameraPoseDriver != null)
            cameraPoseDriver.enabled = cameraDriverWasEnabled;
        RestoreNearClipPlane();
    }

    private void ApplyVrNearClipPlane()
    {
        if (!overrideVrNearClipPlane || trackingCamera == null || nearClipOverridden)
            return;

        originalNearClipPlane = trackingCamera.nearClipPlane;
        trackingCamera.nearClipPlane = vrNearClipPlane;
        nearClipOverridden = true;
        Debug.Log($"[XR 추적] VR 근거리 클립면 {originalNearClipPlane:F3}m → {vrNearClipPlane:F3}m", this);
    }

    private void RestoreNearClipPlane()
    {
        if (!nearClipOverridden)
            return;

        if (trackingCamera != null)
            trackingCamera.nearClipPlane = originalNearClipPlane;
        nearClipOverridden = false;
    }

    private static bool TryReadPose(XRNode node, out Pose pose)
    {
        pose = default;
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid || (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked))
            return false;

        bool isHead = node == XRNode.Head;
        if (isHead && device.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 eyePosition) &&
            device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion eyeRotation))
        {
            pose = new Pose(eyePosition, eyeRotation);
            return true;
        }

        if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position) ||
            !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
            return false;

        pose = new Pose(position, rotation);
        return true;
    }
}
