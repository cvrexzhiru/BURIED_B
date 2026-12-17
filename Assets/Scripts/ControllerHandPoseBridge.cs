using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Serialization;
using UnityEngine.XR;

/// <summary>
/// 실제 XR 장치(헤드셋·컨트롤러)의 포즈를 관 내부 시점과 프로젝트 손 리그에 적용합니다.
///
/// 보정 방식
/// - 머리: 헤드셋이 바라보는 좌우 방향을 관의 발 쪽에 맞춥니다. 보정하는 순간 고개를 숙이거나 기울이고 있어도 수평이 틀어지지 않습니다.
/// - 누운 자세(step13): 앉거나 서서 플레이하면 몸 기준을 90도 눕혀, 정면을 보면 관 뚜껑(위)이 보입니다.
///   실제 정면 → 관 위쪽, 실제 정수리 쪽 → 관 머리 쪽, 실제 아래(무릎) → 관 발 쪽. 손도 같이 맞춰져 앞으로 뻗으면 뚜껑 쪽으로 뻗습니다.
///   보정하는 순간 헤드셋이 이미 위를 보고 있으면(실제로 누워서 플레이) 눕히지 않습니다.
/// - 손 위치: 실제 머리에 대한 실제 손의 위치를 그대로 옮깁니다(몸 기준 1:1). 앱 시작 때 컨트롤러가 책상 위에 있었더라도
///   손에 쥐는 순간부터 제자리에 보입니다.
/// - 손 회전: 보정하는 순간의 컨트롤러 방향을 손 리그의 기본 방향으로 봅니다.
/// - 다시 맞추기: 시작 트리거를 눌러 깨어날 때(Title → WakingUp)와, Meta 버튼 길게 누르기로 정면을 다시 맞출 때.
/// - 관 안 제한: 시점과 손목이 관 내부 경계(여유 거리 포함)를 넘지 않습니다. 쥔 물체는 잡기 컴포넌트가 따로 관 안에 둡니다.
/// - 머리 기준점: 카메라 시작 위치를 관 안(벽에서 조금 안쪽)으로 보정해 기준으로 씁니다. 그래야 고개를 들고 숙이는 만큼
///   시점이 실제로 움직입니다.
/// - 몸 기준 머리 범위: 머리는 기준점에서 목을 움직이는 정도만 움직입니다. 서거나 앉아서 걸음을 옮겨도
///   시점이 관을 따라 미끄러지지 않습니다.
/// - 손은 화면에 보이는 머리를 기준으로 둡니다(실제 머리→실제 손 거리 그대로). 머리가 범위나 벽에 막혀도 손이 몸에서 떨어지지 않습니다.
/// - 시뮬레이터 손 조작(에디터 전용): Meta XR Simulator처럼 키보드로 컨트롤러 위치를 옮길 수 없는 런타임에서
///   썸스틱·A/B 버튼으로 손을 옮기고 썸스틱 누르기로 위로 휘두릅니다. Quest 빌드에는 동작하지 않습니다.
/// </summary>
[DefaultExecutionOrder(32000)]
public sealed class ControllerHandPoseBridge : MonoBehaviour
{
    public enum LyingViewMode
    {
        /// <summary>보정 순간 헤드셋이 거의 위를 보고 있지 않으면 눕힘(기본)</summary>
        Auto,
        /// <summary>늘 눕힘</summary>
        Always,
        /// <summary>눕히지 않음(정면 = 관의 발 쪽, step13 이전 방식)</summary>
        Off
    }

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
    [Tooltip("손과 든 물체가 양철통 같은 장애물(HandBlockers)을 통과하지 않게 표면에서 멈춥니다.")]
    [SerializeField] private bool blockObstacles = true;
    [Tooltip("비워 두면 같은 오브젝트의 PcSimulatorHandControls에 연결된 관 내부 BoxCollider를 씁니다.")]
    [SerializeField] private BoxCollider coffinInterior;
    [Tooltip("시점(눈)이 관 벽·뚜껑·바닥에서 떨어져 있어야 하는 거리(m)")]
    [SerializeField, Range(0f, 0.2f)] private float headWallMargin = 0.08f;
    [Tooltip("손목이 관 벽·뚜껑·바닥에서 떨어져 있어야 하는 거리(m)")]
    [SerializeField, Range(0f, 0.2f)] private float handWallMargin = 0.05f;

