using UnityEngine;

/// <summary>
/// 매달린 양철통을 천장 판(TinCanChain.CeilingAnchor)을 축으로 진자처럼 흔듭니다. 실행할 때 HandBlockers가 통에 붙입니다(씬 변경 없음).
/// 손·든 물체가 통을 밀면(HandBlockers가 손을 표면에서 멈출 때의 겹친 깊이) 그만큼 밀려 기울고, 놓으면 흔들리다 잦아듭니다.
/// 망치로 세게 치면 한 프레임 겹침이 커서 크게 흔들립니다(타격 횟수에는 넣지 않음).
/// 최대 각도를 넘지 않고, 관 벽·뚜껑에 닿지 않게 기울기를 줄입니다(왼쪽 벽 쪽은 거의 안 흔들림).
/// 번호판이 열려 있거나 뚜껑이 열리는 동안에는 제자리로 돌아가 멈춥니다(자물쇠 조작·망치 낙하 방해 안 함).
/// 소리('탁')는 나중에 소리 작업 때 Hit 이벤트에 연결합니다.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(34600)] // 잡기(34000)·망치 휘두르기 뒤, 체인(34700) 앞
public sealed class TinCanSway : MonoBehaviour
{
    [Header("흔들림")]
    [Tooltip("켜면 손·물체가 밀 때 통이 흔들립니다.")]
    [SerializeField] private bool swayEnabled = true;
    [Tooltip("한 번 왕복하는 시간(초). 짧을수록 빨리 흔들립니다.")]
    [SerializeField, Range(0.3f, 3f)] private float period = 0.8f;
    [Tooltip("흔들림이 거의 멈출 때까지 걸리는 시간(초)")]
    [SerializeField, Range(0.3f, 5f)] private float settleTime = 1.5f;
    [Tooltip("최대 기울기(도)")]
    [SerializeField, Range(1f, 30f)] private float maxAngle = 12f;
    [Tooltip("미는 세기. 손이 통에 1cm 겹쳐 계속 누를 때 기울어지는 정도가 이 값에 비례합니다.")]
    [SerializeField, Range(0f, 3000f)] private float pushStrength = 600f;
    [Tooltip("통과 관 벽·뚜껑 사이에 남길 여유(m)")]
    [SerializeField, Range(0f, 0.03f)] private float wallMargin = 0.005f;

    [Header("멈춤")]
    [Tooltip("번호판이 열려 있거나 뚜껑이 열리는 동안 제자리로 돌아가는 빠르기")]
    [SerializeField, Range(1f, 30f)] private float settleBackSpeed = 8f;

    /// <summary>통이 밀린 순간(겹친 깊이 m). 소리 작업 때 '탁' 소리를 연결할 자리입니다.</summary>
    public event System.Action<float> Hit;

    private TinCanChain chain;
    private TinCanBlocker blocker;
    private CombinationLockPuzzle puzzle;
    private GameFlowManager flow;
    private HangingTinCanController can;
    private BoxCollider coffinInterior;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private Vector3 pivot;
    private bool initialized;

    private Vector3 tilt;            // 회전 벡터(라디안, 축 × 각도). 수평 성분만 씀
    private Vector3 angularVelocity; // 라디안/초
    private Vector3 framePush;       // 이번 프레임에 들어온 가장 큰 밀기(월드, 통 안쪽 방향 × 깊이)
    private Vector3 framePoint;
    private float lastHitTime = -10f;
    private Vector3[] restCorners;

    public float CurrentAngle => tilt.magnitude * Mathf.Rad2Deg;
    public Vector3 Pivot => pivot;
    public bool IsReady => initialized;
    public float MaxAngle => maxAngle;
    public float SettleTime => settleTime;

    private void OnEnable()
    {
        HandBlockers.Contact += OnContact;
    }

    private void OnDisable()
    {
        HandBlockers.Contact -= OnContact;
    }

