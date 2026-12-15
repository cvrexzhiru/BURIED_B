using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// VR에서 망치를 실제로 휘두르는 느낌을 만듭니다(PC는 HammerSwingPc가 맡음).
/// 1) 쥐는 자세: 잡는 순간의 월드 방향으로 고정하지 않고, 매 프레임 손(손가락 뿌리 마디)에 맞춰 쥡니다.
///    손잡이는 새끼손가락 → 검지 방향으로 주먹을 관통하고, 머리는 검지 쪽 끝, 때리는 면은 손가락(주먹 앞) 방향을 봅니다.
///    그래서 손목을 꺾거나 팔을 휘두르면 머리가 손잡이를 축으로 호를 그리며 움직입니다.
/// 2) 뚜껑에 막힘: 머리가 뚜껑을 뚫으려 하면 망치 전체를 아래로 옮기지 않고, 쥔 곳을 축으로 머리만 뚜껑에 멈추게 돌립니다.
/// 3) 타격 효과: 타격이 인정되면(HammerStrike) 머리가 살짝 튕겨 나오고, 묵직한 소리와 두 번 이어지는 진동이 납니다.
///    세기가 모자라 그냥 닿기만 하면 가벼운 '톡' 소리와 약한 진동만 납니다.
/// 실행 순서: 손 보정(32000) 뒤, 잡기(34000)가 자세를 적용하기 전에 SetHeldPoseOverride로 자세를 넘깁니다.
/// </summary>
[DefaultExecutionOrder(33950)]
public sealed class HammerSwingVr : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private LighterInteractionController grab;
    [SerializeField] private HammerStrike strike;

    [Header("쥐는 자세")]
    [Tooltip("손잡이 끝에서 쥐는 곳까지 거리(m). 길수록 망치를 짧게 쥡니다.")]
    [SerializeField, Range(0f, 0.15f)] private float gripFromHandleEnd = 0.05f;
    [Tooltip("손잡이 축을 중심으로 때리는 면을 돌리는 각도(도). 0이면 주먹 앞(손가락) 방향을 봅니다.")]
    [SerializeField, Range(-90f, 90f)] private float faceRoll;
    [Tooltip("머리를 손가락 쪽(+)/손목 쪽(-)으로 기울이는 각도(도).")]
    [SerializeField, Range(-60f, 60f)] private float headPitch = 10f;

    [Header("뚜껑에 막힘")]
    [SerializeField] private bool blockAtLid = true;
    [Tooltip("망치 머리 중심에서 때리는 면까지 거리(m). 머리가 뚜껑에 멈추는 높이를 정합니다.")]
    [SerializeField, Range(0f, 0.08f)] private float headRadius = 0.03f;
    [Tooltip("뚜껑과 머리 사이에 남길 틈(m)")]
    [SerializeField, Range(0f, 0.03f)] private float lidClearance = 0.004f;

    [Header("타격 반동")]
    [Tooltip("타격 뒤 머리가 아래로 튕기는 각도(도)")]
    [SerializeField, Range(0f, 40f)] private float recoilAngle = 14f;
    [SerializeField, Range(0.05f, 0.6f)] private float recoilTime = 0.2f;

    [Header("소리")]
    [SerializeField] private bool playSounds = true;
    [Tooltip("비워 두면 실행할 때 나무를 치는 소리를 만들어 씁니다.")]
    [SerializeField] private AudioClip strikeClip;
    [SerializeField] private AudioClip contactClip;
    [SerializeField, Range(0f, 1f)] private float strikeVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float contactVolume = 0.45f;

    [Header("진동")]
    [SerializeField, Range(0f, 1f)] private float strikeHaptic = 1f;
    [SerializeField, Range(0f, 0.5f)] private float strikeHapticTime = 0.12f;
    [SerializeField, Range(0f, 1f)] private float strikeAfterHaptic = 0.45f;
    [SerializeField, Range(0f, 1f)] private float contactHaptic = 0.35f;

    private static readonly List<XRDisplaySubsystem> XrDisplays = new List<XRDisplaySubsystem>();
    private static readonly string[] Fingers = { "Index", "Middle", "Ring", "Pinky" };

    private bool measured;
    private Vector3 gripLocal;
    private Vector3 headLocal;

    private Transform handAnchor;
    private Transform indexRoot;
    private Transform pinkyRoot;
    private Transform middleRoot;
    private readonly List<Transform> gripJoints = new List<Transform>();

    private AudioSource audioSource;
    private float recoilStart = float.NegativeInfinity;
    private bool wasBlocked;
    private bool contactPending;
    private float contactTime;
    private float lastStrikeTime = float.NegativeInfinity;

    private void Awake()
    {
        if (grab == null)
            grab = GetComponent<LighterInteractionController>();
        if (strike == null)
            strike = GetComponent<HammerStrike>();
    }

    private void OnEnable()
    {
        if (strike != null)
            strike.StrikeLanded += OnStrikeLanded;
    }

    private void OnDisable()
    {
        if (strike != null)
            strike.StrikeLanded -= OnStrikeLanded;
    }

    private void LateUpdate()
    {
        if (grab == null || !grab.IsHeld || !IsXrActive())
        {
            wasBlocked = false;
            contactPending = false;
            return;
        }

        Transform anchor = grab.HoldingAnchor;
        if (anchor == null || !grab.TryGetHeldBasePose(out Vector3 basePosition, out Quaternion baseRotation))
            return;

        EnsureMeasured();
        ResolveHand(anchor);

        // 1) 손에 맞춘 방향
        Vector3 longAxis, faceAxis, grip;
        if (!TryGetHandFrame(anchor, out longAxis, out faceAxis, out grip))
            return;

        faceAxis = Quaternion.AngleAxis(faceRoll, longAxis) * faceAxis;
        Vector3 pitchAxis = Vector3.Cross(longAxis, faceAxis).normalized;
        // 양(+)의 각도면 손잡이 → 머리 방향이 주먹 앞(손가락) 쪽으로 기웁니다.
        longAxis = Quaternion.AngleAxis(headPitch, pitchAxis) * longAxis;
        faceAxis = Quaternion.AngleAxis(headPitch, pitchAxis) * faceAxis;

        Vector3 longLocal = grab.LongitudinalLocalAxis.normalized;
        Vector3 faceLocal = Vector3.ProjectOnPlane(grab.FaceLocalAxis, longLocal).normalized;
        if (faceLocal.sqrMagnitude < 0.5f)
            return;
        Quaternion localFrame = Quaternion.LookRotation(longLocal, faceLocal);
        Quaternion worldFrame = Quaternion.LookRotation(longAxis, faceAxis);
        Quaternion rotation = worldFrame * Quaternion.Inverse(localFrame);

        Vector3 scale = transform.lossyScale;
        Vector3 HeadAt(Quaternion r) => grip + r * Vector3.Scale(scale, headLocal - gripLocal);

        // 2) 타격 반동: 머리를 쥔 곳 기준으로 잠깐 아래로 튕깁니다.
        Vector3 up = CoffinUp;
        float recoilT = (Time.time - recoilStart) / recoilTime;
        if (recoilT >= 0f && recoilT < 1f && recoilAngle > 0f)
        {
            float envelope = Mathf.Sin(recoilT * Mathf.PI) * (1f - recoilT * 0.5f);
            rotation = RotateHeadDown(rotation, grip, HeadAt(rotation), up, recoilAngle * envelope);
        }

        // 3) 뚜껑에 막힘: 머리가 뚜껑 높이를 넘으면 쥔 곳을 축으로 돌려 뚜껑 바로 아래에 멈춥니다.
        bool blocked = false;
        if (blockAtLid && TryGetCeiling(out float ceiling))
        {
            Vector3 head = HeadAt(rotation);
            float limit = ceiling - headRadius - lidClearance;
            float headHeight = Vector3.Dot(head, up);
            if (headHeight > limit)
            {
                Vector3 v = head - grip;
                float length = v.magnitude;
                if (length > 0.001f)
                {
                    float current = Mathf.Asin(Mathf.Clamp(Vector3.Dot(v, up) / length, -1f, 1f));
                    float target = Mathf.Asin(Mathf.Clamp((limit - Vector3.Dot(grip, up)) / length, -1f, 1f));
                    float angle = (current - target) * Mathf.Rad2Deg;
                    if (angle > 0.05f)
                    {
                        rotation = RotateHeadDown(rotation, grip, head, up, angle);
                        blocked = true;
                    }
                }
            }
        }

        UpdateContactFeedback(blocked);

        // 4) 잡기 컴포넌트에 넘기기: 기본 자세(base)를 원하는 자세로 바꾸는 회전·이동입니다.
        Vector3 desiredPosition = grip - rotation * Vector3.Scale(scale, gripLocal);
        Quaternion delta = rotation * Quaternion.Inverse(baseRotation);
        Vector3 pivot = anchor.position;
        Vector3 offset = desiredPosition - (pivot + delta * (basePosition - pivot));
        grab.SetHeldPoseOverride(delta, offset);
    }

    // ───────────── 손 기준 방향 ─────────────

    private bool TryGetHandFrame(Transform anchor, out Vector3 longAxis, out Vector3 faceAxis, out Vector3 grip)
    {
        longAxis = faceAxis = grip = Vector3.zero;
        if (indexRoot != null && pinkyRoot != null && middleRoot != null)
        {
            longAxis = indexRoot.position - pinkyRoot.position;              // 새끼 → 검지: 손잡이 → 머리
            faceAxis = Vector3.ProjectOnPlane(middleRoot.position - anchor.position, longAxis); // 주먹 앞(손가락 방향)
            Vector3 sum = Vector3.zero;
            foreach (Transform joint in gripJoints)
                sum += joint.position;
            grip = gripJoints.Count > 0 ? sum / gripJoints.Count : (indexRoot.position + pinkyRoot.position) * 0.5f;
        }

        if (longAxis.sqrMagnitude < 1e-6f || faceAxis.sqrMagnitude < 1e-6f)
            return false;

        longAxis.Normalize();
        faceAxis.Normalize();
        return true;
    }

    private void ResolveHand(Transform anchor)
    {
        if (anchor == handAnchor)
            return;

        handAnchor = anchor;
        gripJoints.Clear();
        string side = anchor.name.EndsWith("_R", System.StringComparison.Ordinal) ? "_R" : "_L";
        indexRoot = FindJoint(anchor, "Index", side);
        middleRoot = FindJoint(anchor, "Middle", side);
        pinkyRoot = FindJoint(anchor, "Pinky", side);
        foreach (string finger in Fingers)
        {
            Transform a = FindDescendant(anchor, finger + "A" + side);
            Transform b = FindDescendant(anchor, finger + "B" + side);
            if (a != null)
                gripJoints.Add(a);
            if (b != null)
                gripJoints.Add(b);
        }

        if (indexRoot == null || pinkyRoot == null || middleRoot == null)
            Debug.LogWarning($"[망치 VR] {anchor.name} 아래에서 손가락 마디를 찾지 못해 손에 맞춰 쥘 수 없습니다.", this);
    }

    private static Transform FindJoint(Transform root, string finger, string side)
    {
        return FindDescendant(root, finger + "A" + side) ?? FindDescendant(root, finger + "B" + side);
    }

    /// <summary>처음 쥘 때 망치 모델에서 머리 위치와 쥐는 곳(손잡이 끝에서 gripFromHandleEnd)을 잽니다.</summary>
    private void EnsureMeasured()
    {
        if (measured)
            return;
        measured = true;

        Vector3 longLocal = grab.LongitudinalLocalAxis.normalized;
        headLocal = strike != null && strike.HeadPoint != null
            ? transform.InverseTransformPoint(strike.HeadPoint.position)
            : longLocal * 0.1f;

        float handleEnd = float.PositiveInfinity;
        foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(false))
        {
            var meshRenderer = filter.GetComponent<MeshRenderer>();
            if (filter.sharedMesh == null || meshRenderer == null || !meshRenderer.enabled)
                continue;
            Bounds b = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                Vector3 local = transform.InverseTransformPoint(filter.transform.TransformPoint(p));
                handleEnd = Mathf.Min(handleEnd, Vector3.Dot(local, longLocal));
            }
        }

        if (float.IsPositiveInfinity(handleEnd))
            handleEnd = Vector3.Dot(headLocal, longLocal) - 0.25f;

        Vector3 axisOffset = headLocal - longLocal * Vector3.Dot(headLocal, longLocal);
        gripLocal = axisOffset + longLocal * (handleEnd + gripFromHandleEnd);
        Debug.Log($"[망치 VR] 쥐는 곳: 손잡이 끝에서 {gripFromHandleEnd:F2}m, 쥔 곳 → 머리 " +
                  $"{Vector3.Scale(transform.lossyScale, headLocal - gripLocal).magnitude:F2}m", this);
    }

    // ───────────── 뚜껑·반동 ─────────────

    private Vector3 CoffinUp
    {
        get
        {
            BoxCollider area = grab.CoffinInterior;
            return area != null ? area.transform.up.normalized : Vector3.up;
        }
    }

    private bool TryGetCeiling(out float ceiling)
    {
        ceiling = 0f;
        BoxCollider area = grab.CoffinInterior;
        if (area == null)
            return false;
        Vector3 top = area.transform.TransformPoint(area.center + Vector3.up * area.size.y * 0.5f);
        ceiling = Vector3.Dot(top, CoffinUp);
        return true;
    }

    /// <summary>쥔 곳(grip)을 축으로 머리를 위쪽(up)에서 멀어지는 쪽으로 angle(도)만큼 돌린 자세입니다.</summary>
    private static Quaternion RotateHeadDown(Quaternion rotation, Vector3 grip, Vector3 head, Vector3 up, float angle)
    {
        Vector3 v = head - grip;
        Vector3 axis = Vector3.Cross(v, up);
        if (axis.sqrMagnitude < 1e-8f)
            axis = Vector3.Cross(rotation * Vector3.right, up);
        if (axis.sqrMagnitude < 1e-8f)
            return rotation;
        return Quaternion.AngleAxis(-angle, axis.normalized) * rotation;
    }

    // ───────────── 효과 ─────────────

    private void UpdateContactFeedback(bool blocked)
    {
        if (blocked && !wasBlocked && Time.time - lastStrikeTime > 0.15f)
        {
            contactPending = true;
            contactTime = Time.time;
        }

        // 막힌 같은 순간 타격이 인정되지 않았으면(약하게 닿음) 가벼운 소리만 냅니다.
        if (contactPending && Time.time - contactTime > 0.06f)
        {
            contactPending = false;
            PlayClip(ContactClip, ContactUsesFile ? contactVolume * 0.5f : contactVolume);
            Haptic(contactHaptic, 0.04f);
        }

        wasBlocked = blocked;
    }

    private void OnStrikeLanded(int hitCount)
    {
        if (!IsXrActive())
            return;

        contactPending = false;
        lastStrikeTime = Time.time;
        recoilStart = Time.time;
        // 나무 타격 파일 조각이 있으면 관(CoffinHitDebris)이 맞은 자리에서 내므로 여기서는 내지 않습니다(두 번 겹침 방지).
        if (strikeClip != null || !BuriedSfx.Has("hammer_hit"))
            PlayClip(StrikeClip, strikeVolume);
        StartCoroutine(StrikeHapticRoutine());
    }

    private IEnumerator StrikeHapticRoutine()
    {
        Haptic(strikeHaptic, strikeHapticTime);
        yield return new WaitForSeconds(strikeHapticTime);
        Haptic(strikeAfterHaptic, 0.1f);
    }

    private void Haptic(float amplitude, float duration)
    {
        if (amplitude <= 0f || grab == null)
            return;
        XRNode node = grab.IsHeldByLeftHand ? XRNode.LeftHand : XRNode.RightHand;
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
            device.SendHapticImpulse(0u, amplitude, duration);
    }

    private void PlayClip(AudioClip clip, float volume)
    {
        if (!playSounds || clip == null || volume <= 0f)
            return;

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = 0.3f;
            audioSource.maxDistance = 4f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
        }

        audioSource.pitch = Random.Range(0.94f, 1.06f);
        audioSource.PlayOneShot(clip, volume);
    }

    private AudioClip StrikeClip
    {
        get
        {
            if (strikeClip == null)
                strikeClip = MakeKnock("HammerStrike_Generated", 0.5f,
                    new[] { 92f, 151f, 236f, 395f, 660f }, new[] { 0.6f, 0.45f, 0.35f, 0.22f, 0.12f },
                    new[] { 8f, 11f, 15f, 21f, 30f }, 0.55f, 50f, 0.35f, 0.95f, 11);
            return strikeClip;
        }
    }

    private bool ContactUsesFile => contactClip == null && BuriedSfx.Has("hammer_hit");

    private AudioClip ContactClip
    {
        get
        {
            // 약하게 닿기만 한 소리도 같은 나무 타격 조각을 작게 씁니다(코드로 만든 소리와 섞여 어색하지 않게).
            if (ContactUsesFile)
                return BuriedSfx.Get("hammer_hit");
            if (contactClip == null)
                contactClip = MakeKnock("HammerContact_Generated", 0.18f,
                    new[] { 230f, 410f, 740f }, new[] { 0.5f, 0.3f, 0.15f }, new[] { 30f, 40f, 55f },
                    0.25f, 90f, 0.1f, 0.6f, 23);
            return contactClip;
        }
    }

    /// <summary>
    /// 나무를 두드리는 소리를 만듭니다: 낮은 울림(감쇠하는 사인파 여러 개) + 처음 순간의 둔탁한 잡음 + 짧은 갈라지는 소리.
    /// </summary>
    private static AudioClip MakeKnock(string clipName, float seconds, float[] freqs, float[] amps, float[] decays,
        float thudAmount, float thudDecay, float crackAmount, float peak, int seed)
    {
        const int rate = 44100;
        int count = Mathf.CeilToInt(seconds * rate);
        var data = new float[count];
        var random = new System.Random(seed);
        float low = 0f, previousNoise = 0f;
        float max = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * 0.12f;                      // 둔탁한(낮은) 잡음
            float high = noise - previousNoise;                 // 갈라지는(높은) 잡음
            previousNoise = noise;

            float sample = 0f;
            for (int k = 0; k < freqs.Length; k++)
                sample += amps[k] * Mathf.Sin(2f * Mathf.PI * freqs[k] * t + k) * Mathf.Exp(-t * decays[k]);
            sample += thudAmount * low * 3f * Mathf.Exp(-t * thudDecay);
            sample += crackAmount * high * 0.5f * Mathf.Exp(-t * 140f);
            sample *= Mathf.Clamp01(t / 0.002f);                // 시작 딸깍임 방지
            data[i] = sample;
            max = Mathf.Max(max, Mathf.Abs(sample));
        }

        float gain = max > 0f ? peak / max : 1f;
        for (int i = 0; i < count; i++)
            data[i] *= gain;

        AudioClip clip = AudioClip.Create(clipName, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ───────────── 도우미 ─────────────

    internal static bool IsXrActive()
    {
        SubsystemManager.GetSubsystems(XrDisplays);
        foreach (XRDisplaySubsystem display in XrDisplays)
        {
            if (display.running)
                return true;
        }

        return false;
    }

    private static Transform FindDescendant(Transform root, string childName)
    {
        foreach (Transform child in root)
        {
            if (child.name == childName)
                return child;
            Transform found = FindDescendant(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
