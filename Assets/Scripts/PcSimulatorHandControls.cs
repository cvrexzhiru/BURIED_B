using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

/// <summary>
/// Unity Editor XR Device Simulator 用の PC 専用手・視点入力です。
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class PcSimulatorHandControls : MonoBehaviour
{
    [Header("관 경계")]
    [SerializeField] private BoxCollider playArea;
    [SerializeField, Min(0f)] private float boundaryMargin = 0.05f;

    [Header("손 이동")]
    [SerializeField, Min(0f)] private float handMoveSpeed = 0.3f;
    [SerializeField] private Transform leftHandPoseAnchor;
    [SerializeField] private Transform rightHandPoseAnchor;

    [Header("시점")]
    [SerializeField] private Camera viewCamera;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.08f;
    [SerializeField] private float minimumYaw = -25f;
    [SerializeField] private float maximumYaw = 25f;
    [SerializeField] private float minimumPitch = -80f;
    [SerializeField] private float maximumPitch = 80f;

#if UNITY_EDITOR
    private XRDeviceSimulator simulator;
    private InputActionReference originalKeyboardXAction;
    private InputActionReference originalKeyboardZAction;
    private InputActionReference originalMouseDeltaAction;
    private InputActionReference originalMouseScrollAction;
    private Vector3 leftBoxOffset;
    private Vector3 rightBoxOffset;
    private Vector3 leftAnchorInputPosition;
    private Vector3 rightAnchorInputPosition;
    private Vector3 leftInitialInputOffset;
    private Vector3 rightInitialInputOffset;
    private Vector3 leftTargetWorldPosition;
    private Vector3 rightTargetWorldPosition;
    private bool leftPoseInitialized;
    private bool rightPoseInitialized;
    private bool leftTargetPositionAvailable;
    private bool rightTargetPositionAvailable;
    private Quaternion initialCameraRotation;
    private float yaw;
    private float pitch;
    private int leftUpdatedFrame = -1;
    private int rightUpdatedFrame = -1;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;
    private bool simulatorActionsOverridden;
    private bool cursorOverridden;
    private SkinnedMeshRenderer handRenderer;
    private Bounds originalHandRendererBounds;
    private bool originalUpdateWhenOffscreen;
    private bool handRendererOverridesApplied;

    private static PcSimulatorHandControls activeInstance;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterPositionProcessor()
    {
        InputSystem.RegisterProcessor<PcSimulatorHandPositionProcessor>();
    }

    private void Start()
    {
#if UNITY_EDITOR
        if (!Application.isEditor || XRSettings.isDeviceActive)
        {
            enabled = false;
            return;
        }

        simulator = XRDeviceSimulator.instance;
        if (simulator == null || playArea == null || viewCamera == null)
        {
            Debug.LogWarning("PC 손 입력을 시작하지 못했습니다. XR Device Simulator, BoxCollider, 카메라 참조를 확인하세요.", this);
            enabled = false;
            return;
        }

        activeInstance = this;
        leftAnchorInputPosition = leftHandPoseAnchor != null
            ? transform.InverseTransformPoint(leftHandPoseAnchor.position)
            : Vector3.zero;
        rightAnchorInputPosition = rightHandPoseAnchor != null
            ? transform.InverseTransformPoint(rightHandPoseAnchor.position)
            : Vector3.zero;
        DisableConflictingSimulatorPoseInputs();
        ApplyPcHandRendererBounds();
        initialCameraRotation = viewCamera.transform.localRotation;
        previousCursorLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        cursorOverridden = true;
#endif
    }

#if UNITY_EDITOR
    private void LateUpdate()
    {
        if (XRSettings.isDeviceActive)
        {
            RestoreSimulatorPoseInputs();
            RestorePcHandRendererBounds();
            RestoreCursor();
            activeInstance = null;
            enabled = false;
            return;
        }

        if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
        {
            leftBoxOffset = Vector3.zero;
            rightBoxOffset = Vector3.zero;
            leftUpdatedFrame = -1;
            rightUpdatedFrame = -1;
            leftPoseInitialized = false;
            rightPoseInitialized = false;
            yaw = 0f;
            pitch = 0f;
        }

        ApplyHandAnchorPositions();
        RotateCamera();
    }

    internal static Vector3 ProcessPosition(bool rightHand, Vector3 trackingPosition, InputControl control)
    {
        PcSimulatorHandControls owner = activeInstance;
        if (owner == null || !owner.isActiveAndEnabled || XRSettings.isDeviceActive ||
            !(control?.device is XRSimulatedController))
            return trackingPosition;

        return owner.ProcessHandPosition(rightHand, trackingPosition);
    }

    private Vector3 ProcessHandPosition(bool rightHand, Vector3 trackingPosition)
    {
        ref Vector3 offset = ref (rightHand ? ref rightBoxOffset : ref leftBoxOffset);
        ref int updatedFrame = ref (rightHand ? ref rightUpdatedFrame : ref leftUpdatedFrame);
        ref Vector3 anchorInputPosition = ref (rightHand ? ref rightAnchorInputPosition : ref leftAnchorInputPosition);
        ref Vector3 initialInputOffset = ref (rightHand ? ref rightInitialInputOffset : ref leftInitialInputOffset);
        ref bool poseInitialized = ref (rightHand ? ref rightPoseInitialized : ref leftPoseInitialized);

        if (!poseInitialized)
        {
            Transform poseAnchor = rightHand ? rightHandPoseAnchor : leftHandPoseAnchor;
            if (poseAnchor != null)
                initialInputOffset = anchorInputPosition - trackingPosition;

            poseInitialized = true;
        }

        if (updatedFrame != Time.frameCount)
        {
            updatedFrame = Time.frameCount;
            Vector2 input = ReadHandKeys(rightHand);
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            offset += new Vector3(input.x, 0f, input.y) * (handMoveSpeed * Time.unscaledDeltaTime);
        }

        Vector3 worldPosition = transform.TransformPoint(trackingPosition + initialInputOffset);
        Vector3 boxPosition = playArea.transform.InverseTransformPoint(worldPosition) + offset;
        Vector3 allowedHalfSize = Vector3.Max(Vector3.zero, playArea.size * 0.5f - Vector3.one * boundaryMargin);
        Vector3 minimum = playArea.center - allowedHalfSize;
        Vector3 maximum = playArea.center + allowedHalfSize;
        boxPosition = new Vector3(
            Mathf.Clamp(boxPosition.x, minimum.x, maximum.x),
            Mathf.Clamp(boxPosition.y, minimum.y, maximum.y),
            Mathf.Clamp(boxPosition.z, minimum.z, maximum.z));

        // 경계에서 반대 방향 입력이 즉시 작동하도록 누적 오프셋도 허용 범위에 맞춥니다.
        offset = boxPosition - playArea.transform.InverseTransformPoint(worldPosition);

        Vector3 clampedWorldPosition = playArea.transform.TransformPoint(boxPosition);
        if (rightHand)
        {
            rightTargetWorldPosition = clampedWorldPosition;
            rightTargetPositionAvailable = true;
        }
        else
        {
            leftTargetWorldPosition = clampedWorldPosition;
            leftTargetPositionAvailable = true;
        }

        return transform.InverseTransformPoint(clampedWorldPosition);
    }

    private void ApplyHandAnchorPositions()
    {
        if (leftTargetPositionAvailable && leftHandPoseAnchor != null)
            leftHandPoseAnchor.position = leftTargetWorldPosition;

        if (rightTargetPositionAvailable && rightHandPoseAnchor != null)
            rightHandPoseAnchor.position = rightTargetWorldPosition;
    }

    private static Vector2 ReadHandKeys(bool rightHand)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        if (rightHand)
        {
            return new Vector2(
                (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f),
                (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f));
        }

        return new Vector2(
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
    }

    private void RotateCamera()
    {
        if (viewCamera == null || Mouse.current == null || !Application.isFocused)
            return;

        Vector2 delta = Mouse.current.delta.ReadValue();
        yaw = Mathf.Clamp(yaw + delta.x * mouseSensitivity, minimumYaw, maximumYaw);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, minimumPitch, maximumPitch);
        viewCamera.transform.localRotation = initialCameraRotation * Quaternion.Euler(pitch, yaw, 0f);
    }

    private void DisableConflictingSimulatorPoseInputs()
    {
        originalKeyboardXAction = simulator.keyboardXTranslateAction;
        originalKeyboardZAction = simulator.keyboardZTranslateAction;
        originalMouseDeltaAction = simulator.mouseDeltaAction;
        originalMouseScrollAction = simulator.mouseScrollAction;

        // 시뮬레이터의 기본 FPS 이동과 마우스 장치 회전이 손 입력을 덮어쓰지 않게 합니다.
        simulator.keyboardXTranslateAction = null;
        simulator.keyboardZTranslateAction = null;
        simulator.mouseDeltaAction = null;
        simulator.mouseScrollAction = null;
        simulatorActionsOverridden = true;
    }

    private void RestoreSimulatorPoseInputs()
    {
        if (!simulatorActionsOverridden || simulator == null)
            return;

        simulator.keyboardXTranslateAction = originalKeyboardXAction;
        simulator.keyboardZTranslateAction = originalKeyboardZAction;
        simulator.mouseDeltaAction = originalMouseDeltaAction;
        simulator.mouseScrollAction = originalMouseScrollAction;
        simulatorActionsOverridden = false;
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
        RestoreSimulatorPoseInputs();
        RestorePcHandRendererBounds();
        RestoreCursor();
        if (activeInstance == this)
            activeInstance = null;
    }

    private void OnDestroy()
    {
        RestoreSimulatorPoseInputs();
        RestorePcHandRendererBounds();
        RestoreCursor();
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