    private void Start()
    {
        chain = GetComponent<TinCanChain>();
        blocker = GetComponent<TinCanBlocker>();
        puzzle = GetComponent<CombinationLockPuzzle>();
        can = GetComponent<HangingTinCanController>();
        flow = FindFirstObjectByType<GameFlowManager>();
        coffinInterior = chain != null ? chain.CoffinInterior : null;
        restPosition = transform.position;
        restRotation = transform.rotation;

        if (chain != null && chain.IsReady)
        {
            pivot = chain.CeilingAnchor;
        }
        else
        {
            Transform body = blocker != null ? blocker.BodyTransform : null;
            Vector3 up = coffinInterior != null ? coffinInterior.transform.up : Vector3.up;
            pivot = (body != null ? body.position : transform.position) + up * 0.07f;
            Debug.LogWarning("[통 흔들림] 체인이 없어 통 윗면 7cm 위를 축으로 씁니다.", this);
        }

        CaptureRestCorners();
        initialized = true;
        if (coffinInterior != null && !FitsInside(Vector3.zero))
            Debug.LogWarning("[통 흔들림] 제자리에서도 통이 관 벽 여유 안에 들어가지 않습니다. Wall Margin을 줄이거나 메뉴 9를 다시 실행하세요.", this);
        Debug.Log($"[통 흔들림] 준비: 축={pivot:F3}, 주기 {period:F2}초, 잦아듦 {settleTime:F1}초, 최대 {maxAngle:F0}도", this);
    }

    private void OnContact(object owner, Vector3 point, Vector3 push)
    {
        if (owner == null || blocker == null || !ReferenceEquals(owner, blocker))
            return;
        // 타이틀·깨어나는 중의 손 위치 보정(PC 시작 손 겹침, VR 시점 재설정)으로 생긴 밀림은 흔들림에 넣지 않습니다(step10).
        if (flow != null && flow.State != GameFlowManager.GameState.Playing)
            return;

        // push는 손을 꺼내는 방향 → 통은 반대 방향으로 밀림
        Vector3 into = -push;
        if (into.sqrMagnitude > framePush.sqrMagnitude)
        {
            framePush = into;
            framePoint = point;
        }
    }

    private void LateUpdate()
    {
        if (!initialized)
            return;

        Step(Time.deltaTime, framePush, framePoint);
        framePush = Vector3.zero;
        ApplyPose();
    }

    /// <summary>한 스텝 진행합니다(자동 점검이 시간을 앞당겨 돌릴 때도 씀).</summary>
    public void Step(float dt, Vector3 pushInto, Vector3 contactPoint)
    {
        if (dt <= 0f)
            return;
        dt = Mathf.Min(dt, 0.05f);

        bool hold = !swayEnabled || (puzzle != null && puzzle.IsPanelOpen) || (can != null && can.IsOpen && IsLidAnimating());
        if (hold)
        {
            float k = 1f - Mathf.Exp(-settleBackSpeed * dt);
            tilt = Vector3.Lerp(tilt, Vector3.zero, k);
            angularVelocity = Vector3.Lerp(angularVelocity, Vector3.zero, k);
            return;
        }

        Vector3 up = UpAxis();
        if (pushInto.sqrMagnitude > 1e-10f)
        {
            Vector3 arm = contactPoint - pivot;
            Vector3 axis = Vector3.Cross(arm, pushInto);
            axis = Vector3.ProjectOnPlane(axis, up); // 수평 축으로만 기울임(통이 제자리에서 돌지 않게)
            if (axis.sqrMagnitude > 1e-12f)
            {
                float depth = pushInto.magnitude;
                angularVelocity += axis.normalized * (pushStrength * depth * dt); // 1cm로 계속 누르면 약 6도(기본값)
                if (Time.time - lastHitTime > 0.25f && depth > 0.005f)
                {
                    lastHitTime = Time.time;
                    Hit?.Invoke(depth);
                }
            }
        }

        float omega = 2f * Mathf.PI / Mathf.Max(0.05f, period);
        float damping = 2f * 3f / Mathf.Max(0.1f, settleTime); // 진폭이 settleTime 뒤 약 5%(e^-3)
        Vector3 acceleration = -omega * omega * tilt - damping * angularVelocity;
        angularVelocity += acceleration * dt;
        tilt += angularVelocity * dt;
        tilt = Vector3.ProjectOnPlane(tilt, up);

        // 최대 각도
        float maxRad = maxAngle * Mathf.Deg2Rad;
        if (tilt.magnitude > maxRad)
        {
            Vector3 dir = tilt.normalized;
            tilt = dir * maxRad;
            float outward = Vector3.Dot(angularVelocity, dir);
            if (outward > 0f)
                angularVelocity -= dir * outward;
        }

        // 관 벽·뚜껑에 닿지 않게 기울기를 줄임
        if (coffinInterior != null && !FitsInside(tilt))
        {
            float lo = 0f;
            float hi = 1f;
            for (int i = 0; i < 8; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (FitsInside(tilt * mid))
                    lo = mid;
                else
                    hi = mid;
            }

            Vector3 dir = tilt.sqrMagnitude > 1e-12f ? tilt.normalized : Vector3.zero;
            tilt *= lo;
            float outward = Vector3.Dot(angularVelocity, dir);
            if (outward > 0f)
                angularVelocity -= dir * outward * 1.5f; // 벽에 닿으면 살짝 되튐
        }
    }

