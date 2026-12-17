using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using VirtualGrasp;

/// <summary>
/// Unity Editor XR Device Simulator 用の PC 専用手・視点入力です。
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class PcSimulatorHandControls : MonoBehaviour
{
    [Header("관 경계")]
    [SerializeField] private BoxCollider playArea;
    [SerializeField, Min(0f)] private float boundaryMargin = 0.05f;
    [Tooltip("손과 든 물체가 양철통 같은 장애물(HandBlockers)을 통과하지 않게 표면에서 멈춥니다.")]
    [SerializeField] private bool blockObstacles = true;
    [Tooltip("시작 손 자세가 양철통 같은 장애물과 겹치면, 키로 손을 움직이기 전까지 그만큼 손 시작 위치를 옮깁니다(손이 계속 통을 미는 것처럼 계산되지 않게).")]
    [SerializeField] private bool resolveRestOverlap = true;
    private bool leftHandMovedByUser;
    private bool rightHandMovedByUser;
    [SerializeField, Min(0f)] private float handBoundaryClearance = 0.035f;
    [SerializeField, Min(0f)] private float forearmBoundaryRadius = 0.05f;

    [Header("손 이동")]
    [SerializeField, Min(0f)] private float handMoveSpeed = 0.3f;
    [SerializeField, Min(0f)] private float handRotationSpeed = 90f;
    [SerializeField, Min(0f)] private float handRotationSmoothTime = 0.08f;
    [SerializeField, Min(0.1f)] private float simulatedHandMaxSpeed = 1.5f;
    [SerializeField, Min(0f)] private float wristPitchLimit = 35f;
    [SerializeField, Min(0f)] private float wristYawLimit = 45f;
    [SerializeField, Min(0f)] private float wristRollLimit = 60f;
    [SerializeField] private Transform leftHandPoseAnchor;
    [SerializeField] private Transform rightHandPoseAnchor;

    [Header("PC 시작 손 자세")]
    [SerializeField] private bool useCoffinRestPose;
    [SerializeField] private Transform leftRestArmRoot;
    [SerializeField] private Transform rightRestArmRoot;
    [SerializeField] private Vector3 leftRestPositionInCoffin = new Vector3(-0.17f, -0.16f, 0.12f);
    [SerializeField] private Vector3 rightRestPositionInCoffin = new Vector3(0.17f, -0.16f, 0.12f);

    [Header("손끼리 부딪힘")]
    [SerializeField, Min(0.001f)] private float palmCollisionRadius = 0.025f;
    [SerializeField, Min(0.001f)] private float fingerCollisionRadius = 0.01f;
    [SerializeField, Range(1, 8)] private int handCollisionIterations = 4;

    [Header("시점")]
    [SerializeField] private Camera viewCamera;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.08f;
    [SerializeField, Min(0f)] private float headRotationSmoothTime = 0.08f;
    [SerializeField, Min(0.01f)] private float pcNearClipPlane = 0.05f;
    [Tooltip("고개를 왼쪽으로 돌리는 한계(도, 음수)")]
    [SerializeField] private float minimumYaw = -80f;
    [Tooltip("고개를 오른쪽으로 돌리는 한계(도)")]
    [SerializeField] private float maximumYaw = 80f;
    [Tooltip("고개를 드는(위를 보는) 한계(도, 음수). -90보다 작으면 뚜껑을 지나 관 머리 쪽까지 젖혀 봅니다.")]
    [SerializeField] private float minimumPitch = -115f;
    [Tooltip("고개를 숙이는(아래를 보는) 한계(도)")]
    [SerializeField] private float maximumPitch = 45f;
    [Tooltip("시작할 때 고개 각도(도, 음수가 위). 누워서 깨어나므로 -85면 관 뚜껑을 올려다봅니다(step13). 0이면 관의 발 쪽 정면. 아래 '양철통 보이게'를 켜면 양철통을 찾지 못했을 때만 씁니다.")]
    [SerializeField, Range(-115f, 45f)] private float lyingStartPitch = -85f;
    [Tooltip("켜면 VR과 같게, 시작 화면 아래쪽에 양철통 윗부분이 걸쳐 보이도록 시작 고개 각도를 양철통 위치에서 구합니다(step16).")]
    [SerializeField] private bool lyingStartShowsTinCan = true;
    [Tooltip("양철통 윗면을 화면 가운데와 아래 끝 사이 어디에 둘지(0 = 가운데, 1 = 아래 끝). VR(Quest 3S)에서 30도/45도 ≈ 0.67과 같은 화면 구도입니다.")]
    [SerializeField, Range(0.2f, 0.95f)] private float lyingTinTopScreenFraction = 0.67f;

    /// <summary>지금 시점 고개 각도(도, 음수가 위). 자동 점검용. 시점 회전은 에디터 전용이라 빌드에서는 0</summary>
#if UNITY_EDITOR
    internal float CurrentPitch => smoothedPitch;
#else
    internal float CurrentPitch => 0f;
#endif

    /// <summary>마지막 시작 시점 맞춤에서 쓴 고개 각도(도, 음수가 위). 자동 점검용</summary>
    internal float LyingStartPitchApplied { get; private set; } = float.NaN;

    /// <summary>마지막 시작 시점 맞춤에서 양철통 윗면이 시선 중심보다 몇 도 아래였는지. 재지 못했으면 NaN. 자동 점검용</summary>
    internal float LyingTinTopBelowViewCenter { get; private set; } = float.NaN;

    /// <summary>PC 카메라 세로 시야의 절반(도). 자동 점검용</summary>
    internal float HalfVerticalFov => viewCamera != null ? viewCamera.fieldOfView * 0.5f : 30f;

    // Game 창에 포커스가 들어오거나 커서를 다시 잠근 직후에는 커서가 가운데로 옮겨지며 큰 마우스 이동값이 한 번 들어옵니다.
    // 그 값으로 시점이 휙 돌지 않도록(시작 시점이 뚜껑을 벗어나지 않도록) 몇 프레임 무시합니다(step13).
    private const int MouseSettleFrames = 3;
    private int ignoreMouseFrames = MouseSettleFrames;
    private bool wasFocused;

    internal Camera TrackingCamera => viewCamera;
    internal BoxCollider PlayArea => playArea;
    internal Transform LeftHandPoseAnchor => leftHandPoseAnchor;
    internal Transform RightHandPoseAnchor => rightHandPoseAnchor;

#if UNITY_EDITOR
    private static readonly List<XRDisplaySubsystem> xrDisplays = new();
    private XRDeviceSimulator simulator;
    private Transform trackingOrigin;
    private RestArmPose leftOriginalRestPose;
    private RestArmPose rightOriginalRestPose;
    private InputActionReference originalKeyboardXAction;
    private InputActionReference originalKeyboardYAction;
    private InputActionReference originalKeyboardZAction;
    private InputActionReference originalRestingHandAxis2DAction;
    private InputActionReference originalMouseDeltaAction;
    private InputActionReference originalMouseScrollAction;
    private InputActionReference originalManipulateHeadAction;
    private SimulatorBindingOverride rightManipulationOverride;
    private SimulatorBindingOverride resetOverride;
    private Vector3 leftMovementOffset;
    private Vector3 rightMovementOffset;
    private Vector3 leftCollisionOffset;
    private Vector3 rightCollisionOffset;
    private Vector3 leftSourcePoseWorldPosition;
    private Vector3 rightSourcePoseWorldPosition;
    private Vector3 leftAppliedOffsetWorld;
    private Vector3 rightAppliedOffsetWorld;
    private bool leftSourcePoseAvailable;
    private bool rightSourcePoseAvailable;
    private Vector3 leftFilteredSourcePoseWorldPosition;
    private Vector3 rightFilteredSourcePoseWorldPosition;
    private float leftFilteredSourcePoseTime;
    private float rightFilteredSourcePoseTime;
    private bool leftFilteredSourcePoseInitialized;
    private bool rightFilteredSourcePoseInitialized;
    private Vector3 leftAnchorInputPosition;
    private Vector3 rightAnchorInputPosition;

    private readonly struct RestArmPose
    {
        internal readonly Transform armRoot;
        internal readonly Transform wrist;
        internal readonly Vector3 armLocalPosition;
        internal readonly Vector3 wristLocalPosition;

        internal RestArmPose(Transform armRoot, Transform wrist)
        {
            this.armRoot = armRoot;
            this.wrist = wrist;
            armLocalPosition = armRoot.localPosition;
            wristLocalPosition = wrist.localPosition;
        }

        internal void Restore()
        {
            if (armRoot != null)
                armRoot.localPosition = armLocalPosition;
            if (wrist != null)
                wrist.localPosition = wristLocalPosition;
        }
    }

    private Vector3 leftInitialInputOffset;
    private Vector3 rightInitialInputOffset;
    private Vector3 leftLastTrackingPosition;
    private Vector3 rightLastTrackingPosition;
    private bool leftTrackingPositionAvailable;
    private bool rightTrackingPositionAvailable;
    private Vector3 leftPendingRebaseWorldPosition;
    private Vector3 rightPendingRebaseWorldPosition;
    private bool leftHandRebasePending;
    private bool rightHandRebasePending;
    private bool leftPoseInitialized;
    private bool rightPoseInitialized;
    private Quaternion originalLeftWristLocalRotation;
    private Quaternion originalRightWristLocalRotation;
    private Vector3 leftWristRotationTarget;
    private Vector3 rightWristRotationTarget;
    private Vector3 leftWristRotationCurrent;
    private Vector3 rightWristRotationCurrent;
    private Vector3 leftWristRotationVelocity;
    private Vector3 rightWristRotationVelocity;
    private bool leftWristRotationCaptured;
    private bool rightWristRotationCaptured;
    private float yaw;
    private float pitch;
    private float smoothedYaw;
    private float smoothedPitch;
    private float yawSmoothVelocity;
    private float pitchSmoothVelocity;
    private Transform cameraLookPivot;
    private Transform originalCameraParent;
    private Vector3 originalCameraLocalPosition;
    private Quaternion originalCameraLocalRotation;
    private float originalCameraNearClipPlane;
    private bool cameraNearClipOverridden;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;
    private bool simulatorActionsOverridden;
    private bool cursorOverridden;
    private SkinnedMeshRenderer handRenderer;
    private Bounds originalHandRendererBounds;
    private bool originalUpdateWhenOffscreen;
    private bool handRendererOverridesApplied;
    private CapsuleProxy[] leftHandCollisionProxies;
    private CapsuleProxy[] rightHandCollisionProxies;
    private Collider[] leftHeldObjectBoundaryColliders;
    private Collider[] rightHeldObjectBoundaryColliders;
    private Vector3 leftHeldObjectLiftWorld;
    private Vector3 rightHeldObjectLiftWorld;
    private Vector3 leftHeldObjectWristWorld;
    private Vector3 rightHeldObjectWristWorld;
    private const int MaxHandBoundaryDiagnosticLogs = 16;
    private const int MaxReleaseCameraDiagnosticLogs = 8;
    private const int MaxHandInputPoseDiagnosticLogsPerHand = 16;
    private const float HandBoundaryDiagnosticMoveThreshold = 0.04f;
    private const float HandBoundaryDiagnosticCorrectionThreshold = 0.01f;
    private const float HandInputPoseDiagnosticThreshold = 0.01f;
    private int handBoundaryDiagnosticLogCount;
    private int releaseCameraDiagnosticLogCount;
    private int leftHandInputPoseDiagnosticLogCount;
    private int rightHandInputPoseDiagnosticLogCount;
    private Vector3 leftLastInputPoseDiagnosticWorldPosition;
    private Vector3 rightLastInputPoseDiagnosticWorldPosition;
    private bool leftInputPoseDiagnosticInitialized;
    private bool rightInputPoseDiagnosticInitialized;
    private bool handCollisionLandmarksAvailable;
    private Vector3 previousLeftHandPosition;
    private Vector3 previousRightHandPosition;
    private bool previousHandPositionsInitialized;

    private readonly struct CapsuleProxy
    {
        internal readonly Transform start;
        internal readonly Transform end;
        internal readonly float radius;

        internal CapsuleProxy(Transform start, Transform end, float radius)
        {
            this.start = start;
            this.end = end;
            this.radius = radius;
        }
    }

    private static PcSimulatorHandControls activeInstance;
#endif

    /// <summary>PC 시뮬레이터가 잡은 물체까지 포함해 손목을 관 경계 안에 제한합니다.</summary>
    internal static bool RegisterHeldObjectBoundary(Transform wrist, Collider[] colliders)
    {
#if UNITY_EDITOR
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null || !owner.isActiveAndEnabled || wrist == null || colliders == null ||
            IsPhysicalXRDeviceActive())
            return false;

        if (wrist == owner.leftHandPoseAnchor)
        {
            owner.leftHeldObjectBoundaryColliders = colliders;
            owner.leftHeldObjectLiftWorld = Vector3.zero;
            owner.leftHeldObjectWristWorld = wrist.position;
            owner.leftInputPoseDiagnosticInitialized = false;
            owner.leftLastInputPoseDiagnosticWorldPosition = wrist.position;
            return true;
        }

        if (wrist == owner.rightHandPoseAnchor)
        {
            owner.rightHeldObjectBoundaryColliders = colliders;
            owner.rightHeldObjectLiftWorld = Vector3.zero;
            owner.rightHeldObjectWristWorld = wrist.position;
            owner.rightInputPoseDiagnosticInitialized = false;
            owner.rightLastInputPoseDiagnosticWorldPosition = wrist.position;
            return true;
        }
#endif
        return false;
    }

    /// <summary>손에서 물체를 놓을 때 PC 관 경계의 추가 물체 제한을 해제합니다.</summary>
    internal static void UnregisterHeldObjectBoundary(Transform wrist)
    {
#if UNITY_EDITOR
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null || wrist == null)
            return;

        if (wrist == owner.leftHandPoseAnchor)
        {
            owner.leftHeldObjectBoundaryColliders = null;
            owner.leftHeldObjectLiftWorld = Vector3.zero;
        }
        else if (wrist == owner.rightHandPoseAnchor)
        {
            owner.rightHeldObjectBoundaryColliders = null;
            owner.rightHeldObjectLiftWorld = Vector3.zero;
        }