    [Header("몸 기준 머리 이동 범위")]
    [Tooltip("켜면 시점이 보정한 머리 위치에서 아래 범위까지만 움직입니다. 걸음을 옮겨도 시점이 관을 따라 미끄러지지 않습니다.")]
    [SerializeField] private bool limitHeadToBody = true;
    [Tooltip("머리가 움직일 수 있는 거리(m, 한쪽 방향): x=좌우, y=위아래, z=앞뒤(발 쪽이 +). 관 벽 제한은 따로 적용됩니다.")]
    [SerializeField] private Vector3 headMoveRange = new Vector3(0.15f, 0.15f, 0.2f);
    [Tooltip("손 위치를 화면에 보이는 머리 기준으로 둡니다. 머리가 몸 범위나 관 벽에 막혀 멈추면 손도 같이 따라와 몸에서 떨어지지 않습니다. 끄면 보정 순간의 머리 기준으로만 계산합니다.")]
    [SerializeField] private bool handsFollowHead = true;
    [Tooltip("카메라 시작 위치가 관 벽(여유 거리 포함)에 너무 붙어 있거나 관 밖이면, 벽에서 이만큼(m) 더 안쪽을 머리 기준점으로 씁니다. 그래야 고개를 들거나 숙일 여유가 생깁니다.")]
    [SerializeField, Range(0f, 0.2f)] private float headRestClearance = 0.06f;

#pragma warning disable 0414 // 아래 값은 에디터에서만 씁니다. 빌드와 직렬화 구조를 같게 두려고 필드는 항상 선언합니다.
    [Header("시뮬레이터 손 조작 (에디터 전용)")]
    [Tooltip("Meta XR Simulator에서 썸스틱(Y/H/G/J)=앞뒤·좌우, B/Y(N)=위, A/X(B)=아래, 썸스틱 누르기(I)=위로 휘두르기, A/X+B/Y 같이=원위치. Quest 빌드에서는 동작하지 않습니다.")]
    [SerializeField] private bool simulatorHandControls = true;
    [Tooltip("OpenXR 런타임 이름에 이 글자가 있으면 시뮬레이터로 봅니다.")]
    [SerializeField] private string simulatorRuntimeKeyword = "Simulator";
    [Tooltip("손을 옮기는 속도(m/s)")]
    [SerializeField, Range(0.05f, 1f)] private float simulatorMoveSpeed = 0.3f;
    [Tooltip("컨트롤러 위치에서 손을 옮길 수 있는 최대 거리(m, 축마다)")]
    [SerializeField, Range(0.1f, 1f)] private float simulatorMoveLimit = 0.6f;
    [Tooltip("썸스틱 누르기로 휘두를 때 위로 올라가는 높이(m)")]
    [SerializeField, Range(0.05f, 0.4f)] private float simulatorSwingHeight = 0.2f;
    [Tooltip("휘두를 때 올라가는 시간(초). 높이 ÷ 시간이 타격 속도입니다(기본 2 m/s).")]
    [SerializeField, Range(0.05f, 0.5f)] private float simulatorSwingUpTime = 0.1f;
    [Tooltip("휘두른 뒤 내려오는 시간(초)")]
    [SerializeField, Range(0.05f, 0.5f)] private float simulatorSwingDownTime = 0.2f;
#pragma warning restore 0414

    [Header("다시 맞추기")]
    [Tooltip("시작 트리거를 눌러 깨어날 때 머리 방향·위치와 손 회전을 다시 맞춥니다.")]
    [SerializeField] private bool recalibrateOnWakeUp = true;
    [Tooltip("헤드셋에서 정면을 다시 맞추면(Meta 버튼 길게 누르기) 따라서 다시 맞춥니다.")]
    [SerializeField] private bool recalibrateOnRecenter = true;

