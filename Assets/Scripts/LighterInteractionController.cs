using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 손으로 쥐는 물체(라이터, 망치 등)를 가까운 손에 붙이고 손 표시를 전환합니다.
/// PC는 마우스 클릭, VR은 그립 입력을 씁니다. 손 리그와 씬 참조는 Inspector에서 연결해야 합니다.
/// 같은 컴포넌트를 여러 물체에 붙일 수 있으며, 한 손에는 물체 하나만 쥡니다.
/// 이름은 라이터에서 시작해 그대로 두었습니다(필드 이름을 바꾸면 씬 연결이 끊어집니다).
/// </summary>
[DefaultExecutionOrder(34000)]
public sealed class LighterInteractionController : MonoBehaviour
{
    [Serializable]
    private sealed class HandBinding
    {
        [SerializeField] private Transform motionAnchor;
        [SerializeField] private Renderer[] handRenderers = Array.Empty<Renderer>();
        [SerializeField] private LighterGripPoseController gripPose;
        [SerializeField] private Vector3 lighterLocalPosition;
        [SerializeField] private Vector3 lighterLocalEulerAngles;
        [SerializeField, Range(-0.05f, 0.1f)] private float coffinUpGripOffset = 0.04f;

        internal Transform MotionAnchor => motionAnchor;
        internal Renderer[] HandRenderers => handRenderers;
        internal LighterGripPoseController GripPose => gripPose;
        internal Vector3 LighterLocalPosition => lighterLocalPosition;
        internal Quaternion LighterLocalRotation => Quaternion.Euler(lighterLocalEulerAngles);
        internal float CoffinUpGripOffset => coffinUpGripOffset;
    }

    [Header("손 연결")]
    [SerializeField] private HandBinding leftHand = new HandBinding();
    [SerializeField] private HandBinding rightHand = new HandBinding();
    [SerializeField, Min(0.01f)] private float grabDistance = 0.05f;
    [SerializeField, Min(0f)] private float palmInteractionRadius = 0.025f;
    [SerializeField, Min(0f)] private float fingerInteractionRadius = 0.01f;
    [SerializeField] private Key releaseKey = Key.F;

    [Header("파지 방향")]
    [SerializeField] private bool alignLongAxisToCoffinUp = true;
    [SerializeField] private Vector3 lighterLongitudinalLocalAxis = Vector3.up;
    [Tooltip("켜면 쥘 때 긴 축을 중심으로 돌려, 아래 '앞면 축'이 시선 정면(시선이 긴 축과 거의 나란하면 관의 발 쪽)을 보게 합니다. 망치 머리의 때리는 면을 앞으로 향하게 할 때 씁니다.")]
    [SerializeField] private bool alignFaceToView;
    [Tooltip("물체의 앞면 방향(로컬). 망치는 때리는 면 쪽 축입니다.")]
    [SerializeField] private Vector3 faceLocalAxis = Vector3.right;
    [Tooltip("켜면 위 두 정렬 대신, 쥘 때 긴 축(손잡이→머리)을 수평으로 눕혀 시선 앞쪽(관 길이 방향)을 향하게 하고 앞면 축은 관 위쪽(뚜껑)을 보게 합니다. 망치를 수평으로 들고 때리는 면이 뚜껑을 향하게 할 때 씁니다.")]
    [SerializeField] private bool holdLevelFaceUp;
    [Tooltip("수평으로 쥘 때 머리(때리는 면)를 어느 쪽에 둘지 정합니다. 켜면 머리가 시점 쪽(눈앞)에 오고 손잡이가 앞으로 뻗습니다. 끄면 머리가 시선 앞쪽 멀리 갑니다.")]
    [SerializeField] private bool levelHeadTowardViewer = true;

    [Header("PC 파지 높이 보정")]
    [SerializeField, Min(0f)] private float pcHeldLift = 0.08f;
    [SerializeField, Min(0.01f)] private float pcHeldLiftTravel = 0.18f;
    [SerializeField, Min(0f)] private float pcHeldCeilingClearance = 0.075f;

    /// <summary>VR 그립 버튼으로 라이터를 잡는 방식입니다.</summary>
    private enum VrGrabMode
    {
        /// <summary>그립을 한 번 누르면 잡고, 다시 누르면 놓습니다. 오래 들고 있어도 손이 편합니다.</summary>
        Toggle,
        /// <summary>그립을 누르고 있는 동안만 잡습니다.</summary>
        Hold
    }

    [Header("VR 잡기 입력")]
    [SerializeField] private InputActionReference leftGrabAction;
    [SerializeField] private InputActionReference rightGrabAction;
    [Tooltip("Toggle: 그립 한 번 = 잡기, 다시 한 번 = 놓기 (기본). Hold: 누르고 있는 동안만 잡기.")]
    [SerializeField] private VrGrabMode vrGrabMode = VrGrabMode.Toggle;
    [Tooltip("그립 값이 이 값 이상이면 '눌림'으로 봅니다.")]
    [SerializeField, Range(0.05f, 1f)] private float grabPressThreshold = 0.5f;
    [Tooltip("그립 값이 이 값 이하로 내려가면 '뗌'으로 봅니다. 눌림 기준보다 작아야 떨림이 생기지 않습니다.")]
    [SerializeField, Range(0f, 0.95f)] private float grabReleaseThreshold = 0.2f;

    private bool leftGripPressed;
    private bool rightGripPressed;

    [Header("진단 로그")]
    [Tooltip("끄면 파지·해제 상세 진단 로그를 남기지 않습니다. 라이터 외의 물체(망치 등)는 꺼 두는 것을 권장합니다.")]
    [SerializeField] private bool logDiagnostics = true;

    [Header("라이터 물리")]
    [SerializeField] private Rigidbody lighterBody;
    [SerializeField] private Collider[] lighterColliders = Array.Empty<Collider>();
    [SerializeField] private BoxCollider coffinInterior;

    private HandBinding holdingHand;
    internal bool IsHeld => holdingHand != null;
    internal bool IsHeldByLeftHand => holdingHand != null && holdingHand == leftHand;
    internal bool IsHeldByRightHand => holdingHand != null && holdingHand == rightHand;
    /// <summary>지금 쥐고 있는 손목(없으면 null).</summary>
    internal Transform HoldingAnchor => holdingHand != null ? holdingHand.MotionAnchor : null;
    internal BoxCollider CoffinInterior => coffinInterior;
    internal Vector3 LongitudinalLocalAxis => lighterLongitudinalLocalAxis;
    internal Vector3 FaceLocalAxis => faceLocalAxis;

    // 쥔 물체에 덧붙이는 추가 자세(손목 기준 회전 + 이동). PC에서 망치 휘두르기 연출이 씁니다.
    private bool heldPoseOverrideActive;
    private Quaternion heldPoseOverrideRotation = Quaternion.identity;
    private Vector3 heldPoseOverrideOffset;

    /// <summary>
    /// 쥔 자세 위에 손목을 축으로 한 회전과 이동을 덧붙입니다(월드 기준). 관 밖으로 나가지 않게 경계 보정도 함께 합니다.
    /// </summary>
    internal void SetHeldPoseOverride(Quaternion worldRotation, Vector3 worldOffset)
    {
        heldPoseOverrideActive = true;
        heldPoseOverrideRotation = worldRotation;
        heldPoseOverrideOffset = worldOffset;
    }

    /// <summary>
    /// 쥔 손을 따라가는 기본 자세(추가 자세를 더하기 전)입니다. 다른 컴포넌트가 원하는 자세와의 차이를
    /// SetHeldPoseOverride로 넘길 때 씁니다(예: VR 망치를 손에 맞춰 쥐기).
    /// </summary>
    internal bool TryGetHeldBasePose(out Vector3 position, out Quaternion rotation)
    {
        Transform anchor = holdingHand != null ? holdingHand.MotionAnchor : null;
        if (anchor == null)
        {
            position = transform.position;
            rotation = transform.rotation;
            return false;
        }

        position = anchor.TransformPoint(holdingHandLocalPosition) + heldLiftWorld;
        rotation = anchor.rotation * holdingHandLocalRotation;
        return true;
    }

    internal void ClearHeldPoseOverride()
    {
        heldPoseOverrideActive = false;
        heldPoseOverrideRotation = Quaternion.identity;
        heldPoseOverrideOffset = Vector3.zero;
    }
    /// <summary>true면 새로 잡을 수 없습니다(시작 화면·눈 뜨기 연출 중). 이미 들고 있으면 놓기는 됩니다.</summary>
    internal bool GrabLocked { get; set; }
    internal event Action Released;
    /// <summary>손에 쥔 직후 호출됩니다.</summary>
    internal event Action Grabbed;