#endif
    }

    internal static void SetHeldObjectLift(Transform wrist, Vector3 liftWorld)
    {
#if UNITY_EDITOR
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null)
            return;

        if (wrist == owner.leftHandPoseAnchor && owner.leftHeldObjectBoundaryColliders != null)
        {
            owner.leftHeldObjectLiftWorld = liftWorld;
            owner.leftHeldObjectWristWorld = wrist.position;
        }
        else if (wrist == owner.rightHandPoseAnchor && owner.rightHeldObjectBoundaryColliders != null)
        {
            owner.rightHeldObjectLiftWorld = liftWorld;
            owner.rightHeldObjectWristWorld = wrist.position;
        }
#endif
    }

    /// <summary>PC 시뮬레이터 입력 기준을 라이터 해제 직전의 손 위치에 맞춥니다.</summary>
    internal static bool RebaseHandPoseAfterRelease(Transform wrist)
    {
#if UNITY_EDITOR
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null || !owner.isActiveAndEnabled || wrist == null ||
            IsPhysicalXRDeviceActive() || owner.trackingOrigin == null || owner.playArea == null)
            return false;

        if (wrist == owner.leftHandPoseAnchor)
            return owner.RebaseSimulatedHandPose(false, wrist.position);

        if (wrist == owner.rightHandPoseAnchor)
            return owner.RebaseSimulatedHandPose(true, wrist.position);
#endif
        return false;
    }

    /// <summary>손 표시를 복원해도 되는지 확인하도록 재기준화 대기 상태를 반환합니다.</summary>
    internal static bool IsHandPoseRebasePending(Transform wrist)
    {
#if UNITY_EDITOR
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null || !owner.isActiveAndEnabled || wrist == null)
            return false;

        if (wrist == owner.leftHandPoseAnchor)
            return owner.leftHandRebasePending;

        if (wrist == owner.rightHandPoseAnchor)
            return owner.rightHandRebasePending;
#endif
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterPositionProcessor()
    {
        InputSystem.RegisterProcessor<PcSimulatorHandPositionProcessor>();
    }

    private void Start()
    {
#if UNITY_EDITOR
        simulator = XRDeviceSimulator.instance;
        if (IsPhysicalXRDeviceActive())
        {
            SwitchToPhysicalXr();
            return;
        }

        GameObject trackingOriginObject = GameObject.Find("XRRig");
        trackingOrigin = trackingOriginObject != null ? trackingOriginObject.transform : null;
        if (simulator == null || playArea == null || viewCamera == null || trackingOrigin == null)
        {
            Debug.LogWarning("PC 손 입력을 시작하지 못했습니다. XR Device Simulator, XRRig, BoxCollider, 카메라 참조를 확인하세요.", this);
            enabled = false;
            return;
        }

        activeInstance = this;
        InitializeHandCollisionLandmarks();
        if (useCoffinRestPose)
        {
            leftOriginalRestPose = PlaceRestArm(false, leftRestArmRoot, leftHandPoseAnchor, leftRestPositionInCoffin);
            rightOriginalRestPose = PlaceRestArm(true, rightRestArmRoot, rightHandPoseAnchor, rightRestPositionInCoffin);
            previousHandPositionsInitialized = false;
        }

        leftAnchorInputPosition = leftHandPoseAnchor != null
            ? trackingOrigin.InverseTransformPoint(leftHandPoseAnchor.position)
            : Vector3.zero;
        rightAnchorInputPosition = rightHandPoseAnchor != null
            ? trackingOrigin.InverseTransformPoint(rightHandPoseAnchor.position)
            : Vector3.zero;
        if (leftHandPoseAnchor != null)
        {
            leftSourcePoseWorldPosition = leftHandPoseAnchor.position;
            leftSourcePoseAvailable = true;
        }

        if (rightHandPoseAnchor != null)
        {
            rightSourcePoseWorldPosition = rightHandPoseAnchor.position;
            rightSourcePoseAvailable = true;
        }

        DisableConflictingSimulatorPoseInputs();
        ApplyPcHandRendererBounds();
        CaptureWristRotations();
        ApplyPcNearClipPlane();
        CreateCameraLookPivot();
        // 누워서 깨어나므로 처음엔 관 뚜껑을 올려다봅니다(step13). 타이틀에서 마우스를 움직였어도 눈을 뜰 때 다시 맞춥니다.
        ResetToLyingView();
        lyingFlow = FindAnyObjectByType<GameFlowManager>();
        if (lyingFlow != null)
            lyingFlow.StateChanged += OnLyingFlowStateChanged;
        previousCursorLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        cursorOverridden = true;
#endif
    }

