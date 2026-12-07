using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 손에 쥔 망치로 관 뚜껑을 쳤는지 판정합니다.
/// 쥔 물체는 물리 충돌을 끄고 손을 따라가므로 충돌 이벤트 대신,
/// 망치 머리가 뚜껑 바로 아래의 얇은 '타격 영역'에 들어오는 순간의 위쪽 속도로 판정합니다.
/// 한 번 친 뒤에는 머리가 영역을 벗어나야 다음 타격을 셉니다(연타 중복 방지).
/// </summary>
[DefaultExecutionOrder(34100)] // 손 포즈와 관 경계 보정(LighterInteractionController, 34000)이 끝난 뒤 판정합니다.
public sealed class HammerStrike : MonoBehaviour
{
    /// <summary>타격으로 인정할 최소 휘두름 속도 단계입니다. VR 세션에서 비교해 고릅니다.</summary>
    public enum StrikePreset
    {
        /// <summary>살짝 쳐도 인정 (좁은 관 안에서 편함).</summary>
        Soft,
        /// <summary>기본값.</summary>
        Normal,
        /// <summary>제대로 휘둘러야 인정.</summary>
        Firm
    }

    [Header("연결")]
    [SerializeField] private LighterInteractionController grab;
    [Tooltip("망치 머리 중심. 이 점의 위치와 속도로 판정합니다.")]
    [SerializeField] private Transform headPoint;
    [SerializeField] private BoxCollider coffinInterior;
    [SerializeField] private BreakableCoffin target;

    [Header("판정")]
    [SerializeField] private StrikePreset preset = StrikePreset.Normal;
    [Tooltip("각 단계의 최소 위쪽 속도(m/s): Soft / Normal / Firm")]
    [SerializeField] private Vector3 presetSpeeds = new Vector3(0.6f, 1.0f, 1.6f);
    [Tooltip("관 천장에서 아래로 이 깊이(m)까지를 타격 영역으로 봅니다.")]
    [SerializeField, Range(0.02f, 0.2f)] private float hitZoneDepth = 0.08f;
    [Tooltip("타격 후 머리가 영역 아래로 이만큼(m) 더 내려가야 다음 타격을 받습니다.")]
    [SerializeField, Range(0f, 0.1f)] private float rearmDistance = 0.03f;
    [Tooltip("두 타격 사이의 최소 시간(초)입니다.")]
    [SerializeField, Range(0f, 1f)] private float cooldown = 0.3f;
    [Tooltip("최근 이 시간(초) 동안의 가장 빠른 위쪽 속도로 판정합니다. 머리가 천장에 막혀 멈춰도 직전 속도를 씁니다.")]
    [SerializeField, Range(0.02f, 0.5f)] private float speedWindow = 0.12f;

    [Header("진동 (VR)")]
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.8f;
    [SerializeField, Range(0f, 0.5f)] private float hapticDuration = 0.08f;

    [Header("개발용 (에디터에서만)")]
    [Tooltip("망치를 쥔 상태에서 이 키를 누르면 한 번 친 것으로 셉니다(PC 테스트용). 글자 키는 XR Device Simulator가 쓰므로 기능 키를 씁니다.")]
    [SerializeField] private Key testHitKey = Key.F8;

    /// <summary>타격이 인정될 때마다 (지금까지 맞은 횟수) 를 알립니다.</summary>
    public event Action<int> StrikeLanded;

    private const int SampleCapacity = 32;
    private readonly float[] sampleTimes = new float[SampleCapacity];
    private readonly float[] sampleSpeeds = new float[SampleCapacity];
    private int sampleCount;
    private int sampleHead;

    private bool armed = true;
    private bool hasPrevious;
    private float previousHeight;
    private float lastHitTime = float.NegativeInfinity;

    public float RequiredSpeed
    {
        get
        {
            switch (preset)
            {
                case StrikePreset.Soft: return presetSpeeds.x;
                case StrikePreset.Firm: return presetSpeeds.z;
                default: return presetSpeeds.y;
            }
        }
    }

    private void Awake()
    {
        if (grab == null)
            grab = GetComponent<LighterInteractionController>();
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (Application.isFocused && Keyboard.current != null && Keyboard.current[testHitKey].wasPressedThisFrame)
        {
            if (grab != null && grab.IsHeld)
                TryLandStrike(RequiredSpeed, "PC 테스트 키");
            else
                Debug.Log($"[망치] {testHitKey} 키 테스트 타격: 먼저 망치를 손에 쥐세요.", this);
        }
#endif
    }

    private void LateUpdate()
    {
        if (grab == null || !grab.IsHeld || headPoint == null || coffinInterior == null)
        {
            hasPrevious = false;
            sampleCount = 0;
            armed = true;
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        Transform area = coffinInterior.transform;
        float scaleY = Mathf.Abs(area.lossyScale.y) > 0.0001f ? Mathf.Abs(area.lossyScale.y) : 1f;
        // 관 기준 높이(m). 0 = 관 안쪽 중심, 양수 = 뚜껑 쪽.
        float height = (area.InverseTransformPoint(headPoint.position).y - coffinInterior.center.y) * scaleY;
        float ceiling = coffinInterior.size.y * 0.5f * scaleY;

        if (hasPrevious)
            AddSample(Time.time, (height - previousHeight) / dt);
        previousHeight = height;
        hasPrevious = true;

        bool inZone = height >= ceiling - hitZoneDepth;
        if (inZone && armed)
        {
            float peak = PeakUpwardSpeed();
            if (peak >= RequiredSpeed)
                TryLandStrike(peak, "휘두름");
        }
        else if (!armed && height < ceiling - hitZoneDepth - rearmDistance)
        {
            armed = true;
        }
    }

    private void TryLandStrike(float speed, string source)
    {
        if (Time.time - lastHitTime < cooldown)
            return;

        Vector3 point = headPoint != null ? headPoint.position : transform.position;
        bool accepted = target != null && target.RegisterHit(point, speed);
        if (!accepted)
        {
            if (target == null)
                Debug.LogWarning("[망치] BreakableCoffin이 연결되지 않았습니다.", this);
            return;
        }

        lastHitTime = Time.time;
        armed = false;
        sampleCount = 0;
        SendHaptics();
        Debug.Log($"[망치] 타격 인정 ({source}, {speed:F2} m/s, 기준 {RequiredSpeed:F2})", this);
        StrikeLanded?.Invoke(target.HitCount);
    }

    private void AddSample(float time, float speed)
    {
        sampleTimes[sampleHead] = time;
        sampleSpeeds[sampleHead] = speed;
        sampleHead = (sampleHead + 1) % SampleCapacity;
        sampleCount = Mathf.Min(sampleCount + 1, SampleCapacity);
    }

    private float PeakUpwardSpeed()
    {
        float now = Time.time;
        float peak = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            int index = (sampleHead - 1 - i + SampleCapacity) % SampleCapacity;
            if (now - sampleTimes[index] > speedWindow)
                break;
            peak = Mathf.Max(peak, sampleSpeeds[index]);
        }

        return peak;
    }

    private void SendHaptics()
    {
        if (hapticAmplitude <= 0f || hapticDuration <= 0f || grab == null)
            return;

        UnityEngine.XR.XRNode node = grab.IsHeldByLeftHand
            ? UnityEngine.XR.XRNode.LeftHand
            : UnityEngine.XR.XRNode.RightHand;
        var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
            device.SendHapticImpulse(0u, hapticAmplitude, hapticDuration);
    }
}