    public void ApplyPose()
    {
        Quaternion swing = TiltRotation(tilt);
        transform.SetPositionAndRotation(pivot + swing * (restPosition - pivot), swing * restRotation);
    }

    /// <summary>자동 점검용: 현재 상태를 저장/복원합니다.</summary>
    public void GetState(out Vector3 tiltOut, out Vector3 velocityOut)
    {
        tiltOut = tilt;
        velocityOut = angularVelocity;
    }

    public void SetState(Vector3 tiltIn, Vector3 velocityIn)
    {
        tilt = tiltIn;
        angularVelocity = velocityIn;
    }

    /// <summary>자동 점검용: 이 기울기에서 통(몸체)이 관 벽·뚜껑 안에 있는지</summary>
    public bool FitsInside(Vector3 testTilt)
    {
        if (coffinInterior == null || restCorners == null)
            return true;

        Quaternion swing = TiltRotation(testTilt);
        Transform area = coffinInterior.transform;
        Vector3 half = coffinInterior.size * 0.5f;
        Vector3 min = coffinInterior.center - half;
        Vector3 max = coffinInterior.center + half;
        Vector3 scale = area.lossyScale;
        Vector3 m = new Vector3(
            wallMargin / Mathf.Max(1e-4f, Mathf.Abs(scale.x)),
            wallMargin / Mathf.Max(1e-4f, Mathf.Abs(scale.y)),
            wallMargin / Mathf.Max(1e-4f, Mathf.Abs(scale.z)));

        foreach (Vector3 corner in restCorners)
        {
            Vector3 p = area.InverseTransformPoint(pivot + swing * (corner - pivot));
            if (p.x < min.x + m.x || p.x > max.x - m.x || p.y > max.y - m.y || p.z < min.z + m.z || p.z > max.z - m.z)
                return false;
        }

        return true;
    }

    /// <summary>제자리 자세에서 몸체 상자 모서리 8개(월드)를 저장합니다.</summary>
    private void CaptureRestCorners()
    {
        if (blocker == null || blocker.BodyTransform == null)
            return;
        Transform body = blocker.BodyTransform;
        Vector3 h = blocker.BodySize * 0.5f;
        restCorners = new Vector3[8];
        for (int corner = 0; corner < 8; corner++)
        {
            restCorners[corner] = body.TransformPoint(blocker.BodyCenter + new Vector3(
                (corner & 1) == 0 ? -h.x : h.x,
                (corner & 2) == 0 ? -h.y : h.y,
                (corner & 4) == 0 ? -h.z : h.z));
        }
    }

    private bool IsLidAnimating()
    {
        // 뚜껑이 열리기 시작한 뒤 잠깐(열리는 동안)만 멈춥니다.
        return Time.time - openedTime < 1f;
    }

    private float openedTime = -10f;
    private bool wasOpen;

    private void Update()
    {
        if (can != null && can.IsOpen && !wasOpen)
            openedTime = Time.time;
        wasOpen = can != null && can.IsOpen;
    }

    private Vector3 UpAxis() => coffinInterior != null ? coffinInterior.transform.up : Vector3.up;

    private static Quaternion TiltRotation(Vector3 rotationVector)
    {
        float angle = rotationVector.magnitude;
        return angle > 1e-6f ? Quaternion.AngleAxis(angle * Mathf.Rad2Deg, rotationVector / angle) : Quaternion.identity;
    }
}