#if UNITY_EDITOR
    private RestArmPose PlaceRestArm(bool rightHand, Transform armRoot, Transform wrist, Vector3 positionInCoffin)
    {
        if (armRoot == null || wrist == null || armRoot == wrist || !wrist.IsChildOf(armRoot))
        {
            Debug.LogWarning("PC 시작 손 자세가 적용되지 않았습니다. 손목의 상위 팔 뼈를 연결하세요.", this);
            return default;
        }

        var originalPose = new RestArmPose(armRoot, wrist);
        Vector3 target = playArea.transform.TransformPoint(positionInCoffin);
        // 손목만 밀지 않고 팔 계층을 함께 옮겨 시작 자세의 팔 길이를 유지합니다.
        armRoot.position += target - wrist.position;
        Vector3 safePosition = ClampHandPoseToCoffin(rightHand, wrist.position);
        armRoot.position += safePosition - wrist.position;
        return originalPose;
    }

    private void RestoreCoffinRestPose()
    {
        leftOriginalRestPose.Restore();
        rightOriginalRestPose.Restore();
        leftOriginalRestPose = default;
        rightOriginalRestPose = default;
    }

    private void OnEnable()
    {
        releaseCameraDiagnosticLogCount = 0;
        VG_Controller.OnPostUpdate.AddListener(ApplyHandOffsetsAfterVirtualGrasp);
    }

    private void LateUpdate()
    {
        if (IsPhysicalXRDeviceActive())
        {
            SwitchToPhysicalXr();
            return;
        }

        UpdateWristRotations();
        UpdateHandMovement();
        ApplyHandOffsetsToWristAnchors("LateUpdate.AfterMovement");
        ResolveHandCollisions();
        ApplyHandOffsetsToWristAnchors("LateUpdate.AfterCollision");
        RotateCamera();
    }

    internal static Vector3 ProcessPosition(bool rightHand, Vector3 trackingPosition, InputControl control)
    {
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null || !owner.isActiveAndEnabled || IsPhysicalXRDeviceActive() ||
            !(control?.device is XRSimulatedController))
            return trackingPosition;

        return owner.ProcessHandPosition(rightHand, trackingPosition);
    }

    private Vector3 ProcessHandPosition(bool rightHand, Vector3 trackingPosition)
    {
        ref Vector3 anchorInputPosition = ref (rightHand ? ref rightAnchorInputPosition : ref leftAnchorInputPosition);
        ref Vector3 initialInputOffset = ref (rightHand ? ref rightInitialInputOffset : ref leftInitialInputOffset);
        ref bool poseInitialized = ref (rightHand ? ref rightPoseInitialized : ref leftPoseInitialized);
        ref Vector3 lastTrackingPosition = ref (rightHand ? ref rightLastTrackingPosition : ref leftLastTrackingPosition);
        ref bool trackingPositionAvailable = ref (rightHand ? ref rightTrackingPositionAvailable : ref leftTrackingPositionAvailable);
        ref Vector3 movementOffset = ref (rightHand ? ref rightMovementOffset : ref leftMovementOffset);
        ref Vector3 collisionOffset = ref (rightHand ? ref rightCollisionOffset : ref leftCollisionOffset);
        ref Vector3 pendingRebaseWorldPosition = ref (rightHand ? ref rightPendingRebaseWorldPosition : ref leftPendingRebaseWorldPosition);
        ref bool handRebasePending = ref (rightHand ? ref rightHandRebasePending : ref leftHandRebasePending);
        ref int inputPoseDiagnosticLogCount = ref (rightHand
            ? ref rightHandInputPoseDiagnosticLogCount
            : ref leftHandInputPoseDiagnosticLogCount);
        ref Vector3 lastInputPoseDiagnosticWorldPosition = ref (rightHand
            ? ref rightLastInputPoseDiagnosticWorldPosition
            : ref leftLastInputPoseDiagnosticWorldPosition);
        ref bool inputPoseDiagnosticInitialized = ref (rightHand
            ? ref rightInputPoseDiagnosticInitialized
            : ref leftInputPoseDiagnosticInitialized);
        Vector3 trackingDelta = trackingPositionAvailable ? trackingPosition - lastTrackingPosition : Vector3.zero;

        if (rightHand)
        {
            rightLastTrackingPosition = trackingPosition;
            rightTrackingPositionAvailable = true;
        }
        else
        {
            leftLastTrackingPosition = trackingPosition;
            leftTrackingPositionAvailable = true;
        }

        Vector3 appliedOffsetWorld = playArea.transform.TransformVector(movementOffset + collisionOffset);
        bool consumedPendingRebase = false;
        if (handRebasePending)
        {
            // 캐시된 마지막 포즈가 아니라 지금 도착한 새 추적 포즈를 해제 위치에 맞춥니다.
            Vector3 sourcePoseWorldPosition = pendingRebaseWorldPosition - appliedOffsetWorld;
            Vector3 sourcePoseTrackingOriginPosition = trackingOrigin.InverseTransformPoint(sourcePoseWorldPosition);
            initialInputOffset = sourcePoseTrackingOriginPosition - trackingPosition;
            poseInitialized = true;

            if (rightHand)
            {
                rightFilteredSourcePoseWorldPosition = sourcePoseWorldPosition;
                rightFilteredSourcePoseTime = Time.unscaledTime;
                rightFilteredSourcePoseInitialized = true;
                rightSourcePoseAvailable = false;
            }
            else
            {
                leftFilteredSourcePoseWorldPosition = sourcePoseWorldPosition;
                leftFilteredSourcePoseTime = Time.unscaledTime;
                leftFilteredSourcePoseInitialized = true;
                leftSourcePoseAvailable = false;
            }

            handRebasePending = false;
            consumedPendingRebase = true;
        }

        if (!poseInitialized)
        {
            Transform poseAnchor = rightHand ? rightHandPoseAnchor : leftHandPoseAnchor;
            if (poseAnchor != null)
                initialInputOffset = anchorInputPosition - trackingPosition;

            poseInitialized = true;
        }

        // 추적 기준은 관 경계나 키보드 보정을 적용하기 전의 위치로 유지합니다.
        Vector3 requestedSourcePoseWorldPosition = trackingOrigin.TransformPoint(trackingPosition + initialInputOffset);
        Vector3 acceptedSourcePoseWorldPosition = LimitSimulatedHandPoseStep(rightHand, requestedSourcePoseWorldPosition);
        Vector3 requestedWorldPosition = acceptedSourcePoseWorldPosition + appliedOffsetWorld;
        Vector3 clampedWorldPosition = ClampHandPoseToCoffin(rightHand, requestedWorldPosition);

#if UNITY_EDITOR
        Collider[] heldColliders = rightHand ? rightHeldObjectBoundaryColliders : leftHeldObjectBoundaryColliders;
        bool heldObjectRegistered = heldColliders != null && heldColliders.Length > 0;
        bool poseChangedEnough = !inputPoseDiagnosticInitialized ||
            trackingDelta.magnitude >= HandInputPoseDiagnosticThreshold ||
            Vector3.Distance(lastInputPoseDiagnosticWorldPosition, requestedWorldPosition) >= HandInputPoseDiagnosticThreshold;
        if (inputPoseDiagnosticLogCount < MaxHandInputPoseDiagnosticLogsPerHand &&
            (consumedPendingRebase || (heldObjectRegistered && poseChangedEnough)))
        {
            Debug.Log($"[PC 손 입력 포즈 추적] 손={(rightHand ? "오른손" : "왼손")}, " +
                $"재기준화소비={consumedPendingRebase}, 파지경계등록={heldObjectRegistered}, " +
                $"원시추적={trackingPosition:F4}, 원시변화={trackingDelta:F4}, " +
                $"초기오프셋={initialInputOffset:F4}, 요청월드={requestedWorldPosition:F4}, " +
                $"경계월드={clampedWorldPosition:F4}, " +
                $"추적기준월드={acceptedSourcePoseWorldPosition:F4}, 적용오프셋월드={appliedOffsetWorld:F4}, " +
                $"키보드오프셋={movementOffset:F4}, 충돌오프셋={collisionOffset:F4}, " +
                $"추적원점위치={trackingOrigin.position:F4}, 재기준화목표={pendingRebaseWorldPosition:F4}, " +
                $"프레임={Time.frameCount}", this);
            inputPoseDiagnosticLogCount++;
        }

        lastInputPoseDiagnosticWorldPosition = requestedWorldPosition;
        inputPoseDiagnosticInitialized = true;
#endif

        // VirtualGrasp에는 최종 위치를 넘기고, 다음 갱신에는 보정 전 기준 위치를 재사용합니다.
        if (rightHand)
        {
            rightSourcePoseWorldPosition = acceptedSourcePoseWorldPosition;
            rightSourcePoseAvailable = true;
        }
        else
        {
            leftSourcePoseWorldPosition = acceptedSourcePoseWorldPosition;
            leftSourcePoseAvailable = true;
        }

        return trackingOrigin.InverseTransformPoint(clampedWorldPosition);
    }

    private bool RebaseSimulatedHandPose(bool rightHand, Vector3 currentWristWorldPosition)
    {
        if (trackingOrigin == null || playArea == null)
            return false;

        // 캐시된 이전 샘플에 오프셋을 맞추지 않고 다음 새 입력 샘플에서 재기준화합니다.
#if UNITY_EDITOR
        ref int inputPoseDiagnosticLogCount = ref (rightHand
            ? ref rightHandInputPoseDiagnosticLogCount
            : ref leftHandInputPoseDiagnosticLogCount);
        ref Vector3 lastTrackingPosition = ref (rightHand
            ? ref rightLastTrackingPosition
            : ref leftLastTrackingPosition);
        ref bool trackingPositionAvailable = ref (rightHand
            ? ref rightTrackingPositionAvailable
            : ref leftTrackingPositionAvailable);
        if (inputPoseDiagnosticLogCount < MaxHandInputPoseDiagnosticLogsPerHand)
        {
            Transform viewTransform = viewCamera != null ? viewCamera.transform : null;
            string lastTracking = trackingPositionAvailable ? lastTrackingPosition.ToString("F4") : "없음";
            string viewPosition = viewTransform != null ? viewTransform.position.ToString("F4") : "없음";
            Debug.Log($"[PC 손 재기준화 예약] 손={(rightHand ? "오른손" : "왼손")}, " +
                $"손목목표={currentWristWorldPosition:F4}, 이전원시추적={lastTracking}, " +
                $"이전추적있음={trackingPositionAvailable}, 추적원점={trackingOrigin.position:F4}, " +
                $"시점={viewPosition}, 키보드오프셋={(rightHand ? rightMovementOffset : leftMovementOffset):F4}, " +
                $"충돌오프셋={(rightHand ? rightCollisionOffset : leftCollisionOffset):F4}, 프레임={Time.frameCount}", this);
            inputPoseDiagnosticLogCount++;
        }
#endif
        if (rightHand)
        {
            rightPendingRebaseWorldPosition = currentWristWorldPosition;
            rightHandRebasePending = true;
            rightSourcePoseAvailable = false;
        }
        else
        {
            leftPendingRebaseWorldPosition = currentWristWorldPosition;
            leftHandRebasePending = true;
            leftSourcePoseAvailable = false;
        }

        return true;
    }

    private Vector3 LimitSimulatedHandPoseStep(bool rightHand, Vector3 requestedWorldPosition)
    {
        ref Vector3 acceptedPosition = ref (rightHand
            ? ref rightFilteredSourcePoseWorldPosition
            : ref leftFilteredSourcePoseWorldPosition);
        ref float lastSampleTime = ref (rightHand
            ? ref rightFilteredSourcePoseTime
            : ref leftFilteredSourcePoseTime);
        ref bool initialized = ref (rightHand
            ? ref rightFilteredSourcePoseInitialized
            : ref leftFilteredSourcePoseInitialized);

        float currentTime = Time.unscaledTime;
        if (!initialized)
        {
            acceptedPosition = requestedWorldPosition;
            lastSampleTime = currentTime;
            initialized = true;
            return acceptedPosition;
        }

        float elapsed = currentTime - lastSampleTime;
        if (elapsed <= 0f)
            return acceptedPosition;

        float maximumStep = simulatedHandMaxSpeed * elapsed;
        acceptedPosition = Vector3.MoveTowards(acceptedPosition, requestedWorldPosition, maximumStep);
        lastSampleTime = currentTime;
        return acceptedPosition;
    }

    private void ApplyHandOffsetsAfterVirtualGrasp()
    {
        ApplyHandOffsetsToWristAnchors("VirtualGrasp.OnPostUpdate");
    }

    private void ApplyHandOffsetsToWristAnchors(string phase)
    {
        if (!isActiveAndEnabled || IsPhysicalXRDeviceActive() || playArea == null)
            return;

        ApplyHandOffsetToWristAnchor(false, phase);
        ApplyHandOffsetToWristAnchor(true, phase);
    }

    private void ApplyHandOffsetToWristAnchor(bool rightHand, string phase)
    {
        Transform wrist = rightHand ? rightHandPoseAnchor : leftHandPoseAnchor;
        if (wrist == null)
            return;

        Vector3 wristBefore = wrist.position;

        ref Vector3 movementOffset = ref (rightHand ? ref rightMovementOffset : ref leftMovementOffset);
        ref Vector3 collisionOffset = ref (rightHand ? ref rightCollisionOffset : ref leftCollisionOffset);
        ref Vector3 sourcePoseWorldPosition = ref (rightHand
            ? ref rightSourcePoseWorldPosition
            : ref leftSourcePoseWorldPosition);
        ref Vector3 appliedOffsetWorld = ref (rightHand ? ref rightAppliedOffsetWorld : ref leftAppliedOffsetWorld);
        bool sourcePoseAvailable = rightHand ? rightSourcePoseAvailable : leftSourcePoseAvailable;
        Vector3 requestedOffset = movementOffset + collisionOffset;
        bool handRebasePending = rightHand ? rightHandRebasePending : leftHandRebasePending;
        Vector3 baseWorldPosition = sourcePoseAvailable
            ? sourcePoseWorldPosition
            : wrist.position - appliedOffsetWorld;

        if (handRebasePending)
        {
            // 새 입력 샘플이 오기 전에도 해제 위치를 보존합니다.
            Vector3 pendingPosition = rightHand ? rightPendingRebaseWorldPosition : leftPendingRebaseWorldPosition;
            baseWorldPosition = pendingPosition - playArea.transform.TransformVector(requestedOffset);
        }

        Vector3 desiredWorldPosition = baseWorldPosition + playArea.transform.TransformVector(requestedOffset);
        Vector3 clampedWorldPosition = ClampHandPoseToCoffin(rightHand, desiredWorldPosition);

        // 시작 손 자세가 장애물(양철통)과 겹치면, 사용자가 키로 손을 움직이기 전까지는 겹친 만큼 시작 위치 자체를 옮깁니다.
        // 그러지 않으면 매 프레임 손이 통을 미는 것으로 계산되어 통이 계속 기울어 있습니다.
        if (resolveRestOverlap && blockObstacles && !(rightHand ? rightHandMovedByUser : leftHandMovedByUser))
        {
            Vector3 obstaclePart = clampedWorldPosition - ClampHandPoseToCoffinBox(rightHand, desiredWorldPosition);
            if (obstaclePart.sqrMagnitude > 1e-8f)
            {
                movementOffset += playArea.transform.InverseTransformVector(obstaclePart);
                if (obstaclePart.sqrMagnitude > 0.0001f)
                    Debug.Log($"[통 막기] PC 시작 {(rightHand ? "오른손" : "왼손")} 자세가 양철통과 겹쳐 시작 위치를 {obstaclePart.magnitude * 100f:F1}cm 옮겼습니다.", this);
            }
        }

        Vector3 requestedWorldMove = desiredWorldPosition - wristBefore;
        Vector3 boundaryCorrection = clampedWorldPosition - desiredWorldPosition;
        Vector3 actualWorldMove = clampedWorldPosition - wristBefore;

        Vector3 appliedLocalOffset = playArea.transform.InverseTransformVector(clampedWorldPosition - baseWorldPosition);

#if UNITY_EDITOR
        Collider[] registeredHeldColliders = rightHand
            ? rightHeldObjectBoundaryColliders
            : leftHeldObjectBoundaryColliders;
        if (registeredHeldColliders != null && registeredHeldColliders.Length > 0 &&
            handBoundaryDiagnosticLogCount < MaxHandBoundaryDiagnosticLogs &&
            (requestedWorldMove.magnitude >= HandBoundaryDiagnosticMoveThreshold ||
             actualWorldMove.magnitude >= HandBoundaryDiagnosticMoveThreshold ||
             boundaryCorrection.magnitude >= HandBoundaryDiagnosticCorrectionThreshold))
        {
            string heldBounds = DescribeHeldObjectBounds(rightHand);
            Debug.Log($"[PC 손 경계 추적] 단계={phase}, 손={(rightHand ? "오른손" : "왼손")}, " +
                $"기준포즈있음={sourcePoseAvailable}, 손목전={wristBefore:F3}, 기준={baseWorldPosition:F3}, " +
                $"입력오프셋={movementOffset:F3}, 충돌오프셋={collisionOffset:F3}, 요청={desiredWorldPosition:F3}, " +
                $"요청이동={requestedWorldMove:F3}, 경계결과={clampedWorldPosition:F3}, 실제이동={actualWorldMove:F3}, " +
                $"경계보정={boundaryCorrection:F3}, 적용오프셋={appliedLocalOffset:F3}, " +
                $"관스케일={playArea.transform.lossyScale:F3}, 포함라이터={heldBounds}", this);
            handBoundaryDiagnosticLogCount++;
        }
#endif

        // 경계에서 막힌 만큼만 입력 오프셋에 반영해, 키를 계속 눌러도 벽에 닿은 뒤 튀지 않게 합니다.
        // 키 입력을 계산하는 단계에서만 오프셋을 갱신합니다.
        if (sourcePoseAvailable && !handRebasePending && phase == "LateUpdate.AfterMovement")
            movementOffset = appliedLocalOffset - collisionOffset;
        wrist.position = clampedWorldPosition;
        appliedOffsetWorld = clampedWorldPosition - baseWorldPosition;

    }

