using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR;

/// <summary>
/// XRI가 생성한 런타임 컨트롤러의 포즈를 프로젝트 손 리그의 손목에 전달한다.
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

    private Binding leftBinding;
    private Binding rightBinding;

    private sealed class Binding
    {
        internal ActionBasedController controller;
        internal Transform wrist;
        internal Vector3 controllerStartPosition;
        internal Quaternion controllerStartRotation;
        internal Vector3 wristStartPosition;
        internal Quaternion wristStartRotation;
    }

    private void OnEnable()
    {
        Application.onBeforeRender += ApplyBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= ApplyBeforeRender;
    }

    private void LateUpdate()
    {
        if (!ShouldRunVrBridge())
            return;

        if (leftBinding == null || leftBinding.controller == null)
            leftBinding = TryCreateBinding("LeftController_ID", leftHandRoot);

        if (rightBinding == null || rightBinding.controller == null)
            rightBinding = TryCreateBinding("RightController_ID", rightHandRoot);

        ApplyBindings();
    }

    private void ApplyBeforeRender()
    {
        if (!ShouldRunVrBridge())
            return;

        ApplyBindings();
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

    private void ApplyBindings()
    {
        ApplyBinding(leftBinding);
        ApplyBinding(rightBinding);
    }

    private Binding TryCreateBinding(string controllerNamePrefix, Transform wrist)
    {
        if (wrist == null)
            return null;

        ActionBasedController[] controllers = FindObjectsByType<ActionBasedController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (ActionBasedController candidate in controllers)
        {
            if (candidate == null || !candidate.name.StartsWith(controllerNamePrefix, StringComparison.Ordinal))
                continue;

            return new Binding
            {
                controller = candidate,
                wrist = wrist,
                controllerStartPosition = candidate.transform.position,
                controllerStartRotation = candidate.transform.rotation,
                wristStartPosition = wrist.position,
                wristStartRotation = wrist.rotation
            };
        }

        return null;
    }

    private void ApplyBinding(Binding binding)
    {
        if (binding == null || binding.controller == null || binding.wrist == null)
            return;

        Vector3 controllerDelta = binding.controller.transform.position - binding.controllerStartPosition;
        binding.wrist.position = binding.wristStartPosition + controllerDelta * positionScale;

        if (!applyRotation)
            return;

        Quaternion controllerDeltaRotation = binding.controller.transform.rotation *
                                              Quaternion.Inverse(binding.controllerStartRotation);
        binding.wrist.rotation = controllerDeltaRotation * binding.wristStartRotation;
    }
}