    [Header("누운 자세 (step13)")]
    [Tooltip("자동: 앉거나 서서 플레이하면 몸 기준을 90도 눕혀 정면을 보면 관 뚜껑이 보이게 합니다. 보정 순간 헤드셋이 이미 위를 보고 있으면(실제로 누움) 그대로 둡니다. 항상: 늘 눕힘. 끔: 정면이 관의 발 쪽(예전 방식).")]
    [SerializeField] private LyingViewMode lyingView = LyingViewMode.Auto;
    [Tooltip("자동일 때, 보정 순간 헤드셋 정면이 수평보다 이 각도(도) 넘게 위를 보면 실제로 누워 있다고 봅니다.")]
    [SerializeField, Range(30f, 85f)] private float physicallyLyingAngle = 50f;
    [Tooltip("켜면 정면을 볼 때 관 뚜껑만 보이지 않고, 화면 아래쪽에 양철통 윗부분이 걸쳐 보이도록 시선을 발 쪽으로 조금 내립니다(step16). 끄면 정면 = 관 뚜껑(step13).")]
    [SerializeField] private bool lyingViewShowsTinCan = true;
    [Tooltip("정면을 볼 때 양철통 윗면을 시선 중심보다 이 각도(도)만큼 아래에 둡니다. Quest 3S 화면 아래 끝이 약 45도이므로 30이면 통 윗부분이 아래쪽에 걸쳐 보입니다.")]
    [SerializeField, Range(10f, 45f)] private float lyingTinTopBelowCenter = 30f;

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
    private Quaternion trackingAlignment = Quaternion.identity; // 추적 공간 → 카메라 부모 공간(좌우 맞춤 + 누운 자세)
    private bool headCalibrated;
    private bool recalibrateRequested;
    private string recalibrateReason;
    private bool cameraDriverWasEnabled;
    private bool nearClipOverridden;
    private float originalNearClipPlane;

    // 몸 기준 머리 범위
    private Quaternion bodyFrame = Quaternion.identity; // 카메라 부모 공간에서 몸의 좌우·위·앞(발 쪽) 축
    private Vector3 headRestLocal;                      // 머리 기준점(카메라 부모 공간). 관 안으로 보정한 카메라 시작 위치
    private Vector3 renderedHeadLocal;                  // 이번 프레임에 실제로 놓은 시점 위치(카메라 부모 공간)
    private Vector3 trackedHeadPosition;                // 이번 프레임의 헤드셋 위치(추적 공간)
    private bool headLimitLogged;

    private sealed class HandCalibration
    {
        internal bool calibrated;
        internal Quaternion restRotation;
        internal bool restRotationCaptured;
        internal Quaternion rotationOffset = Quaternion.identity;
    }

#if UNITY_EDITOR
    private sealed class SimulatorHandState
    {
        internal Vector3 offset;          // 몸 기준 축(bodyFrame)으로 옮긴 거리
        internal float swingTime = -1f;   // 0 이상이면 휘두르는 중
        internal bool stickWasPressed;
        internal bool resetWasPressed;
        internal bool movedLogged;
    }

    private readonly SimulatorHandState leftSimulator = new();
    private readonly SimulatorHandState rightSimulator = new();
    private bool simulatorRuntimeChecked;
    private bool simulatorRuntimeActive;
#endif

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
        bodyFrame = YawOnly(cameraStartPose.rotation);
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
        {
#if UNITY_EDITOR
            UpdateSimulatorHandControls(Time.deltaTime);
#endif
            ApplyTracking();
        }
        else
        {
            RestoreHeadTracking();
        }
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

        Vector3 rawLocalPosition = MapTrackingPointToCameraSpace(headPose.position);
        Vector3 localPosition = LimitHeadToBody(rawLocalPosition);
        if (keepInsideCoffin && cameraParent != null)
        {
            Vector3 world = cameraParent.TransformPoint(localPosition);
            Vector3 clamped = ClampInsideCoffin(world, headWallMargin);
            localPosition = cameraParent.InverseTransformPoint(clamped);
        }