#if UNITY_EDITOR
    private string DescribeHeldObjectBounds(bool rightHand)
    {
        Collider[] colliders = rightHand
            ? rightHeldObjectBoundaryColliders
            : leftHeldObjectBoundaryColliders;
        if (colliders == null || colliders.Length == 0)
            return "없음";

        string description = string.Empty;
        foreach (Collider heldCollider in colliders)
        {
            if (heldCollider == null || !heldCollider.enabled || !heldCollider.gameObject.activeInHierarchy)
                continue;

            Bounds bounds = heldCollider.bounds;
            if (description.Length > 0)
                description += "; ";
            description += $"{heldCollider.name}:중심={bounds.center:F3},크기={bounds.size:F3}";
        }

        return description.Length > 0 ? description : "활성 Collider 없음";
    }
#endif

    private void RestoreAppliedHandOffsets()
    {
        RestoreAppliedHandOffset(leftHandPoseAnchor, leftSourcePoseWorldPosition,
            leftSourcePoseAvailable, leftAppliedOffsetWorld);
        RestoreAppliedHandOffset(rightHandPoseAnchor, rightSourcePoseWorldPosition,
            rightSourcePoseAvailable, rightAppliedOffsetWorld);

        leftMovementOffset = Vector3.zero;
        rightMovementOffset = Vector3.zero;
        leftHandMovedByUser = false;
        rightHandMovedByUser = false;
        leftCollisionOffset = Vector3.zero;
        rightCollisionOffset = Vector3.zero;
        leftAppliedOffsetWorld = Vector3.zero;
        rightAppliedOffsetWorld = Vector3.zero;
        leftSourcePoseAvailable = false;
        rightSourcePoseAvailable = false;
    }

    private static void RestoreAppliedHandOffset(Transform wrist, Vector3 sourcePoseWorldPosition,
        bool sourcePoseAvailable, Vector3 appliedOffsetWorld)
    {
        if (wrist == null)
            return;

        wrist.position = sourcePoseAvailable
            ? sourcePoseWorldPosition
            : wrist.position - appliedOffsetWorld;
    }

    private void UpdateHandMovement()
    {
        Keyboard keyboard = Keyboard.current;
        // 타이틀 메뉴가 떠 있으면 방향키는 메뉴 고르기에 쓰므로 손을 옮기지 않습니다.
        if (keyboard == null || TitleMenu.BlocksHandInput)
            return;

        Transform playAreaTransform = playArea != null ? playArea.transform : null;
        Vector3 leftWorldInput = ReadHandMovementKeys(false, keyboard, playAreaTransform);
        Vector3 rightWorldInput = ReadHandMovementKeys(true, keyboard, playAreaTransform);
        if (leftWorldInput.sqrMagnitude > 1f)
            leftWorldInput.Normalize();
        if (rightWorldInput.sqrMagnitude > 1f)
            rightWorldInput.Normalize();

        float distance = handMoveSpeed * Time.unscaledDeltaTime;
        Vector3 leftLocalDelta = playArea != null
            ? playArea.transform.InverseTransformVector(leftWorldInput) * distance
            : Vector3.zero;
        Vector3 rightLocalDelta = playArea != null
            ? playArea.transform.InverseTransformVector(rightWorldInput) * distance
            : Vector3.zero;
        if (!Application.isFocused || keyboard.rightShiftKey.isPressed || playArea == null)
            return;

        ApplyHandMovementDelta(false, leftLocalDelta);
        ApplyHandMovementDelta(true, rightLocalDelta);

    }

    private void ApplyHandMovementDelta(bool rightHand, Vector3 localDelta)
    {
        if (localDelta.sqrMagnitude <= 0f)
            return;

        if (rightHand)
        {
            rightMovementOffset += localDelta;
            rightHandMovedByUser = true;
        }
        else
        {
            leftMovementOffset += localDelta;
            leftHandMovedByUser = true;
        }
    }

    private void CaptureWristRotations()
    {
        if (leftHandPoseAnchor != null)
        {
            originalLeftWristLocalRotation = leftHandPoseAnchor.localRotation;
            leftWristRotationCaptured = true;
        }

        if (rightHandPoseAnchor != null)
        {
            originalRightWristLocalRotation = rightHandPoseAnchor.localRotation;
            rightWristRotationCaptured = true;
        }
    }

    private void RestoreWristRotations()
    {
        if (leftWristRotationCaptured && leftHandPoseAnchor != null)
            leftHandPoseAnchor.localRotation = originalLeftWristLocalRotation;

        if (rightWristRotationCaptured && rightHandPoseAnchor != null)
            rightHandPoseAnchor.localRotation = originalRightWristLocalRotation;

        leftWristRotationCaptured = false;
        rightWristRotationCaptured = false;
    }

    private void InitializeHandCollisionLandmarks()
    {
        if (leftHandPoseAnchor == null || rightHandPoseAnchor == null)
            return;

        leftHandCollisionProxies = BuildHandCollisionProxies(leftHandPoseAnchor, "_L");
        rightHandCollisionProxies = BuildHandCollisionProxies(rightHandPoseAnchor, "_R");
        handCollisionLandmarksAvailable = leftHandCollisionProxies != null && rightHandCollisionProxies != null;

        if (handCollisionLandmarksAvailable)
        {
            previousLeftHandPosition = leftHandPoseAnchor.position;
            previousRightHandPosition = rightHandPoseAnchor.position;
            previousHandPositionsInitialized = true;
        }

        if (!handCollisionLandmarksAvailable)
            Debug.LogWarning("양손 충돌 기준 뼈를 찾지 못했습니다. 손 프리팹의 손가락 뼈 계층을 확인하세요.", this);
    }

    private CapsuleProxy[] BuildHandCollisionProxies(Transform wrist, string sideSuffix)
    {
        List<CapsuleProxy> proxies = new List<CapsuleProxy>(16);
        Transform indexBase = FindDescendant(wrist, "IndexA" + sideSuffix);
        Transform pinkyBase = FindDescendant(wrist, "PinkyA" + sideSuffix);
        if (indexBase == null || pinkyBase == null)
            return null;

        proxies.Add(new CapsuleProxy(indexBase, pinkyBase, palmCollisionRadius));

        bool allFingerBonesFound =
            AddFingerProxies(proxies, wrist, sideSuffix, "Index", fingerCollisionRadius) &&
            AddFingerProxies(proxies, wrist, sideSuffix, "Middle", fingerCollisionRadius) &&
            AddFingerProxies(proxies, wrist, sideSuffix, "Pinky", fingerCollisionRadius) &&
            AddFingerProxies(proxies, wrist, sideSuffix, "Ring", fingerCollisionRadius) &&
            AddFingerProxies(proxies, wrist, sideSuffix, "Thumb", fingerCollisionRadius);

        return allFingerBonesFound ? proxies.ToArray() : null;
    }

    private static bool AddFingerProxies(List<CapsuleProxy> proxies, Transform wrist, string sideSuffix,
        string fingerName, float radius)
    {
        Transform segmentA = FindDescendant(wrist, fingerName + "A" + sideSuffix);
        Transform segmentB = FindDescendant(wrist, fingerName + "B" + sideSuffix);
        Transform segmentC = FindDescendant(wrist, fingerName + "C" + sideSuffix);
        Transform fingertip = FindDescendant(wrist, fingerName + "C" + sideSuffix + "_end");
        if (segmentA == null || segmentB == null || segmentC == null || fingertip == null)
            return false;

        proxies.Add(new CapsuleProxy(segmentA, segmentB, radius));
        proxies.Add(new CapsuleProxy(segmentB, segmentC, radius));
        proxies.Add(new CapsuleProxy(segmentC, fingertip, radius));
        return true;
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

    private void ResolveHandCollisions()
    {
        if (!handCollisionLandmarksAvailable || playArea == null ||
            leftHandPoseAnchor == null || rightHandPoseAnchor == null)
            return;

        Vector3 leftStartPosition = leftHandPoseAnchor.position;
        Vector3 rightStartPosition = rightHandPoseAnchor.position;
        Vector3 previousSeparation = previousHandPositionsInitialized
            ? previousLeftHandPosition - previousRightHandPosition
            : leftStartPosition - rightStartPosition;
        if (previousSeparation.sqrMagnitude < 0.0001f)
            previousSeparation = Vector3.right;
        else
            previousSeparation.Normalize();

        Vector3 leftCorrectionTotal = Vector3.zero;
        Vector3 rightCorrectionTotal = Vector3.zero;

        // 손목 Transform은 직접 변경하지 않고, 다음 XR 입력 포즈에 적용할 보정량만 계산합니다.
        for (int iteration = 0; iteration < handCollisionIterations; iteration++)
        {
            Vector3 accumulatedSeparation = Vector3.zero;
            float deepestPenetration = 0f;
            Vector3 leftCenter = leftStartPosition + leftCorrectionTotal;
            Vector3 rightCenter = rightStartPosition + rightCorrectionTotal;
            foreach (CapsuleProxy leftProxy in leftHandCollisionProxies)
            {
                foreach (CapsuleProxy rightProxy in rightHandCollisionProxies)
                {
                    if (TryGetCapsuleSeparation(
                        leftProxy.start.position + leftCorrectionTotal,
                        leftProxy.end.position + leftCorrectionTotal,
                        rightProxy.start.position + rightCorrectionTotal,
                        rightProxy.end.position + rightCorrectionTotal,
                        leftCenter, rightCenter, leftProxy.radius + rightProxy.radius, previousSeparation,
                        out Vector3 direction, out float penetration))
                    {
                        accumulatedSeparation += direction * penetration;
                        deepestPenetration = Mathf.Max(deepestPenetration, penetration);
                    }
                }
            }

            if (deepestPenetration <= 0f)
                break;

            Vector3 correctionDirection = accumulatedSeparation.sqrMagnitude > 0.000001f
                ? accumulatedSeparation.normalized
                : previousSeparation;
            Vector3 leftCorrection = correctionDirection * (deepestPenetration * 0.5f);
            Vector3 rightCorrection = -leftCorrection;

            Vector3 desiredLeftPosition = leftStartPosition + leftCorrectionTotal + leftCorrection;
            Vector3 desiredRightPosition = rightStartPosition + rightCorrectionTotal + rightCorrection;
            leftCorrectionTotal = ClampHandPoseToCoffin(false, desiredLeftPosition) - leftStartPosition;
            rightCorrectionTotal = ClampHandPoseToCoffin(true, desiredRightPosition) - rightStartPosition;
        }

        leftCollisionOffset += playArea.transform.InverseTransformVector(leftCorrectionTotal);
        rightCollisionOffset += playArea.transform.InverseTransformVector(rightCorrectionTotal);
        previousLeftHandPosition = leftStartPosition + leftCorrectionTotal;
        previousRightHandPosition = rightStartPosition + rightCorrectionTotal;
        previousHandPositionsInitialized = true;

    }

    private bool TryGetCapsuleSeparation(Vector3 leftStart, Vector3 leftEnd, Vector3 rightStart,
        Vector3 rightEnd, Vector3 leftHandPosition, Vector3 rightHandPosition,
        float minimumDistance, Vector3 previousSeparation,
        out Vector3 direction, out float penetration)
    {
        ClosestPointsOnSegments(leftStart, leftEnd, rightStart, rightEnd, out Vector3 leftPoint, out Vector3 rightPoint);
        Vector3 separation = leftPoint - rightPoint;
        float distance = separation.magnitude;
        if (distance >= minimumDistance)
        {
            direction = Vector3.zero;
            penetration = 0f;
            return false;
        }

        Vector3 handSeparation = leftHandPosition - rightHandPosition;
        bool handsCrossed = Vector3.Dot(handSeparation, previousSeparation) < 0f;
        if (handsCrossed)
        {
            // 겹친 뒤 최근접 방향이 뒤집혀도 직전의 좌우 순서를 유지합니다.
            direction = previousSeparation;
        }
        else if (distance > 0.0001f)
        {
            direction = separation / distance;
        }
        else
        {
            direction = previousSeparation;
        }

        penetration = minimumDistance - distance;
        return true;
    }

    private Vector3 ClampHandToPlayArea(Vector3 localPosition)
    {
        Vector3 allowedHalfSize = Vector3.Max(Vector3.zero,
            playArea.size * 0.5f - Vector3.one * boundaryMargin);
        Vector3 minimum = playArea.center - allowedHalfSize;
        Vector3 maximum = playArea.center + allowedHalfSize;
        return new Vector3(
            Mathf.Clamp(localPosition.x, minimum.x, maximum.x),
            Mathf.Clamp(localPosition.y, minimum.y, maximum.y),
            Mathf.Clamp(localPosition.z, minimum.z, maximum.z));
    }

    /// <summary>관 안쪽 경계로 막은 뒤, 양철통 같은 장애물(HandBlockers)에도 손·든 물체가 들어가지 않게 표면에서 멈춥니다.</summary>
    private Vector3 ClampHandPoseToCoffin(bool rightHand, Vector3 desiredWristPosition)
    {
        Vector3 result = ClampHandPoseToCoffinBox(rightHand, desiredWristPosition);
        Transform wrist = rightHand ? rightHandPoseAnchor : leftHandPoseAnchor;
        if (!blockObstacles || wrist == null || !HandBlockers.HasVolumes)
            return result;

        for (int i = 0; i < 2; i++)
        {
            Vector3 push = HandBlockers.ComputeHandPush(wrist, rightHand, wrist.position, result);
            if (push == Vector3.zero)
                break;
            result = ClampHandPoseToCoffinBox(rightHand, result + push);
        }

        return result;
    }

    private Vector3 ClampHandPoseToCoffinBox(bool rightHand, Vector3 desiredWristPosition)
    {
        if (playArea == null)
            return desiredWristPosition;

        Vector3 targetLocalPosition = playArea.transform.InverseTransformPoint(desiredWristPosition);
        Vector3 allowedHalfSize = Vector3.Max(Vector3.zero,
            playArea.size * 0.5f - Vector3.one * boundaryMargin);
        Vector3 minimum = playArea.center - allowedHalfSize;
        Vector3 maximum = playArea.center + allowedHalfSize;

        Transform wrist = rightHand ? rightHandPoseAnchor : leftHandPoseAnchor;
        CapsuleProxy[] proxies = rightHand ? rightHandCollisionProxies : leftHandCollisionProxies;
        if (wrist == null || proxies == null || proxies.Length == 0)
            return playArea.transform.TransformPoint(ClampHandToPlayArea(targetLocalPosition));

        Vector3 localShift = playArea.transform.InverseTransformVector(desiredWristPosition - wrist.position);
        Vector3 minimumShift = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        Vector3 maximumShift = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

        Transform elbow = wrist.parent;
        if (elbow != null)
        {
            Vector3 forearmClearance = GetLocalClearance(forearmBoundaryRadius + handBoundaryClearance);
            // 팔꿈치는 PC 입력에서 고정되어 있으므로 손목과 같은 이동량을 적용하지 않습니다.
            // 팔뚝 여유는 실제로 움직이는 손목 끝점에만 적용합니다.
            AccumulateHandBoundaryShift(playArea.transform, wrist.position, localShift, forearmClearance,
                minimum, maximum, ref minimumShift, ref maximumShift);
        }

        AccumulateHandBoundaryShift(playArea.transform, wrist.position, localShift,
            GetLocalClearance(palmCollisionRadius + handBoundaryClearance), minimum, maximum,
            ref minimumShift, ref maximumShift);

        foreach (CapsuleProxy proxy in proxies)
        {
            float radius = proxy.radius + handBoundaryClearance;
            Vector3 localClearance = GetLocalClearance(radius);
            AccumulateHandBoundaryShift(playArea.transform, proxy.start.position, localShift, localClearance,
                minimum, maximum, ref minimumShift, ref maximumShift);
            AccumulateHandBoundaryShift(playArea.transform, proxy.end.position, localShift, localClearance,
                minimum, maximum, ref minimumShift, ref maximumShift);
        }

        Collider[] heldObjectColliders = rightHand
            ? rightHeldObjectBoundaryColliders
            : leftHeldObjectBoundaryColliders;
        if (heldObjectColliders != null)
        {
            Vector3 heldLiftWorld = rightHand ? rightHeldObjectLiftWorld : leftHeldObjectLiftWorld;
            Vector3 heldWristWorld = rightHand ? rightHeldObjectWristWorld : leftHeldObjectWristWorld;
            // 물체의 마지막 적용 위치는 그 시점의 손목을 기준으로 이동해야 합니다.
            Vector3 heldLocalShift = playArea.transform.InverseTransformVector(desiredWristPosition - heldWristWorld);
            foreach (Collider heldCollider in heldObjectColliders)
            {
                if (heldCollider == null || !heldCollider.enabled || !heldCollider.gameObject.activeInHierarchy)
                    continue;

                Bounds objectBounds = heldCollider.bounds;
                Vector3 minimumCorner = objectBounds.min;
                Vector3 maximumCorner = objectBounds.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 worldCorner = new Vector3(
                        (corner & 1) == 0 ? minimumCorner.x : maximumCorner.x,
                        (corner & 2) == 0 ? minimumCorner.y : maximumCorner.y,
                        (corner & 4) == 0 ? minimumCorner.z : maximumCorner.z);
                    // 라이터 보정은 라이터가 천장 여유를 따로 검사하므로 손목 경계에 되먹이지 않습니다.
                    AccumulateHandBoundaryShift(playArea.transform, worldCorner - heldLiftWorld, heldLocalShift,
                        Vector3.zero, minimum, maximum, ref minimumShift, ref maximumShift);
                }
            }
        }

        Vector3 correction = new Vector3(
            ClampToShiftRange(0f, minimumShift.x, maximumShift.x),
            ClampToShiftRange(0f, minimumShift.y, maximumShift.y),
            ClampToShiftRange(0f, minimumShift.z, maximumShift.z));
        targetLocalPosition += correction;
        return playArea.transform.TransformPoint(ClampHandToPlayArea(targetLocalPosition));
    }

    private Vector3 GetLocalClearance(float worldClearance)
    {
        Vector3 scale = playArea.transform.lossyScale;
        return new Vector3(
            worldClearance / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
            worldClearance / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
            worldClearance / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
    }

    private static void AccumulateHandBoundaryShift(Transform playAreaTransform, Vector3 worldPoint, Vector3 localShift,
        Vector3 localClearance, Vector3 minimum, Vector3 maximum,
        ref Vector3 minimumShift, ref Vector3 maximumShift)
    {
        // 각 관 벽까지 뼈 마디의 반경과 추가 여유가 남도록 손 전체의 이동 가능 구간을 좁힙니다.
        Vector3 localPoint = playAreaTransform.InverseTransformPoint(worldPoint) + localShift;

        minimumShift.x = Mathf.Max(minimumShift.x, minimum.x + localClearance.x - localPoint.x);
        minimumShift.y = Mathf.Max(minimumShift.y, minimum.y + localClearance.y - localPoint.y);
        minimumShift.z = Mathf.Max(minimumShift.z, minimum.z + localClearance.z - localPoint.z);
        maximumShift.x = Mathf.Min(maximumShift.x, maximum.x - localClearance.x - localPoint.x);
        maximumShift.y = Mathf.Min(maximumShift.y, maximum.y - localClearance.y - localPoint.y);
        maximumShift.z = Mathf.Min(maximumShift.z, maximum.z - localClearance.z - localPoint.z);
    }

    private static float ClampToShiftRange(float preferred, float minimum, float maximum)
    {
        if (minimum <= maximum)
            return Mathf.Clamp(preferred, minimum, maximum);

        // 손 포즈가 허용 공간보다 커도 가능한 한 관 내부 중앙에 둡니다.
        return (minimum + maximum) * 0.5f;
    }

    private static void ClosestPointsOnSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2,
        out Vector3 point1, out Vector3 point2)
    {
        Vector3 d1 = q1 - p1;
        Vector3 d2 = q2 - p2;
        Vector3 r = p1 - p2;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s;
        float t;

        if (a <= 0.000001f && e <= 0.000001f)
        {
            point1 = p1;
            point2 = p2;
            return;
        }

        if (a <= 0.000001f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 0.000001f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denominator = a * e - b * b;
                s = denominator != 0f ? Mathf.Clamp01((b * f - c * e) / denominator) : 0f;
                t = (b * s + f) / e;

                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }

        point1 = p1 + d1 * s;
        point2 = p2 + d2 * t;
    }

    private static Vector3 ReadHandMovementKeys(bool rightHand, Keyboard keyboard, Transform playAreaTransform)
    {
        if (keyboard == null || playAreaTransform == null)
            return Vector3.zero;

        float lateralInput;
        float coffinLengthInput;
        float verticalInput;
        if (rightHand)
        {
            lateralInput = (keyboard.rightArrowKey.isPressed ? 1f : 0f) -
                (keyboard.leftArrowKey.isPressed ? 1f : 0f);
            coffinLengthInput = (keyboard.upArrowKey.isPressed ? 1f : 0f) -
                (keyboard.downArrowKey.isPressed ? 1f : 0f);
            verticalInput = (keyboard.periodKey.isPressed ? 1f : 0f) -
                (keyboard.commaKey.isPressed ? 1f : 0f);
        }
        else
        {
            lateralInput = (keyboard.dKey.isPressed ? 1f : 0f) -
                (keyboard.aKey.isPressed ? 1f : 0f);
            coffinLengthInput = (keyboard.wKey.isPressed ? 1f : 0f) -
                (keyboard.sKey.isPressed ? 1f : 0f);
            verticalInput = (keyboard.eKey.isPressed ? 1f : 0f) -
                (keyboard.qKey.isPressed ? 1f : 0f);
        }

        // BoxCollider의 실제 축을 따릅니다. Box.forward는 관 길이, Box.up은 관 내부 위아래입니다.
        return playAreaTransform.right * lateralInput +
            playAreaTransform.forward * coffinLengthInput +
            playAreaTransform.up * verticalInput;
    }

    private void UpdateWristRotations()
    {
        float deltaTime = Time.unscaledDeltaTime;
        Keyboard keyboard = Keyboard.current;
        bool rotationMode = keyboard != null && keyboard.rightShiftKey.isPressed;

        if (rotationMode && Application.isFocused)
        {
            Vector3 leftInput = ReadHandRotationKeys(false, keyboard);
            Vector3 rightInput = ReadHandRotationKeys(true, keyboard);
            if (leftInput.sqrMagnitude > 1f)
                leftInput.Normalize();
            if (rightInput.sqrMagnitude > 1f)
                rightInput.Normalize();

            Vector3 rotationStep = Vector3.one * (handRotationSpeed * deltaTime);
            leftWristRotationTarget = ClampWristRotation(
                leftWristRotationTarget + Vector3.Scale(leftInput, rotationStep));
            rightWristRotationTarget = ClampWristRotation(
                rightWristRotationTarget + Vector3.Scale(rightInput, rotationStep));
        }

        leftWristRotationCurrent = SmoothWristRotation(
            leftWristRotationCurrent, leftWristRotationTarget, ref leftWristRotationVelocity, deltaTime);
        rightWristRotationCurrent = SmoothWristRotation(
            rightWristRotationCurrent, rightWristRotationTarget, ref rightWristRotationVelocity, deltaTime);

        if (leftWristRotationCaptured && leftHandPoseAnchor != null &&
            leftWristRotationCurrent.sqrMagnitude > 0.000001f)
        {
            leftHandPoseAnchor.localRotation = originalLeftWristLocalRotation *
                Quaternion.Euler(leftWristRotationCurrent);
        }

        if (rightWristRotationCaptured && rightHandPoseAnchor != null &&
            rightWristRotationCurrent.sqrMagnitude > 0.000001f)
        {
            rightHandPoseAnchor.localRotation = originalRightWristLocalRotation *
                Quaternion.Euler(rightWristRotationCurrent);
        }
    }

    private static Vector3 ReadHandRotationKeys(bool rightHand, Keyboard keyboard)
    {
        if (keyboard == null)
            return Vector3.zero;

        if (rightHand)
        {
            return new Vector3(
                (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f),
                (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f),
                (keyboard.periodKey.isPressed ? 1f : 0f) - (keyboard.commaKey.isPressed ? 1f : 0f));
        }

        return new Vector3(
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f),
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
            (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f));
    }

    private Vector3 ClampWristRotation(Vector3 angles)
    {
        return new Vector3(
            Mathf.Clamp(angles.x, -wristPitchLimit, wristPitchLimit),
            Mathf.Clamp(angles.y, -wristYawLimit, wristYawLimit),
            Mathf.Clamp(angles.z, -wristRollLimit, wristRollLimit));
    }

    private Vector3 SmoothWristRotation(Vector3 current, Vector3 target, ref Vector3 velocity, float deltaTime)
    {
        if (handRotationSmoothTime <= 0f)
            return target;

        return new Vector3(
            Mathf.SmoothDampAngle(current.x, target.x, ref velocity.x,
                handRotationSmoothTime, Mathf.Infinity, deltaTime),
            Mathf.SmoothDampAngle(current.y, target.y, ref velocity.y,
                handRotationSmoothTime, Mathf.Infinity, deltaTime),
            Mathf.SmoothDampAngle(current.z, target.z, ref velocity.z,
                handRotationSmoothTime, Mathf.Infinity, deltaTime));
    }

    private void RotateCamera()
    {
        bool focused = Application.isFocused;
        if (focused && !wasFocused)
            ignoreMouseFrames = MouseSettleFrames;
        wasFocused = focused;
        if (viewCamera == null || Mouse.current == null || !focused)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            // 자물쇠 번호판이 열려 있으면 마우스로 화살표를 누르므로 커서를 다시 잠그지 않습니다.
            if (Mouse.current.leftButton.wasPressedThisFrame && !CombinationLockPuzzle.CapturesPcPointer)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                ignoreMouseFrames = MouseSettleFrames;
            }

            return;
        }

        bool leftPressed = Mouse.current.leftButton.wasPressedThisFrame;
        bool rightPressed = Mouse.current.rightButton.wasPressedThisFrame;
        bool releaseKeyPressed = keyboard != null && keyboard.fKey.wasPressedThisFrame;
        bool interactionInputPressed = leftPressed || rightPressed || releaseKeyPressed;
        Vector2 delta = Mouse.current.delta.ReadValue();
        if (ignoreMouseFrames > 0)
        {
            ignoreMouseFrames--;
            delta = Vector2.zero;
        }

        Quaternion cameraRotationBefore = cameraLookPivot != null
            ? cameraLookPivot.localRotation
            : viewCamera.transform.localRotation;

        // 파지·해제 입력 프레임의 시점 변화와 손/라이터 위치 변화를 분리합니다.
        if (leftPressed || rightPressed)
        {
#if UNITY_EDITOR
            LogReleaseCameraDiagnostic("마우스 클릭 회전 억제", leftPressed, rightPressed,
                releaseKeyPressed, delta, cameraRotationBefore, cameraRotationBefore);
#endif
            return;
        }

        yaw = Mathf.Clamp(yaw + delta.x * mouseSensitivity, minimumYaw, maximumYaw);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, minimumPitch, maximumPitch);

        smoothedYaw = SmoothHeadAngle(smoothedYaw, yaw, ref yawSmoothVelocity);
        smoothedPitch = SmoothHeadAngle(smoothedPitch, pitch, ref pitchSmoothVelocity);
        ApplyLookRotation();