    // 한 손에는 물체 하나만 쥡니다. 손목별로 지금 쥔 물체와 마지막으로 바뀐 프레임을 기록해
    // 같은 입력 한 번에 '놓기'와 '다른 물체 잡기'가 함께 일어나지 않게 합니다.
    private static readonly List<LighterInteractionController> Instances = new List<LighterInteractionController>();
    private static readonly Dictionary<Transform, LighterInteractionController> HandOwners =
        new Dictionary<Transform, LighterInteractionController>();
    private static readonly Dictionary<Transform, int> HandChangedFrames = new Dictionary<Transform, int>();
    private Transform originalParent;
    private bool originalIsKinematic;
    private bool originalUseGravity;
    private bool originalDetectCollisions;
    private CollisionDetectionMode originalCollisionMode;
    private RigidbodyInterpolation originalInterpolation;
    private bool[] heldRenderStates;
    private bool heldObjectBoundaryManagedByPc;
    private float grabWristHeightInCoffin;
    private Vector3 heldLiftWorld;
    private bool hasLoggedHeldBoundaryCorrection;
    private bool hasLoggedFreeBoundaryCorrection;
    private Vector3 holdingHandLocalPosition;
    private Quaternion holdingHandLocalRotation = Quaternion.identity;
    private Vector3 holdingGripCenterOffsetLocal;
    private Vector3 holdingGripCenterScale = Vector3.one;
    private HandBinding pendingHandVisibilityRestore;
    private bool[] pendingHandVisibilityRestoreStates;
    private int releaseDiagnosticFixedSteps;
    private string releaseDiagnosticSource;
    private Transform releaseDiagnosticHandAnchor;
    private Vector3 previousReleaseRootPosition;
    private Vector3 previousReleaseBodyPosition;
#if UNITY_EDITOR
    private const int MaxHeldPoseDiagnosticLogs = 16;
    private const float HeldPoseDiagnosticDistance = 0.005f;
    private const float HeldPoseDiagnosticCenterError = 0.015f;
    private const float HeldPoseDiagnosticRotation = 2f;
    private const float HeldPoseDiagnosticInterval = 0.25f;
    private const int MaxGrabTransitionDiagnosticFrames = 3;
    private int heldPoseDiagnosticLogCount;
    private bool heldPoseDiagnosticInitialized;
    private float lastHeldPoseDiagnosticTime = float.NegativeInfinity;
    private Vector3 previousHeldAnchorPosition;
    private Vector3 previousHeldRootPosition;
    private Vector3 previousHeldColliderCenter;
    private Quaternion previousHeldRootRotation;
    private int grabTransitionDiagnosticFramesRemaining;
    private bool grabTransitionDiagnosticInitialized;
    private Vector3 previousGrabTraceAnchorPosition;
    private Vector3 previousGrabTraceRootPosition;
    private Vector3 previousGrabTraceColliderCenter;
    private Quaternion previousGrabTraceRootRotation;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedHandState()
    {
        // 도메인 리로드를 끈 Play 모드에서도 이전 실행의 손 기록이 남지 않게 합니다.
        Instances.Clear();
        HandOwners.Clear();
        HandChangedFrames.Clear();
    }

    private void OnEnable()
    {
        if (!Instances.Contains(this))
            Instances.Add(this);
        Subscribe(leftGrabAction, OnLeftGrabPerformed, OnLeftGrabCanceled);
        Subscribe(rightGrabAction, OnRightGrabPerformed, OnRightGrabCanceled);
    }

    private void Awake()
    {
        if (lighterBody == null)
            lighterBody = GetComponent<Rigidbody>();

        if (lighterColliders == null || lighterColliders.Length == 0)
            lighterColliders = GetComponentsInChildren<Collider>(true);

        if (lighterBody == null)
            Debug.LogWarning("라이터 상호작용에 Rigidbody가 필요합니다.", this);
    }

    private void Update()
    {
        if (!Application.isFocused)
            return;

        if (Keyboard.current != null && Keyboard.current[releaseKey].wasPressedThisFrame)
        {
            ReleaseLighter("키보드 F");
            return;
        }

        // 자물쇠 번호판이 열려 있으면 PC 클릭은 번호판 화살표를 누르는 데 씁니다.
        if (Mouse.current == null || CombinationLockPuzzle.CapturesPcPointer)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
            HandleHandClick(leftHand, "왼쪽");

        if (Mouse.current.rightButton.wasPressedThisFrame)
            HandleHandClick(rightHand, "오른쪽");
    }

    private void FixedUpdate()
    {
        if (holdingHand == null && lighterBody != null && coffinInterior != null)
        {
            Vector3 rootBeforeBoundary = transform.position;
            Vector3 bodyBeforeBoundary = lighterBody.position;
            KeepLighterInsideCoffin();
            if (releaseDiagnosticFixedSteps > 0 && logDiagnostics)
            {
                Debug.Log($"[라이터 해제 경계 추적] 원인={releaseDiagnosticSource}, " +
                    $"단계={3 - releaseDiagnosticFixedSteps}, 프레임={Time.frameCount}, " +
                    $"루트보정={(transform.position - rootBeforeBoundary):F4}, " +
                    $"Rigidbody보정={(lighterBody.position - bodyBeforeBoundary):F4}", this);
            }
        }

        if (releaseDiagnosticFixedSteps <= 0)
            return;

        if (!logDiagnostics)
        {
            releaseDiagnosticFixedSteps = 0;
            return;
        }

        string stage = $"해제 후 물리 단계 {3 - releaseDiagnosticFixedSteps} ({releaseDiagnosticSource})";
        LogReleasePoseDiagnostic(stage, releaseDiagnosticHandAnchor);
        LogLighterPoseDiagnostic(stage, releaseDiagnosticHandAnchor);
        LogCameraRelativeLighterDiagnostic(stage, releaseDiagnosticHandAnchor);
        if (lighterBody != null)
        {
            Debug.Log($"[라이터 해제 추적] 단계={stage}, 루트 변화={(transform.position - previousReleaseRootPosition):F3}, " +
                $"Rigidbody 변화={(lighterBody.position - previousReleaseBodyPosition):F3}, " +
                $"속도={lighterBody.linearVelocity:F3}, 각속도={lighterBody.angularVelocity:F3}", this);
            previousReleaseRootPosition = transform.position;
            previousReleaseBodyPosition = lighterBody.position;
        }

        releaseDiagnosticFixedSteps--;
    }

    private void LateUpdate()
    {
        ProcessQueuedVrGrabs();

        if (holdingHand != null && holdingHand.MotionAnchor != null)
        {
            ApplyHeldLighterPose();

            // PC에서는 보통 손 이동 쪽이 경계를 맡지만, 휘두르기 같은 추가 자세는 여기서 직접 막습니다.
            if (coffinInterior != null && (!heldObjectBoundaryManagedByPc || heldPoseOverrideActive))
            {
                if (heldPoseOverrideActive)
                    Physics.SyncTransforms();
                KeepLighterInsideCoffin();
            }

            SyncHeldRigidbodyToTransform();

#if UNITY_EDITOR
            if (grabTransitionDiagnosticFramesRemaining > 0)
            {
                LogGrabTransitionDiagnostic("파지 직후 LateUpdate", holdingHand);
                grabTransitionDiagnosticFramesRemaining--;
            }

            LogHeldPoseAnomaly(holdingHand.MotionAnchor);
#endif
        }

        RestoreHandAfterRebaseIfReady();
    }

#if UNITY_EDITOR
    private void ResetHeldPoseDiagnostics(Transform anchor)
    {
        heldPoseDiagnosticLogCount = 0;
        lastHeldPoseDiagnosticTime = float.NegativeInfinity;
        heldPoseDiagnosticInitialized = anchor != null;
        if (!heldPoseDiagnosticInitialized)
            return;

        previousHeldAnchorPosition = anchor.position;
        previousHeldRootPosition = transform.position;
        Collider gripCollider = GetGripCollider();
        previousHeldColliderCenter = gripCollider != null
            ? GetColliderCenterWorld(gripCollider)
            : transform.position;
        previousHeldRootRotation = transform.rotation;
    }

