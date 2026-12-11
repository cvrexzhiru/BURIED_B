using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC 테스트에서 망치를 실제로 휘두르는 동작을 만듭니다(에디터 전용, VR에서는 손을 직접 휘두름).
/// 키보드로 손을 옮기면 느리고 곧게만 움직여 '갖다 대는' 느낌이 나므로,
/// 망치를 쥔 상태에서 마우스 휠 클릭(또는 F8)을 누르면 손목을 축으로
/// 머리를 아래로 젖힘 → 팔을 뻗으며 머리를 위로 빠르게 쳐올림 → 잠깐 멈춤 → 제자리로 돌아오기를 재생합니다.
/// 가짜 타격이 아니라 망치 머리가 실제로 뚜껑까지 올라가 HammerStrike 판정을 그대로 통과합니다.
/// '뚜껑까지 자동으로 닿기'를 켜면, 손이 낮아도 팔을 뻗는 거리를 늘려 머리가 뚜껑에 닿게 합니다(최대 거리까지).
/// </summary>
[DefaultExecutionOrder(33900)] // 잡기 컴포넌트(34000)가 LateUpdate에서 자세를 적용하기 전에 값을 정합니다.
public sealed class HammerSwingPc : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private LighterInteractionController grab;
    [Tooltip("비워 두면 같은 오브젝트의 HammerStrike에서 머리 위치를 가져옵니다.")]
    [SerializeField] private HammerStrike strike;

    [Header("입력 (에디터 PC 테스트)")]
    [SerializeField] private bool middleMouseSwings = true;
    [Tooltip("글자 키는 XR Device Simulator가 쓰므로 기능 키를 씁니다.")]
    [SerializeField] private Key swingKey = Key.F8;

    [Header("동작")]
    [Tooltip("젖히는 시간(초)")]
    [SerializeField, Range(0.05f, 0.6f)] private float windUpTime = 0.16f;
    [Tooltip("쳐올리는 시간(초). 짧을수록 빠르고 세게 칩니다.")]
    [SerializeField, Range(0.03f, 0.3f)] private float strikeTime = 0.08f;
    [Tooltip("친 자세로 잠깐 멈추는 시간(초)")]
    [SerializeField, Range(0f, 0.3f)] private float holdTime = 0.05f;
    [Tooltip("제자리로 돌아오는 시간(초)")]
    [SerializeField, Range(0.05f, 0.8f)] private float recoverTime = 0.22f;
    [Tooltip("젖히는 각도(도). 머리가 때리는 면 반대쪽으로 기웁니다.")]
    [SerializeField, Range(10f, 90f)] private float windUpAngle = 40f;
    [Tooltip("친 뒤 때리는 면 쪽으로 더 넘어가는 각도(도)")]
    [SerializeField, Range(0f, 40f)] private float followThroughAngle = 20f;
    [Tooltip("젖힐 때 손이 내려가는 거리(m)")]
    [SerializeField, Range(0f, 0.1f)] private float windUpDrop = 0.04f;
    [Tooltip("쳐올릴 때 팔을 뻗어 손이 올라가는 최소 거리(m). 뚜껑에 막히면 그 자리에서 멈춥니다.")]
    [SerializeField, Range(0f, 0.3f)] private float strikeReach = 0.16f;
    [Tooltip("켜면 때리는 면 쪽으로 휘두릅니다(머리가 손잡이 축에서 때리는 면 방향으로 넘어감). 끄면 관 오른쪽 축 기준으로 휘두릅니다.")]
    [SerializeField] private bool swingTowardFace = true;

    [Header("뚜껑까지 자동으로 닿기")]
    [Tooltip("켜면 휘두르기 시작할 때 머리가 뚜껑에 닿는 데 필요한 거리를 계산해 팔을 그만큼 뻗습니다.")]
    [SerializeField] private bool autoReachLid = true;
    [Tooltip("계산한 거리보다 이만큼(m) 더 뻗어 확실히 닿게 합니다(뚜껑에 막혀 멈춤).")]
    [SerializeField, Range(0f, 0.1f)] private float reachOvershoot = 0.04f;
    [Tooltip("팔을 뻗는 최대 거리(m). 손이 너무 낮으면 이 거리까지만 뻗습니다.")]
    [SerializeField, Range(0.1f, 0.6f)] private float maxReach = 0.45f;

    private bool swinging;
    private float elapsed;
    private Vector3 swingAxis;
    private float currentReach;

    public bool IsSwinging => swinging;

    private void Awake()
    {
        if (grab == null)
            grab = GetComponent<LighterInteractionController>();
        if (strike == null)
            strike = GetComponent<HammerStrike>();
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
            currentReach = ComputeReach();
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

        grab.SetHeldPoseOverride(Quaternion.AngleAxis(angle, swingAxis), CoffinUp * lift);
#endif
    }

    private Vector3 CoffinUp
    {
        get
        {
            BoxCollider area = grab != null ? grab.CoffinInterior : null;
            return area != null ? area.transform.up : Vector3.up;
        }
    }

    /// <summary>
    /// 회전축을 정합니다. 양(+)의 각도로 돌면 망치 머리(손잡이 축 방향)가 때리는 면 쪽으로 넘어가도록
    /// 손잡이 축 × 때리는 면 방향을 씁니다. 세워 쥐면 앞으로 내리치고, 수평으로 쥐면(면이 위) 위로 쳐올립니다.
    /// </summary>
    private Vector3 ComputeSwingAxis()
    {
        if (swingTowardFace)
        {
            Vector3 longAxis = grab.transform.TransformDirection(grab.LongitudinalLocalAxis);
            Vector3 face = grab.transform.TransformDirection(grab.FaceLocalAxis);
            if (longAxis.sqrMagnitude > 0.0001f)
            {
                longAxis.Normalize();
                face = Vector3.ProjectOnPlane(face, longAxis);
                if (face.sqrMagnitude > 0.01f)
                    return Vector3.Cross(longAxis, face.normalized).normalized;
            }
        }

        BoxCollider area = grab.CoffinInterior;
        return area != null ? area.transform.right : transform.right;
    }

    /// <summary>
    /// 친 자세(따라 넘어간 각도)에서 머리가 뚜껑에 닿으려면 손을 얼마나 올려야 하는지 계산합니다.
    /// </summary>
    private float ComputeReach()
    {
        float reach = strikeReach;
        if (!autoReachLid)
            return reach;

        BoxCollider area = grab.CoffinInterior;
        Transform anchor = grab.HoldingAnchor;
        Transform head = strike != null ? strike.HeadPoint : null;
        if (area == null || anchor == null || head == null)
            return reach;

        Transform frame = area.transform;
        float scaleY = Mathf.Abs(frame.lossyScale.y) > 0.0001f ? Mathf.Abs(frame.lossyScale.y) : 1f;
        Vector3 pivot = anchor.position;
        Vector3 struck = pivot + Quaternion.AngleAxis(followThroughAngle, swingAxis) * (head.position - pivot);
        float struckHeight = (frame.InverseTransformPoint(struck).y - area.center.y) * scaleY;
        float ceiling = area.size.y * 0.5f * scaleY;
        float needed = ceiling - struckHeight + reachOvershoot;
        return Mathf.Clamp(Mathf.Max(reach, needed), 0f, Mathf.Max(strikeReach, maxReach));
    }

    private bool SwingPressed()
    {
        bool mouse = middleMouseSwings && Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame;
        bool key = Keyboard.current != null && Keyboard.current[swingKey].wasPressedThisFrame;
        return mouse || key;
    }

    /// <summary>
    /// 시간에 따른 회전 각도(음수 = 젖힘, 양수 = 때리는 면 쪽)와 손 높이 변화를 계산합니다.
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
            // 점점 빨라지며 쳐올립니다.
            float s = EaseIn(t / strikeTime);
            angle = Mathf.Lerp(-windUpAngle, followThroughAngle, s);
            lift = Mathf.Lerp(-windUpDrop, currentReach, s);
            return;
        }

        t -= strikeTime;
        if (t < holdTime)
        {
            angle = followThroughAngle;
            lift = currentReach;
            return;
        }

        t -= holdTime;
        if (t < recoverTime)
        {
            float s = Mathf.SmoothStep(0f, 1f, t / recoverTime);
            angle = Mathf.Lerp(followThroughAngle, 0f, s);
            lift = Mathf.Lerp(currentReach, 0f, s);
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