#if UNITY_EDITOR
        if (interactionInputPressed)
        {
            Quaternion cameraRotationAfter = cameraLookPivot != null
                ? cameraLookPivot.localRotation
                : viewCamera.transform.localRotation;
            LogReleaseCameraDiagnostic("입력 프레임 시점 적용", leftPressed, rightPressed,
                releaseKeyPressed, delta, cameraRotationBefore, cameraRotationAfter);
        }
#endif
    }

#if UNITY_EDITOR
    private void LogReleaseCameraDiagnostic(string stage, bool leftPressed, bool rightPressed,
        bool releaseKeyPressed, Vector2 mouseDelta, Quaternion cameraBefore, Quaternion cameraAfter)
    {
        if (releaseCameraDiagnosticLogCount >= MaxReleaseCameraDiagnosticLogs)
            return;

        Debug.Log($"[PC 파지·해제 시점 추적] 단계={stage}, 프레임={Time.frameCount}, " +
            $"왼쪽클릭={leftPressed}, 오른쪽클릭={rightPressed}, F={releaseKeyPressed}, " +
            $"Game포커스={Application.isFocused}, 커서잠금={Cursor.lockState}, " +
            $"마우스이동={mouseDelta:F2}, 카메라전={cameraBefore.eulerAngles:F2}, " +
            $"카메라후={cameraAfter.eulerAngles:F2}, yaw={yaw:F2}, pitch={pitch:F2}", this);
        releaseCameraDiagnosticLogCount++;
    }