    private void LogHeldPoseAnomaly(Transform anchor)
    {
        if (!logDiagnostics || anchor == null || heldPoseDiagnosticLogCount >= MaxHeldPoseDiagnosticLogs)
            return;

        Collider gripCollider = GetGripCollider();
        Vector3 colliderCenter = gripCollider != null
            ? GetColliderCenterWorld(gripCollider)
            : transform.position;
        Vector3 targetCenter = GetHeldGripCenter(holdingHand, anchor);

        if (!heldPoseDiagnosticInitialized)
        {
            ResetHeldPoseDiagnostics(anchor);
            return;
        }

        Vector3 anchorDelta = anchor.position - previousHeldAnchorPosition;
        Vector3 rootDelta = transform.position - previousHeldRootPosition;
        Vector3 centerDelta = colliderCenter - previousHeldColliderCenter;
        Vector3 rootDeltaRelativeToAnchor = rootDelta - anchorDelta;
        Vector3 centerError = colliderCenter - targetCenter;
        float rotationDelta = Quaternion.Angle(previousHeldRootRotation, transform.rotation);

        bool poseChangedEnough = anchorDelta.magnitude >= HeldPoseDiagnosticDistance ||
            rootDelta.magnitude >= HeldPoseDiagnosticDistance ||
            centerDelta.magnitude >= HeldPoseDiagnosticDistance ||
            rootDeltaRelativeToAnchor.magnitude >= HeldPoseDiagnosticDistance ||
            centerError.magnitude >= HeldPoseDiagnosticCenterError ||
            rotationDelta >= HeldPoseDiagnosticRotation;

        if (!poseChangedEnough)
        {
            UpdateHeldPoseDiagnosticBaseline(anchor, colliderCenter);
            return;
        }

        if (Time.unscaledTime - lastHeldPoseDiagnosticTime < HeldPoseDiagnosticInterval)
            return;

        Vector3 bodyPosition = lighterBody != null ? lighterBody.position : transform.position;
        Vector3 bodyVelocity = lighterBody != null ? lighterBody.linearVelocity : Vector3.zero;
        Camera viewCamera = Camera.main;
        Vector3 cameraPosition = viewCamera != null ? viewCamera.transform.position : Vector3.positiveInfinity;
        Quaternion cameraRotation = viewCamera != null ? viewCamera.transform.rotation : Quaternion.identity;
        Vector3 cameraRelativeLighter = viewCamera != null
            ? viewCamera.transform.InverseTransformPoint(colliderCenter)
            : Vector3.positiveInfinity;
        Vector2 mouseDelta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        Debug.Log($"[라이터 파지 프레임 추적] 손={(holdingHand == leftHand ? "왼손" : "오른손")}, " +
            $"경계등록={heldObjectBoundaryManagedByPc}, 앵커={anchor.position:F3}, 앵커변화={anchorDelta:F3}, " +
            $"루트={transform.position:F3}, 루트변화={rootDelta:F3}, 앵커기준루트변화={rootDeltaRelativeToAnchor:F3}, " +
            $"Collider중심={colliderCenter:F3}, 중심변화={centerDelta:F3}, 목표중심={targetCenter:F3}, 중심오차={centerError:F3}, " +
            $"회전변화={rotationDelta:F1}도, 루트회전={transform.eulerAngles:F1}, 로컬스케일={transform.localScale:F3}, " +
            $"월드스케일={transform.lossyScale:F3}, Rigidbody={bodyPosition:F3}, 속도={bodyVelocity:F3}, " +
            $"시점={cameraPosition:F3}, 시점회전={cameraRotation.eulerAngles:F1}, " +
            $"시점기준Collider={cameraRelativeLighter:F3}, 마우스이동={mouseDelta:F2}, " +
            $"부모={(transform.parent != null ? transform.parent.name : "<루트>")}", this);
        heldPoseDiagnosticLogCount++;
        lastHeldPoseDiagnosticTime = Time.unscaledTime;
        UpdateHeldPoseDiagnosticBaseline(anchor, colliderCenter);

    }

    private void UpdateHeldPoseDiagnosticBaseline(Transform anchor, Vector3 colliderCenter)
    {
        previousHeldAnchorPosition = anchor.position;
        previousHeldRootPosition = transform.position;
        previousHeldColliderCenter = colliderCenter;
        previousHeldRootRotation = transform.rotation;
    }
#endif

    private void ApplyHeldLighterPose()
    {
        Transform anchor = holdingHand.MotionAnchor;
        if (anchor == null)
            return;

        // 파지 순간의 실제 월드 포즈를 손목 로컬 공간에 보관해 첫 프레임 이동을 막습니다.
        Vector3 targetPosition = anchor.TransformPoint(holdingHandLocalPosition);
        Quaternion targetRotation = anchor.rotation * holdingHandLocalRotation;
        transform.SetPositionAndRotation(targetPosition, targetRotation);

        heldLiftWorld = CalculatePcHeldLift(anchor);
        if (heldLiftWorld.sqrMagnitude > 0f)
            transform.position = targetPosition + heldLiftWorld;

        if (heldPoseOverrideActive)
        {
            Vector3 pivot = anchor.position;
            transform.SetPositionAndRotation(
                pivot + heldPoseOverrideRotation * (transform.position - pivot) + heldPoseOverrideOffset,
                heldPoseOverrideRotation * transform.rotation);
        }

        SyncHeldRigidbodyToTransform();
        if (heldObjectBoundaryManagedByPc)
            PcSimulatorHandControls.SetHeldObjectLift(anchor, heldLiftWorld);
    }

    private Vector3 CalculatePcHeldLift(Transform anchor)
    {
#if UNITY_EDITOR
        if (!heldObjectBoundaryManagedByPc || coffinInterior == null ||
            pcHeldLift <= 0f || PcSimulatorHandControls.IsPhysicalXRDeviceActive())
            return Vector3.zero;

        Transform area = coffinInterior.transform;
        float wristHeight = area.InverseTransformPoint(anchor.position).y;
        float travel = Mathf.InverseLerp(0f, pcHeldLiftTravel, wristHeight - grabWristHeightInCoffin);
        float requestedLift = Mathf.SmoothStep(0f, pcHeldLift, travel);
        if (requestedLift <= 0f)
            return Vector3.zero;

        float highestPoint = float.NegativeInfinity;
        foreach (Collider lighterCollider in lighterColliders)
        {
            if (lighterCollider == null || !lighterCollider.enabled || !lighterCollider.gameObject.activeInHierarchy)
                continue;

            // 현재 목표 포즈에서 박스의 실제 꼭짓점을 사용해 이전 물리 프레임의 bounds에 의존하지 않습니다.
            if (!(lighterCollider is BoxCollider box))
                return Vector3.zero;

            Vector3 halfSize = box.size * 0.5f;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = box.center + new Vector3(
                    (corner & 1) == 0 ? -halfSize.x : halfSize.x,
                    (corner & 2) == 0 ? -halfSize.y : halfSize.y,
                    (corner & 4) == 0 ? -halfSize.z : halfSize.z);
                highestPoint = Mathf.Max(highestPoint, area.InverseTransformPoint(box.transform.TransformPoint(point)).y);
            }
        }

        if (float.IsNegativeInfinity(highestPoint))
            return Vector3.zero;