        renderedHeadLocal = localPosition;
        trackedHeadPosition = headPose.position;
        trackingCamera.transform.SetLocalPositionAndRotation(localPosition, trackingAlignment * headPose.rotation);
        return true;
    }

    private void CalibrateHead(Pose headPose, string reason)
    {
        headStartPose = headPose;
        Quaternion cameraYaw = YawOnly(cameraStartPose.rotation);
        Quaternion headYaw = YawOnly(headPose.rotation);
        float lookUp = HeadLookUpAngle(headPose.rotation);
        LyingViewApplied = lyingView == LyingViewMode.Always ||
                           (lyingView == LyingViewMode.Auto && lookUp < physicallyLyingAngle);
        // 머리 기준점을 먼저 정해야 그 자리에서 양철통이 보이는 높이를 잴 수 있습니다(기준점은 시점 회전과 무관).
        UpdateHeadRest();
        // 누운 자세: 몸의 좌우 축을 중심으로 LyingTilt도 → 실제 정면(수평)은 관 위쪽, 실제 위(정수리)는 관 머리 쪽.
        // step16: 90도(바로 위 뚜껑) 대신 양철통 윗부분이 화면 아래쪽에 보이는 높이로 맞춥니다.
        string tiltNote = "";
        LyingTilt = LyingStartView.LidTilt;
        TinTopBelowViewCenter = float.NaN;
        if (LyingViewApplied && lyingViewShowsTinCan)
        {
            Vector3 eye = cameraParent != null ? cameraParent.TransformPoint(headRestLocal) : headRestLocal;
            if (LyingStartView.TryGetTilt(cameraParent, cameraYaw, eye, lyingTinTopBelowCenter, out float tilt, out float tinTop))
            {
                LyingTilt = tilt;
                TinTopBelowViewCenter = tilt - tinTop;
                tiltNote = $", 시선 높이 {tilt:F0}도(90이면 뚜껑 정면) → 양철통 윗면이 시선 중심보다 {TinTopBelowViewCenter:F0}도 아래 ({LyingStartView.LastDetail})";
            }
            else
            {
                tiltNote = ", 양철통을 찾지 못해 시선 높이 90도(뚜껑 정면)";
            }
        }
        Quaternion lie = LyingViewApplied ? Quaternion.AngleAxis(-LyingTilt, Vector3.right) : Quaternion.identity;
        trackingAlignment = cameraYaw * lie * Quaternion.Inverse(headYaw);
        headCalibrated = true;
        Debug.Log($"[XR 추적] 시점 맞춤({reason}): 좌우 {(Quaternion.Inverse(headYaw) * cameraYaw).eulerAngles.y:F0}도 회전, " +
                  (LyingViewApplied
                      ? $"누운 자세 적용(헤드셋 정면이 수평보다 {lookUp:F0}도 위 → 정면을 보면 관 위쪽이 보임{tiltNote})"
                      : $"누운 자세 안 함({(lyingView == LyingViewMode.Off ? "설정 끔" : $"헤드셋이 이미 {lookUp:F0}도 위를 봄, 실제로 누운 것으로 봄")})") +
                  $", 헤드셋 기울기 위아래 {SignedAngle(headPose.rotation.eulerAngles.x):F0}도·옆 {SignedAngle(headPose.rotation.eulerAngles.z):F0}도", this);
    }

    /// <summary>
    /// 머리 기준점을 정합니다. 카메라 시작 위치가 관 벽에 붙어 있거나 관 밖이면 벽에서 조금 안쪽으로 옮깁니다.
    /// 기준점이 관 밖에 있으면 시점이 늘 벽에 눌려 고개를 움직여도 시점이 따라오지 않고, 손도 그만큼 어긋납니다.
    /// </summary>
    private void UpdateHeadRest()
    {
        headRestLocal = cameraStartPose.position;
        if (!keepInsideCoffin || cameraParent == null || coffinInterior == null)
            return;

        Vector3 startWorld = cameraParent.TransformPoint(cameraStartPose.position);
        Vector3 restWorld = ClampInsideCoffin(startWorld, headWallMargin + headRestClearance);
        headRestLocal = cameraParent.InverseTransformPoint(restWorld);

        float moved = Vector3.Distance(startWorld, restWorld);
        if (moved > 0.01f)
        {
            Debug.Log($"[XR 추적] 카메라 시작 위치가 관 벽에 너무 가깝거나 관 밖이라(관 기준 {CoffinLocal(startWorld):F2}) " +
                      $"{moved:F2}m 안쪽(관 기준 {CoffinLocal(restWorld):F2})을 머리 기준점으로 씁니다.", this);
        }
    }

    private Vector3 CoffinLocal(Vector3 world)
    {
        return coffinInterior != null
            ? coffinInterior.transform.InverseTransformPoint(world) - coffinInterior.center
            : world;
    }

    /// <summary>
    /// 헤드셋 추적 공간의 점을 카메라 부모 공간으로 옮깁니다. 보정한 순간의 머리 위치가 카메라 시작 위치에 옵니다.
    /// </summary>
    private Vector3 MapTrackingPointToCameraSpace(Vector3 trackingPoint)
    {
        return headRestLocal + trackingAlignment * (trackingPoint - headStartPose.position);
    }

    /// <summary>
    /// 머리 위치를 보정한 위치 기준 몸 범위(headMoveRange) 안으로 제한합니다. 축은 몸 기준(좌우·위아래·발 쪽)입니다.
    /// </summary>
    private Vector3 LimitHeadToBody(Vector3 rawLocalPosition)
    {
        if (!limitHeadToBody)
            return rawLocalPosition;

        Vector3 offset = Quaternion.Inverse(bodyFrame) * (rawLocalPosition - headRestLocal);
        Vector3 limited = new Vector3(
            Mathf.Clamp(offset.x, -headMoveRange.x, headMoveRange.x),
            Mathf.Clamp(offset.y, -headMoveRange.y, headMoveRange.y),
            Mathf.Clamp(offset.z, -headMoveRange.z, headMoveRange.z));

        if (!headLimitLogged && (limited - offset).sqrMagnitude > 0.0001f)
        {
            headLimitLogged = true;
            Debug.Log($"[XR 추적] 머리가 몸 기준 범위(좌우 {headMoveRange.x:F2}·위아래 {headMoveRange.y:F2}·앞뒤 {headMoveRange.z:F2}m)를 넘어 " +
                      "시점을 범위 끝에 두었습니다. 걸음을 옮겨도 시점은 관 안 제자리에 있습니다. (이 안내는 한 번만 표시)", this);
        }

        return headRestLocal + bodyFrame * limited;
    }

    private void ApplyHandPose(XRNode node, Transform hand, Transform wrist, HandCalibration calibration)
    {
        if (hand == null || !TryReadPose(node, out Pose devicePose))
            return;

        Quaternion parentRotation = cameraParent != null ? cameraParent.rotation : Quaternion.identity;
        Quaternion controllerWorldRotation = parentRotation * trackingAlignment * devicePose.rotation;

        if (!calibration.calibrated)
        {
            if (!calibration.restRotationCaptured)
                CaptureRestRotation(hand, calibration);
            calibration.rotationOffset = Quaternion.Inverse(controllerWorldRotation) * calibration.restRotation;
            calibration.calibrated = true;
            Debug.Log($"[XR 추적] {node} 컨트롤러 방향을 손의 기본 방향으로 맞췄습니다.", this);
        }

        // 실제 머리에 대한 실제 손 위치를 그대로 옮깁니다.
        // 손 = 머리 + (실제 손 - 실제 머리). 기본은 화면에 보이는 머리를 기준으로 해서,
        // 머리가 몸 범위나 관 벽에 막혀 멈춰도 손이 몸에서 떨어지지 않게 합니다.
        Vector3 headTracking = handsFollowHead ? trackedHeadPosition : headStartPose.position;
        Vector3 wristOffsetTracking = (devicePose.position - headTracking) * positionScale +
                                      devicePose.rotation * controllerToWristOffset;
        Vector3 wristLocal = handsFollowHead
            ? renderedHeadLocal + trackingAlignment * wristOffsetTracking
            : MapTrackingPointToCameraSpace(headStartPose.position + wristOffsetTracking);
#if UNITY_EDITOR
        wristLocal += SimulatorHandOffset(node);
#endif
        Vector3 wristWorld = cameraParent != null ? cameraParent.TransformPoint(wristLocal) : wristLocal;
        if (keepInsideCoffin)
            wristWorld = ClampInsideCoffin(wristWorld, handWallMargin);

        Quaternion rotation = applyRotation ? controllerWorldRotation * calibration.rotationOffset : hand.rotation;
        hand.rotation = rotation;

        // 손 루트(팔)를 옮겨 손목이 목표 위치에 오게 합니다. 손목을 모르면 손 루트를 바로 옮깁니다.
        Vector3 wristNow = wrist != null && wrist.IsChildOf(hand) ? wrist.position : hand.position;
        if (blockObstacles && wrist != null && HandBlockers.HasVolumes)
        {
            // 손·든 물체가 양철통에 들어가면 표면에서 멈춥니다(깊이 넣으면 통과).
            Vector3 push = HandBlockers.ComputeHandPush(wrist, node == XRNode.RightHand, wristNow, wristWorld);
            if (push != Vector3.zero)
            {
                wristWorld += push;
                if (keepInsideCoffin)
                    wristWorld = ClampInsideCoffin(wristWorld, handWallMargin);
            }
        }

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

    /// <summary>헤드셋 정면이 수평보다 위를 보는 각도(도). 위가 +, 아래가 -</summary>
    private static float HeadLookUpAngle(Quaternion rotation)
    {
        float y = Mathf.Clamp((rotation * Vector3.forward).y, -1f, 1f);
        return Mathf.Asin(y) * Mathf.Rad2Deg;
    }

    /// <summary>마지막 보정에서 누운 자세(정면 = 관 위쪽)를 적용했는지</summary>
    public bool LyingViewApplied { get; private set; }

    /// <summary>누운 자세 시선 높이(도). 90 = 정면이 관 뚜껑, 작을수록 발 쪽(양철통 쪽)으로 내려옴. step16</summary>
    public float LyingTilt { get; private set; } = LyingStartView.LidTilt;

    /// <summary>마지막 보정에서 양철통 윗면이 정면 시선보다 몇 도 아래에 있는지. 재지 못했으면 NaN. 자동 점검용</summary>
    public float TinTopBelowViewCenter { get; private set; } = float.NaN;

    /// <summary>헤드셋 추적 중인지(첫 보정이 끝났는지)</summary>
    public bool HeadCalibrated => headCalibrated;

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
#if UNITY_EDITOR
        ResetSimulatorHands();
#endif
        if (!headCalibrated)
            return;

        headLimitLogged = false;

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

#if UNITY_EDITOR
    /// <summary>
    /// Meta XR Simulator는 키보드로 헤드셋은 옮길 수 있지만 컨트롤러는 몸(또는 머리)을 따라다니기만 합니다.
    /// 그래서 시뮬레이터 런타임일 때만 컨트롤러 버튼으로 손을 옮겨 잡기·타격을 시험할 수 있게 합니다.
    /// </summary>
    private void UpdateSimulatorHandControls(float deltaTime)
    {
        if (!simulatorHandControls || !headCalibrated || deltaTime <= 0f || !IsSimulatorRuntime())
            return;

        UpdateSimulatorHand(XRNode.LeftHand, leftSimulator, deltaTime);
        UpdateSimulatorHand(XRNode.RightHand, rightSimulator, deltaTime);
    }

    private bool IsSimulatorRuntime()
    {
        if (simulatorRuntimeChecked)
            return simulatorRuntimeActive;

        string runtimeName = UnityEngine.XR.OpenXR.OpenXRRuntime.name;
        if (string.IsNullOrEmpty(runtimeName))
            return false; // 아직 런타임 이름을 모르면 다음 프레임에 다시 확인합니다.

        simulatorRuntimeChecked = true;
        simulatorRuntimeActive = !string.IsNullOrEmpty(simulatorRuntimeKeyword) &&
            runtimeName.IndexOf(simulatorRuntimeKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0;

        if (simulatorRuntimeActive)
        {
            Debug.Log($"[XR 시뮬레이터] '{runtimeName}' 런타임에서 손 조작을 켰습니다(에디터 전용). " +
                      "썸스틱 Y/H/G/J=손 앞뒤·좌우, N(B/Y)=위, B(A/X)=아래, I(썸스틱 누르기)=위로 휘두르기, B+N 같이=원위치, " +
                      "U=잡기/놓기, T=라이터 켜기", this);
        }
        else
        {
            Debug.Log($"[XR 시뮬레이터] OpenXR 런타임 '{runtimeName}' — 시뮬레이터가 아니므로 시뮬레이터 손 조작은 끕니다.", this);
        }

        return simulatorRuntimeActive;
    }

    private void UpdateSimulatorHand(XRNode node, SimulatorHandState state, float deltaTime)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid)
            return;

        device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick);
        // 자물쇠 번호판이 열려 있으면 썸스틱은 번호를 바꾸는 데 쓰므로 손을 옮기지 않습니다.
        if (CombinationLockPuzzle.SuppressSimulatorThumbstick)
            stick = Vector2.zero;
        device.TryGetFeatureValue(CommonUsages.primaryButton, out bool downButton);   // A/X
        // 자물쇠 근처이거나 번호판이 열려 있으면 A/X는 자물쇠 버튼으로 쓰므로 손 내리기에 쓰지 않습니다.
        if (CombinationLockPuzzle.SuppressSimulatorPrimaryButton)
            downButton = false;
        device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool upButton);   // B/Y
        // 자물쇠 번호판이 열려 있으면 B/Y는 ▼ 버튼으로 쓰므로 손 올리기에 쓰지 않습니다.
        if (CombinationLockPuzzle.SuppressSimulatorThumbstick)
            upButton = false;
        device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool stickClick);
        if (CombinationLockPuzzle.SuppressSimulatorThumbstick)
            stickClick = false;
        // 타이틀 메뉴가 떠 있으면 썸스틱·A/X·B/Y는 메뉴 조작에 쓰므로 손을 옮기지 않습니다.
        if (TitleMenu.BlocksHandInput)
        {
            stick = Vector2.zero;
            downButton = false;
            upButton = false;
            stickClick = false;
        }

        bool resetPressed = downButton && upButton;
        if (resetPressed)
        {
            if (!state.resetWasPressed)
            {
                state.offset = Vector3.zero;
                state.swingTime = -1f;
                Debug.Log($"[XR 시뮬레이터] {node} 손을 컨트롤러 위치로 되돌렸습니다.", this);
            }
        }
        else
        {
            const float deadZone = 0.2f;
            float side = Mathf.Abs(stick.x) > deadZone ? stick.x : 0f;
            float forward = Mathf.Abs(stick.y) > deadZone ? stick.y : 0f;
            float vertical = (upButton ? 1f : 0f) - (downButton ? 1f : 0f);
            Vector3 move = new Vector3(side, vertical, forward);
            if (move.sqrMagnitude > 0f)
            {
                state.offset += move * (simulatorMoveSpeed * deltaTime);
                state.offset = new Vector3(
                    Mathf.Clamp(state.offset.x, -simulatorMoveLimit, simulatorMoveLimit),
                    Mathf.Clamp(state.offset.y, -simulatorMoveLimit, simulatorMoveLimit),
                    Mathf.Clamp(state.offset.z, -simulatorMoveLimit, simulatorMoveLimit));
                if (!state.movedLogged)
                {
                    state.movedLogged = true;
                    Debug.Log($"[XR 시뮬레이터] {node} 손을 버튼으로 옮기는 중입니다(이 안내는 한 번만 표시).", this);
                }
            }
        }

        state.resetWasPressed = resetPressed;

        if (stickClick && !state.stickWasPressed && state.swingTime < 0f)
        {
            state.swingTime = 0f;
            Debug.Log($"[XR 시뮬레이터] {node} 위로 휘두르기 " +
                      $"({simulatorSwingHeight:F2}m, 약 {simulatorSwingHeight / Mathf.Max(0.01f, simulatorSwingUpTime):F1} m/s)", this);
        }

        state.stickWasPressed = stickClick;

        if (state.swingTime >= 0f)
        {
            state.swingTime += deltaTime;
            if (state.swingTime > simulatorSwingUpTime + simulatorSwingDownTime)
                state.swingTime = -1f;
        }
    }

    /// <summary>시뮬레이터 손 조작으로 더할 손목 이동량(카메라 부모 공간)입니다.</summary>
    private Vector3 SimulatorHandOffset(XRNode node)
    {
        if (!simulatorRuntimeActive)
            return Vector3.zero;

        SimulatorHandState state = node == XRNode.LeftHand ? leftSimulator : rightSimulator;
        Vector3 offset = state.offset;
        if (state.swingTime >= 0f)
        {
            float lift = state.swingTime < simulatorSwingUpTime
                ? state.swingTime / simulatorSwingUpTime
                : 1f - (state.swingTime - simulatorSwingUpTime) / simulatorSwingDownTime;
            offset.y += simulatorSwingHeight * Mathf.Clamp01(lift);
        }

        return bodyFrame * offset;
    }

    private void ResetSimulatorHands()
    {
        leftSimulator.offset = Vector3.zero;
        leftSimulator.swingTime = -1f;
        rightSimulator.offset = Vector3.zero;
        rightSimulator.swingTime = -1f;
        simulatorRuntimeChecked = false;
        simulatorRuntimeActive = false;
    }
#endif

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