#endif

    private float SmoothHeadAngle(float current, float target, ref float velocity)
    {
        if (headRotationSmoothTime <= 0f)
            return target;

        return Mathf.SmoothDampAngle(current, target, ref velocity,
            headRotationSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
    }

    private GameFlowManager lyingFlow;

    private void OnLyingFlowStateChanged(GameFlowManager.GameState state)
    {
        if (state == GameFlowManager.GameState.WakingUp)
            ResetToLyingView();
    }

#if UNITY_EDITOR
    /// <summary>개발용(자동 점검 9e): 시점을 한 점을 바라보게 돌립니다.</summary>
    internal void DevLookAt(Vector3 world)
    {
        if (cameraLookPivot == null)
            return;
        Transform parent = cameraLookPivot.parent;
        Vector3 d = world - cameraLookPivot.position;
        d = (parent != null ? parent.InverseTransformDirection(d) : d).normalized;
        float yawDeg = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)) * Mathf.Rad2Deg;
        float pitchDeg = Mathf.Atan2(-d.y, d.z) * Mathf.Rad2Deg;
        yaw = smoothedYaw = Mathf.Clamp(yawDeg, minimumYaw, maximumYaw);
        pitch = smoothedPitch = Mathf.Clamp(pitchDeg, minimumPitch, maximumPitch);
        pitchSmoothVelocity = yawSmoothVelocity = 0f;
        ApplyLookRotation();
    }