        float ceiling = coffinInterior.center.y + coffinInterior.size.y * 0.5f - pcHeldCeilingClearance;
        float lift = Mathf.Clamp(ceiling - highestPoint, 0f, requestedLift);
        return area.TransformVector(Vector3.up * lift);
#else
        return Vector3.zero;
#endif
    }

    private void SyncHeldRigidbodyToTransform()
    {
        if (lighterBody != null)
        {
            // Transform과 Kinematic Rigidbody를 같은 포즈로 유지해 화면·물리 좌표의 분리를 막습니다.
            lighterBody.position = transform.position;
            lighterBody.rotation = transform.rotation;
        }
    }

    private Vector3 GetHeldGripCenter(HandBinding hand, Transform anchor)
    {
        Vector3 rootPosition = anchor.TransformPoint(holdingHandLocalPosition);
        Quaternion rootRotation = anchor.rotation * holdingHandLocalRotation;
        return rootPosition + rootRotation * Vector3.Scale(holdingGripCenterOffsetLocal, holdingGripCenterScale) + heldLiftWorld;
    }

    private Vector3 GetTargetGripCenter(HandBinding hand, Transform anchor)
    {
        Vector3 baseCenter = anchor.TransformPoint(hand.LighterLocalPosition);
        Vector3 coffinUp = coffinInterior != null ? coffinInterior.transform.up : Vector3.up;
        return baseCenter + coffinUp * hand.CoffinUpGripOffset;
    }

    private static Vector3 GetColliderCenterWorld(Collider collider)
    {
        if (collider is BoxCollider boxCollider)
            return boxCollider.transform.TransformPoint(boxCollider.center);

        if (collider is SphereCollider sphereCollider)
            return sphereCollider.transform.TransformPoint(sphereCollider.center);

        if (collider is CapsuleCollider capsuleCollider)
            return capsuleCollider.transform.TransformPoint(capsuleCollider.center);

        if (collider is CharacterController characterController)
            return characterController.transform.TransformPoint(characterController.center);

        if (collider is MeshCollider meshCollider && meshCollider.sharedMesh != null)
            return meshCollider.transform.TransformPoint(meshCollider.sharedMesh.bounds.center);

        // 지원하지 않는 Collider는 물리 갱신 전 bounds가 오래될 수 있어 루트 원점을 사용합니다.
        return collider.transform.position;
    }

    private Collider GetGripCollider()
    {
        if (lighterColliders == null)
            return null;

        foreach (Collider lighterCollider in lighterColliders)
        {
            if (lighterCollider != null && lighterCollider.enabled &&
                lighterCollider.gameObject.activeInHierarchy && lighterCollider.transform == transform)
                return lighterCollider;
        }

        foreach (Collider lighterCollider in lighterColliders)
        {
            if (lighterCollider != null && lighterCollider.enabled && lighterCollider.gameObject.activeInHierarchy)
                return lighterCollider;
        }

        return null;
    }

    private void HandleHandClick(HandBinding hand, string handName)
    {
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (logDiagnostics)
                Debug.Log($"[{name} 진단] {handName} 클릭 무시: Game 뷰 커서가 잠기지 않았습니다.", this);
            return;
        }

        if (GrabLocked && holdingHand != hand)
        {
            if (logDiagnostics)
                Debug.Log($"[{name} 진단] {handName} 클릭 무시: 지금은 잡을 수 없는 상태입니다(게임 흐름 잠금).", this);
            return;
        }

        if (holdingHand == hand)
        {
            Debug.Log($"[{name} 진단] {handName} 클릭: 들고 있는 {name}을(를) 놓습니다.", this);
            ReleaseLighter($"{handName} 마우스 클릭");
            return;
        }

        if (holdingHand != null || hand == null || hand.MotionAnchor == null)
        {
            if (logDiagnostics)
                Debug.Log($"[{name} 진단] {handName} 클릭 거부: 다른 손이 들고 있거나 손목 참조가 없습니다.", this);
            return;
        }

        float surfaceGap = GetHandToLighterSurfaceGap(hand);
        bool inRange = surfaceGap <= grabDistance;
        if (logDiagnostics || inRange)
            Debug.Log($"[{name} 진단] {handName} 클릭: 손 표면 간격={surfaceGap:F3}m, 허용={grabDistance:F3}m, 판정={(inRange ? "획득" : "범위 밖")}", this);
        if (!inRange || !CanClaimHand(hand, surfaceGap, handName))
            return;

        GrabWithHand(hand);
    }

    private void TryGrabWithHand(HandBinding hand)
    {
        if (GrabLocked)
            return;

        if (holdingHand == hand || holdingHand != null || hand == null || hand.MotionAnchor == null)
            return;

        float surfaceGap = GetHandToLighterSurfaceGap(hand);
        string handName = hand == leftHand ? "왼쪽" : "오른쪽";
        if (surfaceGap > grabDistance)
        {
            // VR 그립이 닿지 않았을 때도 얼마나 떨어져 있는지 알려 줍니다(시뮬레이터·실기기 테스트에서 손을 어디로 옮길지 판단용).
            if (logDiagnostics)
                Debug.Log($"[{name} 진단] {handName} 그립: 손 표면 간격={surfaceGap:F3}m, 허용={grabDistance:F3}m, 판정=범위 밖, " +
                          $"손목={hand.MotionAnchor.position:F2}, 물체={transform.position:F2}", this);
            return;
        }

        if (CanClaimHand(hand, surfaceGap, handName))
            GrabWithHand(hand);
    }

    /// <summary>
    /// 이 손으로 이 물체를 잡아도 되는지 확인합니다.
    /// 다른 물체를 쥔 손, 이번 프레임에 막 물체를 놓은 손은 잡지 않고,
    /// 손이 여러 물체에 동시에 닿아 있으면 더 가까운 물체에 양보합니다.
    /// </summary>
    private bool CanClaimHand(HandBinding hand, float surfaceGap, string handName)
    {
        Transform wrist = hand != null ? hand.MotionAnchor : null;
        if (wrist == null)
            return false;

        if (HandOwners.TryGetValue(wrist, out LighterInteractionController owner) && owner != null && owner != this)
        {
            Debug.Log($"[{name} 진단] {handName} 손은 이미 {owner.name}을(를) 쥐고 있어 잡지 않습니다.", this);
            return false;
        }

        if (HandChangedFrames.TryGetValue(wrist, out int changedFrame) && changedFrame == Time.frameCount)
            return false;

        foreach (LighterInteractionController other in Instances)
        {
            if (other == null || other == this || !other.isActiveAndEnabled || other.IsHeld || other.GrabLocked)
                continue;

            HandBinding otherHand = other.FindBindingForWrist(wrist);
            if (otherHand == null)
                continue;

            float otherGap = other.GetHandToLighterSurfaceGap(otherHand);
            if (otherGap <= other.grabDistance && otherGap < surfaceGap)
                return false;
        }

        return true;
    }

    private HandBinding FindBindingForWrist(Transform wrist)
    {
        if (leftHand != null && leftHand.MotionAnchor == wrist)
            return leftHand;
        if (rightHand != null && rightHand.MotionAnchor == wrist)
            return rightHand;
        return null;
    }

    private float GetHandToLighterSurfaceGap(HandBinding hand)
    {
        if (hand == null || hand.MotionAnchor == null || lighterColliders == null)
            return float.PositiveInfinity;

        Transform wrist = hand.MotionAnchor;
        string sideSuffix = wrist.name.EndsWith("_R", StringComparison.Ordinal) ? "_R" : "_L";
        List<HandSegment> segments = new List<HandSegment>(13);

        Transform indexBase = FindDescendant(wrist, "IndexA" + sideSuffix);
        Transform pinkyBase = FindDescendant(wrist, "PinkyA" + sideSuffix);
        if (indexBase != null && pinkyBase != null)
            segments.Add(new HandSegment(indexBase, pinkyBase, palmInteractionRadius));

        AddFingerSegments(segments, wrist, sideSuffix, "Index", fingerInteractionRadius);
        AddFingerSegments(segments, wrist, sideSuffix, "Middle", fingerInteractionRadius);
        AddFingerSegments(segments, wrist, sideSuffix, "Ring", fingerInteractionRadius);
        AddFingerSegments(segments, wrist, sideSuffix, "Pinky", fingerInteractionRadius);
        AddFingerSegments(segments, wrist, sideSuffix, "Thumb", fingerInteractionRadius);

        float minimumGap = float.PositiveInfinity;
        foreach (Collider lighterCollider in lighterColliders)
        {
            if (lighterCollider == null || !lighterCollider.enabled || !lighterCollider.gameObject.activeInHierarchy)
                continue;

            if (segments.Count == 0)
            {
                minimumGap = Mathf.Min(minimumGap,
                    Vector3.Distance(wrist.position, lighterCollider.ClosestPoint(wrist.position)));
                continue;
            }

            foreach (HandSegment segment in segments)
            {
                // 본 사이를 나누어 검사해 손가락 중간이 라이터 Collider에 닿는 경우도 놓치지 않습니다.
                const int sampleCount = 4;
                for (int sample = 0; sample <= sampleCount; sample++)
                {
                    Vector3 center = Vector3.Lerp(segment.start.position, segment.end.position,
                        sample / (float)sampleCount);
                    float gap = Vector3.Distance(center, lighterCollider.ClosestPoint(center)) - segment.radius;
                    minimumGap = Mathf.Min(minimumGap, Mathf.Max(0f, gap));
                }
            }
        }

        return minimumGap;
    }

    private static void AddFingerSegments(List<HandSegment> segments, Transform wrist,
        string sideSuffix, string fingerName, float radius)
    {
        Transform segmentA = FindDescendant(wrist, fingerName + "A" + sideSuffix);
        Transform segmentB = FindDescendant(wrist, fingerName + "B" + sideSuffix);
        Transform segmentC = FindDescendant(wrist, fingerName + "C" + sideSuffix);
        Transform fingertip = FindDescendant(wrist, fingerName + "C" + sideSuffix + "_end");

        if (segmentA != null && segmentB != null)
            segments.Add(new HandSegment(segmentA, segmentB, radius));
        if (segmentB != null && segmentC != null)
            segments.Add(new HandSegment(segmentB, segmentC, radius));
        if (segmentC != null && fingertip != null)
            segments.Add(new HandSegment(segmentC, fingertip, radius));
    }

    private static Transform FindDescendant(Transform root, string targetName)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName)
                return child;

            Transform found = FindDescendant(child, targetName);
            if (found != null)
                return found;
        }

        return null;
    }

    private struct HandSegment
    {
        internal readonly Transform start;
        internal readonly Transform end;
        internal readonly float radius;

        internal HandSegment(Transform start, Transform end, float radius)
        {
            this.start = start;
            this.end = end;
            this.radius = radius;
        }
    }

    private void Subscribe(InputActionReference actionReference,
        Action<InputAction.CallbackContext> performed,
        Action<InputAction.CallbackContext> canceled)
    {
        if (actionReference == null || actionReference.action == null)
            return;

        actionReference.action.performed += performed;
        actionReference.action.canceled += canceled;
    }

    private void Unsubscribe(InputActionReference actionReference,
        Action<InputAction.CallbackContext> performed,
        Action<InputAction.CallbackContext> canceled)
    {
        if (actionReference == null || actionReference.action == null)
            return;

        actionReference.action.performed -= performed;
        actionReference.action.canceled -= canceled;
    }

    private void OnLeftGrabPerformed(InputAction.CallbackContext context)
    {
        HandleGrabValue(leftHand, context.ReadValue<float>(), ref leftGripPressed, "XR 왼손 그립");
    }

    private void OnRightGrabPerformed(InputAction.CallbackContext context)
    {
        HandleGrabValue(rightHand, context.ReadValue<float>(), ref rightGripPressed, "XR 오른손 그립");
    }

    // VR 그립 입력은 프레임 앞쪽(입력 처리 단계)에서 들어옵니다. 그 시점의 손목은 VirtualGrasp가 추적 원본 위치로
    // 옮겨 둔 상태라 관 안 손 위치와 다릅니다. 그래서 잡기 판정은 ControllerHandPoseBridge(32000)가 손을 관 안
    // 위치로 옮긴 뒤인 이 컴포넌트의 LateUpdate(34000)에서 합니다.
    private bool leftVrGrabQueued;
    private bool rightVrGrabQueued;

    private void QueueVrGrab(HandBinding hand)
    {
        if (hand == leftHand)
            leftVrGrabQueued = true;
        else if (hand == rightHand)
            rightVrGrabQueued = true;
    }

    private void ProcessQueuedVrGrabs()
    {
        if (leftVrGrabQueued)
        {
            leftVrGrabQueued = false;
            TryGrabWithHand(leftHand);
        }

        if (rightVrGrabQueued)
        {
            rightVrGrabQueued = false;
            TryGrabWithHand(rightHand);
        }
    }

    // 그립 값이 0까지 내려가지 않아도 눌림/뗌을 구분하도록 두 기준을 따로 둡니다.
    private void HandleGrabValue(HandBinding hand, float value, ref bool gripPressed, string source)
    {
        float releaseLevel = Mathf.Min(grabReleaseThreshold, grabPressThreshold - 0.05f);

        if (vrGrabMode == VrGrabMode.Hold)
        {
            if (value >= grabPressThreshold)
                QueueVrGrab(hand);
            else if (value <= releaseLevel && holdingHand == hand)
                ReleaseLighter(source + " 뗌");
            return;
        }

        // Toggle: 눌리는 순간에만 한 번 반응하고, 손을 뗐다가 다시 눌러야 다음 동작을 합니다.
        if (!gripPressed && value >= grabPressThreshold)
        {
            gripPressed = true;
            if (holdingHand == hand)
                ReleaseLighter(source + " 다시 누름");
            else
                QueueVrGrab(hand);
        }
        else if (gripPressed && value <= releaseLevel)
        {
            gripPressed = false;
        }
    }

    private void OnLeftGrabCanceled(InputAction.CallbackContext context)
    {
        leftGripPressed = false;
        if (vrGrabMode == VrGrabMode.Hold && holdingHand == leftHand)
            ReleaseLighter("XR 왼손 그립 취소");
    }

    private void OnRightGrabCanceled(InputAction.CallbackContext context)
    {
        rightGripPressed = false;
        if (vrGrabMode == VrGrabMode.Hold && holdingHand == rightHand)
            ReleaseLighter("XR 오른손 그립 취소");
    }

    private void GrabWithHand(HandBinding hand)
    {
        if (lighterBody == null)
            return;

        RestorePendingHandVisibility();

#if UNITY_EDITOR
        LogGrabTransitionDiagnostic("파지 입력 전", hand);
#endif

        Collider gripCollider = GetGripCollider();
        Vector3 currentGripCenter = gripCollider != null
            ? GetColliderCenterWorld(gripCollider)
            : transform.position;

        if (holdLevelFaceUp)
        {
            AlignLevelFaceUp(gripCollider, currentGripCenter);
        }
        else
        {
            AlignLighterLongAxisToCoffinUp(gripCollider, currentGripCenter);
            AlignFaceToView(gripCollider, currentGripCenter);
        }

        holdingHandLocalPosition = hand.MotionAnchor.InverseTransformPoint(transform.position);
        holdingHandLocalRotation = Quaternion.Inverse(hand.MotionAnchor.rotation) * transform.rotation;
        holdingGripCenterOffsetLocal = transform.InverseTransformPoint(currentGripCenter);
        holdingGripCenterScale = transform.lossyScale;

        holdingHand = hand;
        grabWristHeightInCoffin = coffinInterior != null
            ? coffinInterior.transform.InverseTransformPoint(hand.MotionAnchor.position).y
            : 0f;
        hasLoggedHeldBoundaryCorrection = false;
        hasLoggedFreeBoundaryCorrection = false;
        originalParent = transform.parent;
        originalIsKinematic = lighterBody.isKinematic;
        originalUseGravity = lighterBody.useGravity;
        originalDetectCollisions = lighterBody.detectCollisions;
        originalCollisionMode = lighterBody.collisionDetectionMode;
        originalInterpolation = lighterBody.interpolation;

        lighterBody.linearVelocity = Vector3.zero;
        lighterBody.angularVelocity = Vector3.zero;
        // 파지 중에는 LateUpdate의 손 포즈가 Transform을 직접 구동하므로 보간이 Transform을 덮지 않게 합니다.
        lighterBody.interpolation = RigidbodyInterpolation.None;
        lighterBody.isKinematic = true;
        lighterBody.useGravity = false;
        lighterBody.detectCollisions = false;

#if UNITY_EDITOR
        LogGrabTransitionDiagnostic("파지 시작 후·포즈 적용 전", hand);
#endif
        ApplyHeldLighterPose();
        Physics.SyncTransforms();
#if UNITY_EDITOR
        ResetHeldPoseDiagnostics(hand.MotionAnchor);
        grabTransitionDiagnosticFramesRemaining = MaxGrabTransitionDiagnosticFrames;
        grabTransitionDiagnosticInitialized = true;
#endif
        heldObjectBoundaryManagedByPc = PcSimulatorHandControls.RegisterHeldObjectBoundary(
            hand.MotionAnchor, lighterColliders);
        HandBlockers.SetHeld(hand.MotionAnchor, lighterColliders); // 양철통 등 장애물에 든 물체도 닿지 않게(손째로 밀어냄)

        Vector3 colliderCenter = gripCollider != null ? GetColliderCenterWorld(gripCollider) : transform.position;
        if (logDiagnostics)
            Debug.Log($"[라이터 파지 진단] 손목 월드={hand.MotionAnchor.position:F3}, Collider 중심={colliderCenter:F3}, " +
            $"손목기준 루트 위치={holdingHandLocalPosition:F3}, 손목기준 루트 회전={holdingHandLocalRotation.eulerAngles:F1}, " +
            $"월드 회전={transform.eulerAngles:F1}, Collider 중심 오프셋={holdingGripCenterOffsetLocal:F3}", this);
#if UNITY_EDITOR
        LogGrabTransitionDiagnostic("파지 포즈 적용 직후", hand);
#endif
        LogLighterPoseDiagnostic("파지 직후", hand.MotionAnchor);
        LogCameraRelativeLighterDiagnostic("파지 직후", hand.MotionAnchor);

        SetHandVisible(hand, false);
        if (hand.GripPose != null)
            hand.GripPose.SetGripping(true);

        HandOwners[hand.MotionAnchor] = this;
        HandChangedFrames[hand.MotionAnchor] = Time.frameCount;
        Grabbed?.Invoke();
    }

    private void AlignLighterLongAxisToCoffinUp(Collider gripCollider, Vector3 preservedGripCenter)
    {
        if (!alignLongAxisToCoffinUp || coffinInterior == null ||
            lighterLongitudinalLocalAxis.sqrMagnitude < 0.0001f)
            return;

        Vector3 currentLongAxis = transform.TransformDirection(lighterLongitudinalLocalAxis.normalized);
        Vector3 desiredUp = coffinInterior.transform.up;
        if (currentLongAxis.sqrMagnitude < 0.0001f || desiredUp.sqrMagnitude < 0.0001f)
            return;

        Quaternion axisCorrection = Quaternion.FromToRotation(currentLongAxis, desiredUp);
        transform.rotation = axisCorrection * transform.rotation;

        // 모델 축을 돌릴 때 손에 닿은 Collider 중심은 월드 위치에 남겨 둡니다.
        if (gripCollider != null)
            transform.position += preservedGripCenter - GetColliderCenterWorld(gripCollider);
    }

    /// <summary>
    /// 긴 축은 그대로 두고 그 축을 중심으로 돌려, 앞면 축이 시선 정면을 보게 합니다.
    /// VR처럼 누워서 뚜껑을 올려다보면 시선이 긴 축과 거의 나란하므로 관의 발 쪽(앞)을 기준으로 삼습니다.
    /// </summary>
    private void AlignFaceToView(Collider gripCollider, Vector3 preservedGripCenter)
    {
        if (!alignFaceToView || faceLocalAxis.sqrMagnitude < 0.0001f || lighterLongitudinalLocalAxis.sqrMagnitude < 0.0001f)
            return;

        Vector3 longAxis = transform.TransformDirection(lighterLongitudinalLocalAxis.normalized).normalized;
        Vector3 face = Vector3.ProjectOnPlane(transform.TransformDirection(faceLocalAxis.normalized), longAxis);
        Vector3 desired = ViewForwardOnPlane(longAxis);
        if (face.sqrMagnitude < 0.0001f || desired.sqrMagnitude < 0.0001f)
            return;

        float angle = Vector3.SignedAngle(face, desired, longAxis);
        transform.rotation = Quaternion.AngleAxis(angle, longAxis) * transform.rotation;
        if (gripCollider != null)
            transform.position += preservedGripCenter - GetColliderCenterWorld(gripCollider);
    }

    /// <summary>
    /// 긴 축(손잡이→머리)을 수평으로 눕히고, 앞면 축(때리는 면)은 관 위쪽을 보게 합니다.
    /// 기본은 머리가 시점 쪽(눈앞)에 오고 손잡이가 시선 앞쪽으로 뻗는 자세이며, 손목을 올려 머리로 뚜껑을 칩니다.
    /// </summary>
    private void AlignLevelFaceUp(Collider gripCollider, Vector3 preservedGripCenter)
    {
        if (coffinInterior == null || lighterLongitudinalLocalAxis.sqrMagnitude < 0.0001f ||
            faceLocalAxis.sqrMagnitude < 0.0001f)
            return;

        Vector3 longLocal = lighterLongitudinalLocalAxis.normalized;
        Vector3 faceLocal = Vector3.ProjectOnPlane(faceLocalAxis.normalized, longLocal);
        Vector3 up = coffinInterior.transform.up.normalized;
        Vector3 forward = ViewForwardOnPlane(up);
        if (faceLocal.sqrMagnitude < 0.0001f || forward.sqrMagnitude < 0.0001f)
            return;

        // 머리를 눈앞에 두려면 손잡이→머리 방향이 시점 쪽(시선 반대)을 향해야 합니다.
        if (levelHeadTowardViewer)
            forward = -forward;

        // 로컬 (긴 축, 앞면 축)을 월드 (앞쪽, 위쪽)으로 보내는 회전입니다.
        Quaternion localFrame = Quaternion.LookRotation(longLocal, faceLocal.normalized);
        Quaternion worldFrame = Quaternion.LookRotation(forward.normalized, up);
        transform.rotation = worldFrame * Quaternion.Inverse(localFrame);
        if (gripCollider != null)
            transform.position += preservedGripCenter - GetColliderCenterWorld(gripCollider);
    }

    /// <summary>
    /// 시선 방향을 주어진 축에 수직인 면에 투영합니다. 시선이 그 축과 거의 나란하거나(누워서 뚜껑을 올려다볼 때)
    /// 고개를 뒤로 젖혀 관 머리 쪽을 보고 있으면 관의 발 쪽을 씁니다.
    /// </summary>
    private Vector3 ViewForwardOnPlane(Vector3 planeNormal)
    {
        Camera view = Camera.main;
        Vector3 desired = view != null ? Vector3.ProjectOnPlane(view.transform.forward, planeNormal) : Vector3.zero;
        if (coffinInterior != null)
        {
            Vector3 feet = Vector3.ProjectOnPlane(coffinInterior.transform.forward, planeNormal);
            if (desired.sqrMagnitude < 0.04f || Vector3.Dot(desired, feet) < 0f)
                desired = feet;
        }

        return desired;
    }

    private void ReleaseLighter(string releaseSource, bool deferHandVisibilityUntilRebase = true)
    {
        if (holdingHand == null)
            return;

        releaseDiagnosticSource = releaseSource;
        HandBinding releasedHand = holdingHand;
        ClearHeldPoseOverride();
        if (releasedHand.MotionAnchor != null)
        {
            if (HandOwners.TryGetValue(releasedHand.MotionAnchor, out LighterInteractionController owner) && owner == this)
                HandOwners.Remove(releasedHand.MotionAnchor);
            HandChangedFrames[releasedHand.MotionAnchor] = Time.frameCount;
        }
        LogReleasePoseDiagnostic("해제 입력 직전", releasedHand.MotionAnchor);
        PcSimulatorHandControls.UnregisterHeldObjectBoundary(releasedHand.MotionAnchor);
        HandBlockers.ClearHeld(releasedHand.MotionAnchor);
        heldObjectBoundaryManagedByPc = false;
        Vector3 releasePosition = transform.position;
        Quaternion releaseRotation = transform.rotation;
        Vector3 releasedAnchorPosition = releasedHand.MotionAnchor != null
            ? releasedHand.MotionAnchor.position
            : Vector3.positiveInfinity;
        string parentName = originalParent != null ? originalParent.name : "<루트>";
        LogLighterPoseDiagnostic($"해제 직전 ({releaseSource})", releasedHand.MotionAnchor);
        LogCameraRelativeLighterDiagnostic($"해제 직전 ({releaseSource})", releasedHand.MotionAnchor);
        transform.SetPositionAndRotation(releasePosition, releaseRotation);
        LogReleasePoseDiagnostic("해제 월드 포즈 유지 후", releasedHand.MotionAnchor);
        LogCameraRelativeLighterDiagnostic($"해제 월드 포즈 유지 후 ({releaseSource})", releasedHand.MotionAnchor);

        if (lighterBody != null)
        {
            // 보간과 충돌을 복원하기 전에 해제 시점의 Transform 포즈를 물리 월드에 반영합니다.
            lighterBody.position = releasePosition;
            lighterBody.rotation = releaseRotation;
            Physics.SyncTransforms();
            lighterBody.isKinematic = originalIsKinematic;
            lighterBody.useGravity = originalUseGravity;
            lighterBody.detectCollisions = originalDetectCollisions;
            lighterBody.collisionDetectionMode = originalCollisionMode;
            lighterBody.interpolation = originalInterpolation;

            // Unity는 Kinematic Rigidbody에 속도를 설정하지 않으므로 동적 복원 뒤 정지 속도를 적용합니다.
            if (!lighterBody.isKinematic)
            {
                lighterBody.linearVelocity = Vector3.zero;
                lighterBody.angularVelocity = Vector3.zero;
            }
        }

        LogReleasePoseDiagnostic("Rigidbody 복원 후", releasedHand.MotionAnchor);
        LogLighterPoseDiagnostic($"Rigidbody 복원 후 ({releaseSource})", releasedHand.MotionAnchor);
        LogCameraRelativeLighterDiagnostic($"Rigidbody 복원 후 ({releaseSource})", releasedHand.MotionAnchor);
        hasLoggedFreeBoundaryCorrection = false;
        Collider releaseGripCollider = GetGripCollider();
        Vector3 releaseColliderCenter = releaseGripCollider != null
            ? GetColliderCenterWorld(releaseGripCollider)
            : releasePosition;
        if (logDiagnostics)
            Debug.Log($"[라이터 해제] 루트 원점={releasePosition:F3}, Collider 중심={releaseColliderCenter:F3}, " +
            $"손목 위치={releasedAnchorPosition:F3}, Collider와손목 차이={(releaseColliderCenter - releasedAnchorPosition):F3}, " +
            $"루트와손목 차이={(releasePosition - releasedAnchorPosition):F3}, " +
            $"회전={releaseRotation.eulerAngles:F1}, 원래 부모={parentName}, 입력={releaseSource}, 프레임={Time.frameCount}", this);

        releaseDiagnosticHandAnchor = releasedHand.MotionAnchor;
        releaseDiagnosticFixedSteps = 2;
        previousReleaseRootPosition = transform.position;
        previousReleaseBodyPosition = lighterBody != null ? lighterBody.position : transform.position;

        if (releasedHand.GripPose != null)
            releasedHand.GripPose.SetGripping(false);
        bool pcHandRebased = PcSimulatorHandControls.RebaseHandPoseAfterRelease(
            releasedHand.MotionAnchor);
        bool deferredHandRestore = pcHandRebased && deferHandVisibilityUntilRebase;
        if (deferredHandRestore)
        {
            pendingHandVisibilityRestore = releasedHand;
            pendingHandVisibilityRestoreStates = heldRenderStates;
        }
        else
        {
            RestoreHandVisibility(releasedHand);
        }
#if UNITY_EDITOR
        if (logDiagnostics)
            Debug.Log($"[라이터 PC 손 재기준화] 입력={releaseSource}, 손={(releasedHand == leftHand ? "왼손" : "오른손")}, " +
            $"적용={pcHandRebased}, 손목={(releasedHand.MotionAnchor != null ? releasedHand.MotionAnchor.position : Vector3.zero):F3}, " +
            $"프레임={Time.frameCount}", this);
#endif
        LogReleasePoseDiagnostic(deferredHandRestore ? "손 Renderer 복원 대기" : "손 Renderer 복원 후", releasedHand.MotionAnchor);
        LogCameraRelativeLighterDiagnostic($"{(deferredHandRestore ? "손 Renderer 복원 대기" : "손 Renderer 복원 후")} ({releaseSource})", releasedHand.MotionAnchor);
        holdingHand = null;
        heldLiftWorld = Vector3.zero;
        if (!deferredHandRestore)
            heldRenderStates = null;
#if UNITY_EDITOR
        heldPoseDiagnosticInitialized = false;
        grabTransitionDiagnosticFramesRemaining = 0;
        grabTransitionDiagnosticInitialized = false;
#endif
        holdingHandLocalPosition = Vector3.zero;
        holdingHandLocalRotation = Quaternion.identity;
        holdingGripCenterOffsetLocal = Vector3.zero;
        holdingGripCenterScale = Vector3.one;
        Released?.Invoke();
    }

    private void RestoreHandAfterRebaseIfReady()
    {
        if (pendingHandVisibilityRestore == null)
            return;

        Transform wrist = pendingHandVisibilityRestore.MotionAnchor;
        bool rebasePending = PcSimulatorHandControls.IsHandPoseRebasePending(wrist);
        if (rebasePending)
            return;

        RestoreHandVisibility(pendingHandVisibilityRestore, pendingHandVisibilityRestoreStates);
        pendingHandVisibilityRestore = null;
        pendingHandVisibilityRestoreStates = null;
        heldRenderStates = null;
    }

    private void RestorePendingHandVisibility()
    {
        if (pendingHandVisibilityRestore == null)
            return;

        RestoreHandVisibility(pendingHandVisibilityRestore, pendingHandVisibilityRestoreStates);
        pendingHandVisibilityRestore = null;
        pendingHandVisibilityRestoreStates = null;
    }

