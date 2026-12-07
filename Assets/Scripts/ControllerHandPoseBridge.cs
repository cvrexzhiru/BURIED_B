using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Serialization;
using UnityEngine.XR;

/// <summary>
/// 실제 XR 장치의 포즈를 관 내부 시점과 프로젝트 손 리그에 적용한다.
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
    [SerializeField, Min(0f)] private float positionScale = 1f;
    [SerializeField] private bool applyRotation = true;

    [Header("VR 근거리 표시")]
    [Tooltip("VR 세션 동안 카메라 근거리 클립면을 이 값으로 낮춥니다. 손 프리팹 카메라 기본값 0.3m에서는 관 뚜껑·벽·손이 잘려 보입니다.")]
    [SerializeField] private bool overrideVrNearClipPlane = true;
    [SerializeField, Range(0.01f, 0.3f)] private float vrNearClipPlane = 0.03f;

    private readonly PoseBaseline leftBaseline = new();
    private readonly PoseBaseline rightBaseline = new();
    private Camera trackingCamera;
    private TrackedPoseDriver cameraPoseDriver;
    private Transform cameraParent;
    private Pose cameraStartPose;
    private Pose headStartPose;
    private bool headCalibrated;
    private bool cameraDriverWasEnabled;
    private bool nearClipOverridden;
    private float originalNearClipPlane;

    private sealed class PoseBaseline
    {
        internal bool initialized;
        internal Pose devicePose;
        internal Pose handPose;
    }

    private void Awake()
    {
        PcSimulatorHandControls pcControls = GetComponent<PcSimulatorHandControls>();
        trackingCamera = pcControls != null ? pcControls.TrackingCamera : null;
        if (trackingCamera == null)
            return;

        Transform cameraTransform = trackingCamera.transform;
        cameraParent = cameraTransform.parent;
        cameraStartPose = new Pose(cameraTransform.localPosition, cameraTransform.localRotation);
        cameraPoseDriver = trackingCamera.GetComponent<TrackedPoseDriver>();
    }

    private void OnEnable()
    {
        Application.onBeforeRender += ApplyBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= ApplyBeforeRender;
        RestoreHeadTracking();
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

    private void ApplyTracking()
    {
        ApplyHeadPose();
        ApplyHandPose(XRNode.LeftHand, leftHandRoot, leftBaseline);
        ApplyHandPose(XRNode.RightHand, rightHandRoot, rightBaseline);
    }

    private void ApplyHeadPose()
    {
        if (trackingCamera == null || trackingCamera.transform.parent != cameraParent ||
            !TryReadPose(XRNode.Head, out Pose headPose))
            return;

        if (!headCalibrated)
        {
            headStartPose = headPose;
            headCalibrated = true;
            if (cameraPoseDriver != null)
            {
                cameraDriverWasEnabled = cameraPoseDriver.enabled;
                cameraPoseDriver.enabled = false;
            }

            ApplyVrNearClipPlane();
            Debug.Log("[XR 추적] 헤드셋 포즈를 읽어 관 내부 시점에 맞췄습니다.", this);
        }

        Quaternion alignment = cameraStartPose.rotation * Quaternion.Inverse(headStartPose.rotation);
        trackingCamera.transform.SetLocalPositionAndRotation(
            cameraStartPose.position + alignment * (headPose.position - headStartPose.position),
            alignment * headPose.rotation);
    }

    private void ApplyHandPose(XRNode node, Transform hand, PoseBaseline baseline)
    {
        if (hand == null || !TryReadPose(node, out Pose devicePose))
            return;

        if (!baseline.initialized)
        {
            baseline.initialized = true;
            baseline.devicePose = devicePose;
            baseline.handPose = new Pose(hand.position, hand.rotation);
            Debug.Log($"[XR 추적] {node} 컨트롤러 포즈를 읽었습니다.", this);
        }

        Quaternion trackingToWorld = cameraParent != null ? cameraParent.rotation : Quaternion.identity;
        if (headCalibrated)
            trackingToWorld *= cameraStartPose.rotation * Quaternion.Inverse(headStartPose.rotation);

        Vector3 position = baseline.handPose.position +
                           trackingToWorld * (devicePose.position - baseline.devicePose.position) * positionScale;
        Quaternion rotation = hand.rotation;
        if (applyRotation)
        {
            Quaternion delta = devicePose.rotation * Quaternion.Inverse(baseline.devicePose.rotation);
            rotation = trackingToWorld * delta * Quaternion.Inverse(trackingToWorld) * baseline.handPose.rotation;
        }

        hand.SetPositionAndRotation(position, rotation);
    }

    private void RestoreHeadTracking()
    {
        leftBaseline.initialized = false;
        rightBaseline.initialized = false;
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