#endif

    /// <summary>시점을 누운 자세 시작 각도(관 위쪽, 화면 아래쪽에 양철통 윗부분)로 되돌립니다.</summary>
    private void ResetToLyingView()
    {
        float startPitch = lyingStartPitch;
        string note = "관 뚜껑을 올려다봄";
        LyingTinTopBelowViewCenter = float.NaN;
        if (lyingStartShowsTinCan && cameraLookPivot != null)
        {
            // step16: 양철통 윗면이 화면 가운데와 아래 끝 사이(lyingTinTopScreenFraction)에 오게 합니다. VR과 같은 구도.
            float below = HalfVerticalFov * lyingTinTopScreenFraction;
            // 눈 위치는 VR 머리 기준점과 같게 관 안 공간 벽에서 0.14m 안쪽으로 맞춰 잽니다(카메라 시작점이 관 안 공간 밖일 때).
            Vector3 eye = LyingStartView.ClampEyeInside(playArea, cameraLookPivot.position, 0.14f);
            if (LyingStartView.TryGetTilt(cameraLookPivot.parent, Quaternion.identity, eye, below,
                    out float tilt, out float tinTop))
            {
                startPitch = -tilt;
                LyingTinTopBelowViewCenter = tilt - tinTop;
                note = $"양철통 윗면이 시선 중심보다 {LyingTinTopBelowViewCenter:F0}도 아래(화면 아래 끝 {HalfVerticalFov:F0}도)";
            }
            else
            {
                note = "양철통을 찾지 못해 관 뚜껑을 올려다봄";
            }
        }

        pitch = smoothedPitch = Mathf.Clamp(startPitch, minimumPitch, maximumPitch);
        LyingStartPitchApplied = pitch;
        yaw = smoothedYaw = 0f;
        pitchSmoothVelocity = yawSmoothVelocity = 0f;
        ignoreMouseFrames = MouseSettleFrames;
        ApplyLookRotation();
        Debug.Log($"[PC 시점] 누운 자세 시작 각도로 맞춤: 고개 {pitch:F0}도(음수가 위, -90이면 뚜껑 정면), {note}\n  {LyingStartView.LastDetail}", this);
    }

    /// <summary>
    /// 고개 회전을 적용합니다. 좌우 돌리기는 머리 자신의 위쪽 축(목)을 중심으로 돌아서,
    /// 누워서 뚜껑을 볼 때 마우스를 좌우로 움직이면 화면이 구르지 않고 옆 벽 쪽으로 고개가 돌아갑니다(step13).
    /// </summary>
    private void ApplyLookRotation()
    {
        if (cameraLookPivot != null)
            cameraLookPivot.localRotation = Quaternion.AngleAxis(smoothedPitch, Vector3.right) * Quaternion.AngleAxis(smoothedYaw, Vector3.up);
    }

    private void CreateCameraLookPivot()
    {
        Transform cameraTransform = viewCamera.transform;
        originalCameraParent = cameraTransform.parent;
        if (originalCameraParent == null)
            return;

        originalCameraLocalPosition = cameraTransform.localPosition;
        originalCameraLocalRotation = cameraTransform.localRotation;

        GameObject pivotObject = new GameObject("PC 시점 회전 중심");
        cameraLookPivot = pivotObject.transform;
        cameraLookPivot.SetParent(originalCameraParent, false);
        cameraLookPivot.localPosition = originalCameraLocalPosition;
        cameraLookPivot.localRotation = Quaternion.identity;

        cameraTransform.SetParent(cameraLookPivot, false);
        cameraTransform.localPosition = Vector3.zero;
        cameraTransform.localRotation = originalCameraLocalRotation;
    }

    private void ApplyPcNearClipPlane()
    {
        if (viewCamera == null)
            return;

        originalCameraNearClipPlane = viewCamera.nearClipPlane;
        viewCamera.nearClipPlane = Mathf.Max(0.01f, pcNearClipPlane);
        cameraNearClipOverridden = true;
    }

    private void RestoreCameraNearClipPlane()
    {
        if (!cameraNearClipOverridden || viewCamera == null)
            return;

        viewCamera.nearClipPlane = originalCameraNearClipPlane;
        cameraNearClipOverridden = false;
    }

    private void RestoreCameraLookPivot()
    {
        if (cameraLookPivot == null || viewCamera == null || originalCameraParent == null)
            return;

        Transform cameraTransform = viewCamera.transform;
        cameraTransform.SetParent(originalCameraParent, false);
        cameraTransform.localPosition = originalCameraLocalPosition;
        cameraTransform.localRotation = originalCameraLocalRotation;
        Destroy(cameraLookPivot.gameObject);
        cameraLookPivot = null;
    }

    private void DisableConflictingSimulatorPoseInputs()
    {
        originalKeyboardXAction = simulator.keyboardXTranslateAction;
        originalKeyboardYAction = simulator.keyboardYTranslateAction;
        originalKeyboardZAction = simulator.keyboardZTranslateAction;
        originalRestingHandAxis2DAction = simulator.restingHandAxis2DAction;
        originalMouseDeltaAction = simulator.mouseDeltaAction;
        originalMouseScrollAction = simulator.mouseScrollAction;
        originalManipulateHeadAction = simulator.manipulateHeadAction;

        // Q/E를 포함한 시뮬레이터 기본 이동·손 축 입력이 PC 손 키와 겹치지 않게 분리합니다.
        simulator.keyboardXTranslateAction = null;
        simulator.keyboardYTranslateAction = null;
        simulator.keyboardZTranslateAction = null;
        simulator.restingHandAxis2DAction = null;
        simulator.mouseDeltaAction = null;
        simulator.mouseScrollAction = null;
        // 우클릭은 PC 라이터 조작에 사용하므로 시뮬레이터의 HMD 조작과 겹치지 않게 합니다.
        simulator.manipulateHeadAction = null;
        // Space는 라이터 점화에 사용하고, PC 시뮬레이터의 V 초기화는 사용하지 않습니다.
        rightManipulationOverride = SimulatorBindingOverride.Apply(
            simulator.manipulateRightAction?.action, "<Keyboard>/space", "<Keyboard>/f8");
        resetOverride = SimulatorBindingOverride.Apply(simulator.resetAction?.action, "<Keyboard>/v", string.Empty);
        simulatorActionsOverridden = true;
    }

    private readonly struct SimulatorBindingOverride
    {
        private readonly InputAction action;
        private readonly int bindingIndex;
        private readonly InputBinding originalBinding;

        private SimulatorBindingOverride(InputAction action, int bindingIndex, InputBinding originalBinding)
        {
            this.action = action;
            this.bindingIndex = bindingIndex;
            this.originalBinding = originalBinding;
        }

        internal static SimulatorBindingOverride Apply(InputAction action, string path, string replacement)
        {
            if (action == null)
                return default;

            for (int index = 0; index < action.bindings.Count; index++)
            {
                InputBinding binding = action.bindings[index];
                if (!string.Equals(binding.effectivePath, path, StringComparison.OrdinalIgnoreCase))
                    continue;

                var original = new SimulatorBindingOverride(action, index, binding);
                binding.overridePath = replacement;
                action.ApplyBindingOverride(index, binding);
                return original;
            }

            return default;
        }

        internal void Restore()
        {
            if (action == null)
                return;

            if (originalBinding.hasOverrides)
                action.ApplyBindingOverride(bindingIndex, originalBinding);
            else
                action.RemoveBindingOverride(bindingIndex);
        }
    }

    private void RestoreSimulatorPoseInputs()
    {
        rightManipulationOverride.Restore();
        resetOverride.Restore();
        rightManipulationOverride = default;
        resetOverride = default;

        if (!simulatorActionsOverridden || simulator == null)
            return;

        simulator.keyboardXTranslateAction = originalKeyboardXAction;
        simulator.keyboardYTranslateAction = originalKeyboardYAction;
        simulator.keyboardZTranslateAction = originalKeyboardZAction;
        simulator.restingHandAxis2DAction = originalRestingHandAxis2DAction;
        simulator.mouseDeltaAction = originalMouseDeltaAction;
        simulator.mouseScrollAction = originalMouseScrollAction;
        simulator.manipulateHeadAction = originalManipulateHeadAction;
        simulatorActionsOverridden = false;
    }

    internal static bool IsPhysicalXRDeviceActive()
    {
        // XR Device Simulator는 입력 장치만 만들며 XR 디스플레이를 시작하지 않습니다.
        SubsystemManager.GetSubsystems(xrDisplays);
        foreach (XRDisplaySubsystem display in xrDisplays)
        {
            if (display.running)
                return true;
        }

        return false;
    }

    private void SwitchToPhysicalXr()
    {
        // OnDisable에서 PC 카메라와 손의 오프셋을 먼저 복원합니다.
        enabled = false;
        if (simulator != null)
            simulator.gameObject.SetActive(false);

        Debug.Log("[XR 추적] XR 디스플레이가 시작되어 PC 시뮬레이터를 종료했습니다.", this);
    }

    private void ApplyPcHandRendererBounds()
    {
        Transform avatarRoot = leftHandPoseAnchor != null
            ? leftHandPoseAnchor.root
            : (rightHandPoseAnchor != null ? rightHandPoseAnchor.root : null);
        handRenderer = avatarRoot != null
            ? avatarRoot.GetComponentInChildren<SkinnedMeshRenderer>(true)
            : null;

        if (handRenderer == null)
        {
            Debug.LogWarning("PC 손 렌더러를 찾지 못해 렌더링 경계 보정을 건너뜁니다.", this);
            return;
        }

        originalHandRendererBounds = handRenderer.localBounds;
        originalUpdateWhenOffscreen = handRenderer.updateWhenOffscreen;
        handRenderer.localBounds = CalculatePlayAreaBoundsInRendererSpace();
        handRenderer.updateWhenOffscreen = true;
        handRendererOverridesApplied = true;
    }

    private Bounds CalculatePlayAreaBoundsInRendererSpace()
    {
        Bounds worldBounds = playArea.bounds;
        Vector3 minimum = worldBounds.min;
        Vector3 maximum = worldBounds.max;
        Vector3 firstCorner = handRenderer.transform.InverseTransformPoint(minimum);
        Bounds localBounds = new Bounds(firstCorner, Vector3.zero);

        for (int corner = 1; corner < 8; corner++)
        {
            Vector3 worldCorner = new Vector3(
                (corner & 1) == 0 ? minimum.x : maximum.x,
                (corner & 2) == 0 ? minimum.y : maximum.y,
                (corner & 4) == 0 ? minimum.z : maximum.z);
            localBounds.Encapsulate(handRenderer.transform.InverseTransformPoint(worldCorner));
        }

        return localBounds;
    }

    private void RestorePcHandRendererBounds()
    {
        if (!handRendererOverridesApplied || handRenderer == null)
            return;

        handRenderer.localBounds = originalHandRendererBounds;
        handRenderer.updateWhenOffscreen = originalUpdateWhenOffscreen;
        handRendererOverridesApplied = false;
    }

    private void RestoreCursor()
    {
        if (!cursorOverridden)
            return;

        Cursor.lockState = previousCursorLockMode;
        Cursor.visible = previousCursorVisible;
        cursorOverridden = false;
    }

    private void OnDisable()
    {
        if (lyingFlow != null)
        {
            lyingFlow.StateChanged -= OnLyingFlowStateChanged;
            lyingFlow = null;
        }

        VG_Controller.OnPostUpdate.RemoveListener(ApplyHandOffsetsAfterVirtualGrasp);
        RestoreAppliedHandOffsets();
        RestoreSimulatorPoseInputs();
        RestorePcHandRendererBounds();
        RestoreCameraNearClipPlane();
        RestoreWristRotations();
        RestoreCoffinRestPose();
        RestoreCameraLookPivot();
        RestoreCursor();
        leftHeldObjectBoundaryColliders = null;
        rightHeldObjectBoundaryColliders = null;
        if (activeInstance == this)
            activeInstance = null;
    }

    private void OnDestroy()
    {
        VG_Controller.OnPostUpdate.RemoveListener(ApplyHandOffsetsAfterVirtualGrasp);
        RestoreAppliedHandOffsets();
        RestoreSimulatorPoseInputs();
        RestorePcHandRendererBounds();
        RestoreCameraNearClipPlane();
        RestoreWristRotations();
        RestoreCoffinRestPose();
        RestoreCameraLookPivot();
        RestoreCursor();
        leftHeldObjectBoundaryColliders = null;
        rightHeldObjectBoundaryColliders = null;
        if (activeInstance == this)
            activeInstance = null;
    }
#endif
}

/// <summary>
/// 위치 액션에만 PC 시뮬레이터 손 이동과 관 경계를 적용합니다.
/// </summary>
public sealed class PcSimulatorHandPositionProcessor : InputProcessor<Vector3>
{
    /// <summary>오른손 위치 액션이면 활성화합니다.</summary>
    public bool rightHand;

    public override Vector3 Process(Vector3 value, InputControl control)
    {
#if UNITY_EDITOR
        return PcSimulatorHandControls.ProcessPosition(rightHand, value, control);
#else
        return value;
#endif
    }
}