#if UNITY_EDITOR
    private void LogGrabTransitionDiagnostic(string stage, HandBinding hand)
    {
        if (!logDiagnostics)
            return;

        Transform anchor = hand != null ? hand.MotionAnchor : null;
        Vector3 anchorPosition = anchor != null ? anchor.position : Vector3.positiveInfinity;
        Quaternion anchorRotation = anchor != null ? anchor.rotation : Quaternion.identity;
        Collider gripCollider = GetGripCollider();
        Vector3 colliderCenter = gripCollider != null
            ? GetColliderCenterWorld(gripCollider)
            : transform.position;
        Vector3 rootDelta = grabTransitionDiagnosticInitialized
            ? transform.position - previousGrabTraceRootPosition
            : Vector3.zero;
        Vector3 anchorDelta = grabTransitionDiagnosticInitialized && anchor != null
            ? anchorPosition - previousGrabTraceAnchorPosition
            : Vector3.zero;
        Vector3 colliderDelta = grabTransitionDiagnosticInitialized
            ? colliderCenter - previousGrabTraceColliderCenter
            : Vector3.zero;
        float rotationDelta = grabTransitionDiagnosticInitialized
            ? Quaternion.Angle(previousGrabTraceRootRotation, transform.rotation)
            : 0f;
        Camera viewCamera = Camera.main;
        Vector3 cameraPosition = viewCamera != null
            ? viewCamera.transform.position
            : Vector3.positiveInfinity;
        Quaternion cameraRotation = viewCamera != null
            ? viewCamera.transform.rotation
            : Quaternion.identity;
        Vector2 mouseDelta = Mouse.current != null
            ? Mouse.current.delta.ReadValue()
            : Vector2.zero;
        RigidbodyInterpolation interpolation = lighterBody != null
            ? lighterBody.interpolation
            : RigidbodyInterpolation.None;

        Debug.Log($"[라이터 파지 전이 추적] 단계={stage}, 프레임={Time.frameCount}, " +
            $"손={(hand == leftHand ? "왼손" : hand == rightHand ? "오른손" : "없음")}, " +
            $"손목={anchorPosition:F4}, 손목회전={anchorRotation.eulerAngles:F1}, 손목변화={anchorDelta:F4}, " +
            $"루트={transform.position:F4}, 루트회전={transform.eulerAngles:F1}, 루트변화={rootDelta:F4}, " +
            $"루트로컬={transform.localPosition:F4}, 루트로컬회전={transform.localEulerAngles:F1}, " +
            $"로컬스케일={transform.localScale:F4}, 월드스케일={transform.lossyScale:F4}, " +
            $"Collider중심={colliderCenter:F4}, Collider변화={colliderDelta:F4}, " +
            $"ColliderBounds={(gripCollider != null ? gripCollider.bounds.center : colliderCenter):F4}, " +
            $"카메라={cameraPosition:F4}, 카메라회전={cameraRotation.eulerAngles:F1}, 마우스이동={mouseDelta:F2}, " +
            $"Rigidbody={(lighterBody != null ? lighterBody.position : transform.position):F4}, " +
            $"속도={(lighterBody != null ? lighterBody.linearVelocity : Vector3.zero):F4}, " +
            $"Kinematic={(lighterBody != null && lighterBody.isKinematic)}, 보간={interpolation}, " +
            $"부모={(transform.parent != null ? transform.parent.name : "<루트>")}", this);

        if (anchor != null)
            previousGrabTraceAnchorPosition = anchorPosition;
        previousGrabTraceRootPosition = transform.position;
        previousGrabTraceColliderCenter = colliderCenter;
        previousGrabTraceRootRotation = transform.rotation;
        grabTransitionDiagnosticInitialized = true;
    }
