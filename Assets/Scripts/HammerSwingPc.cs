using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC 테스트에서 망치를 실제로 휘두르는 동작을 만듭니다(에디터 전용, VR에서는 손을 직접 휘두름).
/// 키보드로 손을 옮기면 느리고 곧게만 움직여 '갖다 대는' 느낌이 나므로,
/// 망치를 쥔 상태에서 마우스 휠 클릭(또는 F8)을 누르면 손목을 축으로
/// 뒤로 젖힘 → 빠르게 위로 내리침 → 잠깐 멈춤 → 제자리로 돌아오기를 재생합니다.
/// 가짜 타격이 아니라 망치 머리가 실제로 뚜껑까지 빠르게 올라가므로, 손이 뚜껑에서 너무 멀면 닿지 않습니다.
/// </summary>
[DefaultExecutionOrder(33900)] // 잡기 컴포넌트(34000)가 LateUpdate에서 자세를 적용하기 전에 값을 정합니다.
public sealed class HammerSwingPc : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private LighterInteractionController grab;

    [Header("입력 (에디터 PC 테스트)")]
    [SerializeField] private bool middleMouseSwings = true;
    [Tooltip("글자 키는 XR Device Simulator가 쓰므로 기능 키를 씁니다.")]
    [SerializeField] private Key swingKey = Key.F8;

    [Header("동작")]
    [Tooltip("뒤로 젖히는 시간(초)")]
    [SerializeField, Range(0.05f, 0.6f)] private float windUpTime = 0.16f;
    [Tooltip("내리치는 시간(초). 짧을수록 빠르고 세게 칩니다.")]
    [SerializeField, Range(0.03f, 0.3f)] private float strikeTime = 0.08f;
    [Tooltip("친 자세로 잠깐 멈추는 시간(초)")]
    [SerializeField, Range(0f, 0.3f)] private float holdTime = 0.05f;
    [Tooltip("제자리로 돌아오는 시간(초)")]
    [SerializeField, Range(0.05f, 0.8f)] private float recoverTime = 0.22f;
    [Tooltip("뒤로 젖히는 각도(도)")]
    [SerializeField, Range(10f, 90f)] private float windUpAngle = 55f;
    [Tooltip("친 뒤 앞쪽으로 더 넘어가는 각도(도)")]
    [SerializeField, Range(0f, 30f)] private float followThroughAngle = 12f;
    [Tooltip("젖힐 때 손이 내려가는 거리(m)")]
    [SerializeField, Range(0f, 0.1f)] private float windUpDrop = 0.04f;
    [Tooltip("내리칠 때 팔을 뻗어 손이 올라가는 거리(m). 뚜껑에 막히면 그 자리에서 멈춥니다.")]
    [SerializeField, Range(0f, 0.3f)] private float strikeReach = 0.16f;
    [Tooltip("켜면 망치 머리의 때리는 면 쪽으로 내리칩니다(뒤로 젖혔다가 앞면 방향으로). 끄면 관 오른쪽 축 기준으로 휘두릅니다.")]
    [SerializeField] private bool swingTowardFace = true;

    private bool swinging;
    private float elapsed;
    private Vector3 swingAxis;

    public bool IsSwinging => swinging;

    private void Awake()
    {
        if (grab == null)
            grab = GetComponent<LighterInteractionController>();
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (grab == null || PcSimulatorHandControls.IsPhysicalXRDeviceActive())
            return;

        if (!grab.IsHeld)
        {
            if (swinging)
                Stop();
            return;
        }

        if (!swinging && Application.isFocused && SwingPressed())
        {
            swinging = true;
            elapsed = 0f;
            swingAxis = ComputeSwingAxis();
        }

        if (!swinging)
            return;

        elapsed += Time.deltaTime;
        Evaluate(elapsed, out float angle, out float lift, out bool finished);
        if (finished)
        {
            Stop();
            return;
        }

        BoxCollider area = grab.CoffinInterior;
        Transform frame = area != null ? area.transform : transform;
        grab.SetHeldPoseOverride(Quaternion.AngleAxis(angle, swingAxis), frame.up * lift);
#endif
    }

    /// <summary>
    /// 회전축을 정합니다. 양(+)의 각도로 돌면 망치 머리가 앞면 쪽으로 넘어가도록, 관 위쪽 × 앞면 방향을 씁니다.
    /// </summary>
    private Vector3 ComputeSwingAxis()
    {
        BoxCollider area = grab.CoffinInterior;
        Transform frame = area != null ? area.transform : transform;
        Vector3 up = frame.up;
        if (swingTowardFace)
        {
            Vector3 face = Vector3.ProjectOnPlane(grab.transform.TransformDirection(grab.FaceLocalAxis), up);
            if (face.sqrMagnitude > 0.01f)
                return Vector3.Cross(up, face.normalized).normalized;
        }

        return frame.right;
    }

    private bool SwingPressed()
    {
        bool mouse = middleMouseSwings && Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame;
        bool key = Keyboard.current != null && Keyboard.current[swingKey].wasPressedThisFrame;
        return mouse || key;
    }

    /// <summary>
    /// 시간에 따른 회전 각도(음수 = 젖힘)와 손 높이 변화를 계산합니다.
    /// 각도는 관 오른쪽 축 기준이며, 음수면 망치 머리가 관의 머리 방향으로 기웁니다.
    /// </summary>
    private void Evaluate(float t, out float angle, out float lift, out bool finished)
    {
        finished = false;
        if (t < windUpTime)
        {
            float s = EaseOut(t / windUpTime);
            angle = -windUpAngle * s;
            lift = -windUpDrop * s;
            return;
        }

        t -= windUpTime;
        if (t < strikeTime)
        {
            // 점점 빨라지며 내리칩니다.
            float s = EaseIn(t / strikeTime);
            angle = Mathf.Lerp(-windUpAngle, followThroughAngle, s);
            lift = Mathf.Lerp(-windUpDrop, strikeReach, s);
            return;
        }

        t -= strikeTime;
        if (t < holdTime)
        {
            angle = followThroughAngle;
            lift = strikeReach;
            return;
        }

        t -= holdTime;
        if (t < recoverTime)
        {
            float s = Mathf.SmoothStep(0f, 1f, t / recoverTime);
            angle = Mathf.Lerp(followThroughAngle, 0f, s);
            lift = Mathf.Lerp(strikeReach, 0f, s);
            return;
        }

        angle = 0f;
        lift = 0f;
        finished = true;
    }

    private void Stop()
    {
        swinging = false;
        elapsed = 0f;
        if (grab != null)
            grab.ClearHeldPoseOverride();
    }

    private void OnDisable()
    {
        if (swinging)
            Stop();
    }

    private static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
    private static float EaseIn(float x) => x * x;
}