#endif

    private void LogReleasePoseDiagnostic(string stage, Transform handAnchor)
    {
        if (!logDiagnostics)
            return;

        Collider gripCollider = GetGripCollider();
        Vector3 colliderCenter = gripCollider != null
            ? GetColliderCenterWorld(gripCollider)
            : transform.position;
        Vector3 colliderBoundsCenter = gripCollider != null
            ? gripCollider.bounds.center
            : colliderCenter;
        Vector3 bodyPosition = lighterBody != null ? lighterBody.position : transform.position;
        Quaternion bodyRotation = lighterBody != null ? lighterBody.rotation : transform.rotation;
        Vector3 bodyVelocity = lighterBody != null ? lighterBody.linearVelocity : Vector3.zero;
        Vector3 handPosition = handAnchor != null ? handAnchor.position : Vector3.positiveInfinity;
        string parentName = transform.parent != null ? transform.parent.name : "<루트>";

        Debug.Log($"[라이터 해제 단계 추적] 원인={releaseDiagnosticSource}, 단계={stage}, " +
            $"프레임={Time.frameCount}, FixedTime={Time.fixedTime:F3}, 손={(holdingHand == leftHand ? "왼손" : holdingHand == rightHand ? "오른손" : "복원 후")}, " +
            $"손목={handPosition:F4}, Transform={transform.position:F4}, TransformLocal={transform.localPosition:F4}, " +
            $"Collider중심={colliderCenter:F4}, Bounds중심={colliderBoundsCenter:F4}, " +
            $"Rigidbody={bodyPosition:F4}, Rigidbody회전={bodyRotation.eulerAngles:F1}, 속도={bodyVelocity:F4}, " +
            $"Kinematic={(lighterBody != null && lighterBody.isKinematic)}, 중력={(lighterBody != null && lighterBody.useGravity)}, " +
            $"충돌={(lighterBody != null && lighterBody.detectCollisions)}, " +
            $"보간={(lighterBody != null ? lighterBody.interpolation.ToString() : "없음")}, 부모={parentName}", this);
    }

    private void LogLighterPoseDiagnostic(string stage, Transform handAnchor)
    {
        if (!logDiagnostics)
            return;

        Collider gripCollider = GetGripCollider();
        Vector3 colliderCenter = gripCollider != null ? GetColliderCenterWorld(gripCollider) : transform.position;
        Vector3 colliderBoundsCenter = gripCollider != null ? gripCollider.bounds.center : colliderCenter;
        Vector3 bodyPosition = lighterBody != null ? lighterBody.position : transform.position;
        Quaternion bodyRotation = lighterBody != null ? lighterBody.rotation : transform.rotation;
        Vector3 centerOfMass = lighterBody != null ? lighterBody.worldCenterOfMass : bodyPosition;
        Vector3 handPosition = handAnchor != null ? handAnchor.position : Vector3.positiveInfinity;
        Vector3 lighterLongAxis = transform.TransformDirection(lighterLongitudinalLocalAxis.normalized).normalized;
        Vector3 coffinUp = coffinInterior != null ? coffinInterior.transform.up : Vector3.up;
        float longAxisAngle = Vector3.Angle(lighterLongAxis, coffinUp);
        Transform flintWheel = FindDescendant(transform, "Flint Wheel");
        Transform fuelLever = FindDescendant(transform, "Fuel Lever");
        Vector3 flintWheelLocal = flintWheel != null
            ? transform.InverseTransformPoint(flintWheel.position)
            : Vector3.positiveInfinity;
        Vector3 fuelLeverLocal = fuelLever != null
            ? transform.InverseTransformPoint(fuelLever.position)
            : Vector3.positiveInfinity;

        Debug.Log($"[라이터 정밀 진단] 단계={stage}, 루트={transform.position:F3}, Collider중심={colliderCenter:F3}, " +
            $"Bounds중심={colliderBoundsCenter:F3}, Rigidbody={bodyPosition:F3}, COM={centerOfMass:F3}, " +
            $"손목={handPosition:F3}, 루트회전={transform.eulerAngles:F1}, Rigidbody회전={bodyRotation.eulerAngles:F1}, " +
            $"모델+Y월드={lighterLongAxis:F3}, 관위쪽={coffinUp:F3}, 축오차={longAxisAngle:F1}도, " +
            $"휠로컬={flintWheelLocal:F3}, 레버로컬={fuelLeverLocal:F3}", this);
    }

    private void LogCameraRelativeLighterDiagnostic(string stage, Transform handAnchor)
    {
#if UNITY_EDITOR
        if (!logDiagnostics)
            return;

        Camera viewCamera = Camera.main;
        if (viewCamera == null)
        {
            Debug.Log($"[라이터 카메라 진단] 단계={stage}, MainCamera를 찾지 못했습니다.", this);
            return;
        }

        Transform cameraTransform = viewCamera.transform;
        Vector3 rootCameraPosition = cameraTransform.InverseTransformPoint(transform.position);
        Vector3 rootViewportPosition = viewCamera.WorldToViewportPoint(transform.position);
        Vector3 wristWorldPosition = handAnchor != null ? handAnchor.position : Vector3.positiveInfinity;
        Vector3 wristCameraPosition = handAnchor != null
            ? cameraTransform.InverseTransformPoint(wristWorldPosition)
            : Vector3.positiveInfinity;
        Vector3 wristViewportPosition = handAnchor != null
            ? viewCamera.WorldToViewportPoint(wristWorldPosition)
            : Vector3.positiveInfinity;
        Collider gripCollider = GetGripCollider();
        Vector3 colliderWorldCenter = gripCollider != null
            ? GetColliderCenterWorld(gripCollider)
            : transform.position;
        Vector3 colliderCameraPosition = cameraTransform.InverseTransformPoint(colliderWorldCenter);
        Vector3 colliderViewportPosition = viewCamera.WorldToViewportPoint(colliderWorldCenter);

        string rendererSummary = "활성 Renderer 없음";
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        Vector3 cameraRight = cameraTransform.InverseTransformVector(Vector3.right);
        Vector3 cameraUp = cameraTransform.InverseTransformVector(Vector3.up);
        Vector3 cameraForward = cameraTransform.InverseTransformVector(Vector3.forward);
        foreach (Renderer visualRenderer in renderers)
        {
            if (visualRenderer == null || !visualRenderer.enabled || !visualRenderer.gameObject.activeInHierarchy)
                continue;

            Bounds bounds = visualRenderer.bounds;
            Vector3 boundsCenterCamera = cameraTransform.InverseTransformPoint(bounds.center);
            Vector3 boundsCenterViewport = viewCamera.WorldToViewportPoint(bounds.center);
            Vector3 extents = bounds.extents;
            float depthExtent =
                Mathf.Abs(cameraRight.z) * extents.x +
                Mathf.Abs(cameraUp.z) * extents.y +
                Mathf.Abs(cameraForward.z) * extents.z;
            float nearestCameraZ = boundsCenterCamera.z - depthExtent;
            float farthestCameraZ = boundsCenterCamera.z + depthExtent;

            if (rendererSummary == "활성 Renderer 없음")
                rendererSummary = string.Empty;
            else
                rendererSummary += "; ";

            rendererSummary += $"{visualRenderer.name}:Bounds중심={bounds.center:F3},크기={bounds.size:F3}," +
                $"카메라좌표={boundsCenterCamera:F3},뷰포트={boundsCenterViewport:F3}," +
                $"카메라깊이Z=({nearestCameraZ:F3},{farthestCameraZ:F3})";
        }

        Debug.Log($"[라이터 카메라 진단] 단계={stage}, 근접클립={viewCamera.nearClipPlane:F3}m, " +
            $"카메라위치={cameraTransform.position:F3}, 전방={cameraTransform.forward:F3}, " +
            $"루트월드={transform.position:F3}, 루트카메라={rootCameraPosition:F3}, " +
            $"루트뷰포트={rootViewportPosition:F3}, 손목월드={wristWorldPosition:F3}, " +
            $"손목카메라={wristCameraPosition:F3}, 손목뷰포트={wristViewportPosition:F3}, " +
            $"Collider중심월드={colliderWorldCenter:F3}, Collider카메라={colliderCameraPosition:F3}, " +
            $"Collider뷰포트={colliderViewportPosition:F3}, Renderer=({rendererSummary})", this);
#endif
    }

    private void SetHandVisible(HandBinding hand, bool visible)
    {
        Renderer[] renderers = hand.HandRenderers;
        if (renderers == null)
            return;

        if (!visible)
        {
            heldRenderStates = new bool[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;

                heldRenderStates[i] = renderer.enabled;
                renderer.enabled = false;
            }

            return;
        }

        RestoreHandVisibility(hand);
    }

    private void RestoreHandVisibility(HandBinding hand)
    {
        RestoreHandVisibility(hand, heldRenderStates);
    }

    private void RestoreHandVisibility(HandBinding hand, bool[] renderStates)
    {
        Renderer[] renderers = hand.HandRenderers;
        if (renderers == null || renderStates == null)
            return;

        int count = Mathf.Min(renderers.Length, renderStates.Length);
        for (int i = 0; i < count; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = renderStates[i];
        }
    }

    private void KeepLighterInsideCoffin()
    {
        Bounds worldBounds = GetLighterWorldBounds();
        Transform areaTransform = coffinInterior.transform;
        Vector3 halfSize = coffinInterior.size * 0.5f;
        Vector3 centerLocal = areaTransform.InverseTransformPoint(worldBounds.center) - coffinInterior.center;
        Vector3 extentsLocal = WorldExtentsInAreaSpace(worldBounds.extents, areaTransform);
        Vector3 allowed = Vector3.Max(Vector3.zero, halfSize - extentsLocal);
        Vector3 clampedCenter = new Vector3(
            Mathf.Clamp(centerLocal.x, -allowed.x, allowed.x),
            Mathf.Clamp(centerLocal.y, -allowed.y, allowed.y),
            Mathf.Clamp(centerLocal.z, -allowed.z, allowed.z));
        Vector3 correctionLocal = clampedCenter - centerLocal;

        if (correctionLocal.sqrMagnitude <= 0f)
            return;

        Vector3 correctionWorld = areaTransform.TransformVector(correctionLocal);
        if (holdingHand != null)
        {
            if (!hasLoggedHeldBoundaryCorrection && logDiagnostics)
            {
                Debug.Log($"[라이터 경계] 파지 중 보정: 중심 로컬={centerLocal:F3}, 보정 로컬={correctionLocal:F3}", this);
                hasLoggedHeldBoundaryCorrection = true;
            }

            transform.position += correctionWorld;
            return;
        }

        if (!hasLoggedFreeBoundaryCorrection && logDiagnostics)
        {
            Debug.Log($"[라이터 경계] 낙하 중 보정: 중심 로컬={centerLocal:F3}, 보정 로컬={correctionLocal:F3}", this);
            hasLoggedFreeBoundaryCorrection = true;
        }

        lighterBody.position += correctionWorld;
        Vector3 localVelocity = areaTransform.InverseTransformVector(lighterBody.linearVelocity);
        if (!Mathf.Approximately(correctionLocal.x, 0f)) localVelocity.x = 0f;
        if (!Mathf.Approximately(correctionLocal.y, 0f)) localVelocity.y = 0f;
        if (!Mathf.Approximately(correctionLocal.z, 0f)) localVelocity.z = 0f;
        lighterBody.linearVelocity = areaTransform.TransformVector(localVelocity);
    }

    private Bounds GetLighterWorldBounds()
    {
        bool hasBounds = false;
        Bounds result = new Bounds(transform.position, Vector3.zero);
        if (lighterColliders == null)
            return result;

        foreach (Collider lighterCollider in lighterColliders)
        {
            if (lighterCollider == null || !lighterCollider.enabled)
                continue;

            if (!hasBounds)
            {
                result = lighterCollider.bounds;
                hasBounds = true;
            }
            else
            {
                result.Encapsulate(lighterCollider.bounds);
            }
        }

        return result;
    }

    private static Vector3 WorldExtentsInAreaSpace(Vector3 worldExtents, Transform areaTransform)
    {
        Vector3 axisX = areaTransform.InverseTransformVector(Vector3.right);
        Vector3 axisY = areaTransform.InverseTransformVector(Vector3.up);
        Vector3 axisZ = areaTransform.InverseTransformVector(Vector3.forward);
        return new Vector3(
            Mathf.Abs(axisX.x) * worldExtents.x + Mathf.Abs(axisX.y) * worldExtents.y + Mathf.Abs(axisX.z) * worldExtents.z,
            Mathf.Abs(axisY.x) * worldExtents.x + Mathf.Abs(axisY.y) * worldExtents.y + Mathf.Abs(axisY.z) * worldExtents.z,
            Mathf.Abs(axisZ.x) * worldExtents.x + Mathf.Abs(axisZ.y) * worldExtents.y + Mathf.Abs(axisZ.z) * worldExtents.z);
    }

    private void OnDisable()
    {
        Unsubscribe(leftGrabAction, OnLeftGrabPerformed, OnLeftGrabCanceled);
        Unsubscribe(rightGrabAction, OnRightGrabPerformed, OnRightGrabCanceled);
        leftVrGrabQueued = false;
        rightVrGrabQueued = false;
        ReleaseLighter("컴포넌트 비활성화", false);
        RestorePendingHandVisibility();
        Instances.Remove(this);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ReleaseLighter("앱 포커스 상실", false);
    }
}
