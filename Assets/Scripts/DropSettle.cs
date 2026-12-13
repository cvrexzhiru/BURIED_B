using UnityEngine;

/// <summary>
/// 손에 쥔 물체(라이터·망치)를 놓았을 때 실제 물건처럼 떨어지고 눕게 합니다.
/// 1) 놓는 순간 손의 움직임(속도·회전)을 이어받아 떨어집니다. 손이 멈춰 있으면 그대로 아래로 떨어집니다.
///    손에서 빠져나갈 때의 작은 흔들림도 조금 더합니다.
/// 2) 떨어진 뒤 거의 멈췄는데도 똑바로 서 있으면(바닥이 평평한 라이터, 머리로 선 망치 등)
///    살짝 기울여 넘어지게 합니다. 좁은 관 바닥에서 물건이 반듯이 서 있는 일은 드물기 때문입니다.
/// 놓자마자 공중에서 눕혀 버리는 방식은 물체가 순간 회전해 부자연스러우므로 쓰지 않습니다.
/// </summary>
[DefaultExecutionOrder(34200)] // 잡기 컴포넌트(34000)가 쥔 자세를 적용한 뒤 손 움직임을 잽니다.
public sealed class DropSettle : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private LighterInteractionController grab;
    [SerializeField] private Rigidbody body;

    [Header("놓을 때")]
    [Tooltip("놓는 순간 손의 속도·회전을 이어받습니다(던지기·떨어뜨리기).")]
    [SerializeField] private bool inheritHandMotion = true;
    [SerializeField, Range(0f, 6f)] private float maxReleaseSpeed = 2.5f;
    [SerializeField, Range(0f, 20f)] private float maxReleaseSpin = 10f;
    [Tooltip("손에서 빠져나갈 때 더하는 작은 회전(rad/s) 범위입니다.")]
    [SerializeField] private Vector2 releaseWobble = new Vector2(0.4f, 1.2f);

    [Header("눕히기")]
    [Tooltip("물체의 긴 축(로컬). 이 축이 관 위쪽과 가까우면 '서 있다'고 봅니다.")]
    [SerializeField] private Vector3 longAxisLocal = Vector3.up;
    [Tooltip("긴 축이 관 위·아래 방향과 이 각도(도) 안이면 서 있는 것으로 봅니다.")]
    [SerializeField, Range(5f, 60f)] private float standingAngle = 30f;
    [SerializeField, Range(0.01f, 0.5f)] private float restSpeed = 0.06f;
    [SerializeField, Range(0.05f, 3f)] private float restSpin = 0.6f;
    [Tooltip("이 시간(초) 동안 거의 멈춰 있어야 넘어뜨립니다.")]
    [SerializeField, Range(0.05f, 2f)] private float restTime = 0.25f;
    [Tooltip("넘어뜨릴 때 물체 윗부분을 옆으로 미는 속도(m/s). 바닥이 평평한 라이터도 넘어가도록 위쪽을 밉니다.")]
    [SerializeField, Range(0.1f, 3f)] private float tipPush = 0.9f;
    [SerializeField, Range(1, 6)] private int maxTipAttempts = 3;
    [Tooltip("놓은 뒤 이 시간(초)까지만 지켜봅니다.")]
    [SerializeField, Range(1f, 15f)] private float watchDuration = 5f;

    [Tooltip("놓기·넘어뜨리기 로그를 Console에 남깁니다.")]
    [SerializeField] private bool logEvents = true;

    [Header("무게 중심 (선택)")]
    [Tooltip("켜면 무게 중심을 직접 정합니다. 망치는 머리 쪽이 무거워야 자연스럽게 머리부터 떨어집니다.")]
    [SerializeField] private bool overrideCenterOfMass;
    [SerializeField] private Vector3 centerOfMassLocal = new Vector3(0f, 0.08f, 0f);

    private bool hasSample;
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private Vector3 trackedVelocity;
    private Vector3 trackedSpin;

    private bool watching;
    private float watchElapsed;
    private float restElapsed;
    private int tipAttempts;

    private void Awake()
    {
        if (grab == null)
            grab = GetComponent<LighterInteractionController>();
        if (body == null)
            body = GetComponent<Rigidbody>();
        if (body != null && overrideCenterOfMass)
            body.centerOfMass = centerOfMassLocal;
    }

    private void OnEnable()
    {
        if (grab != null)
        {
            grab.Grabbed += OnGrabbed;
            grab.Released += OnReleased;
        }
    }

    private void OnDisable()
    {
        if (grab != null)
        {
            grab.Grabbed -= OnGrabbed;
            grab.Released -= OnReleased;
        }
    }

    private void OnGrabbed()
    {
        watching = false;
        hasSample = false;
        trackedVelocity = Vector3.zero;
        trackedSpin = Vector3.zero;
    }

    private void LateUpdate()
    {
        if (grab == null || !grab.IsHeld)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        if (hasSample)
        {
            Vector3 velocity = (position - lastPosition) / dt;
            (rotation * Quaternion.Inverse(lastRotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            Vector3 spin = float.IsFinite(axis.x) ? axis * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;

            // 최근 몇 프레임을 부드럽게 섞어 한 프레임의 튐을 줄입니다.
            const float blend = 0.5f;
            trackedVelocity = Vector3.Lerp(trackedVelocity, velocity, blend);
            trackedSpin = Vector3.Lerp(trackedSpin, spin, blend);
        }

        lastPosition = position;
        lastRotation = rotation;
        hasSample = true;
    }

    private void OnReleased()
    {
        hasSample = false;
        if (body == null || body.isKinematic)
            return;

        Vector3 velocity = Vector3.zero;
        Vector3 spin = Vector3.zero;
        if (inheritHandMotion)
        {
            velocity = Vector3.ClampMagnitude(trackedVelocity, maxReleaseSpeed);
            spin = Vector3.ClampMagnitude(trackedSpin, maxReleaseSpin);
        }

        // 손에서 빠져나갈 때의 작은 흔들림. 완벽하게 반듯이 떨어져 그대로 서 버리는 일을 막습니다.
        if (releaseWobble.y > 0f)
        {
            Vector3 up = UpAxis;
            Vector3 random = Vector3.ProjectOnPlane(Random.onUnitSphere, up);
            if (random.sqrMagnitude > 0.0001f)
                spin += random.normalized * Random.Range(releaseWobble.x, releaseWobble.y);
        }

        body.linearVelocity = velocity;
        body.angularVelocity = spin;
        body.WakeUp();
        if (logEvents)
            Debug.Log($"[떨어짐] {name} 놓음: 속도 {velocity.magnitude:F2}m/s, 회전 {spin.magnitude:F2}rad/s", this);

        watching = true;
        watchElapsed = 0f;
        restElapsed = 0f;
        tipAttempts = 0;
    }

    private void FixedUpdate()
    {
        if (!watching || body == null || body.isKinematic)
            return;

        float dt = Time.fixedDeltaTime;
        watchElapsed += dt;
        if (watchElapsed > watchDuration)
        {
            watching = false;
            return;
        }

        bool resting = body.IsSleeping() ||
            (body.linearVelocity.magnitude < restSpeed && body.angularVelocity.magnitude < restSpin);
        restElapsed = resting ? restElapsed + dt : 0f;
        if (restElapsed < restTime)
            return;

        restElapsed = 0f;
        Vector3 longAxis = transform.TransformDirection(longAxisLocal.normalized);
        Vector3 up = UpAxis;
        float tilt = Vector3.Angle(longAxis, up);
        bool standing = tilt < standingAngle || tilt > 180f - standingAngle;
        if (!standing)
        {
            watching = false; // 이미 누워 있음
            if (logEvents)
                Debug.Log($"[떨어짐] {name} 누움 (기울기 {tilt:F0}도)", this);
            return;
        }

        if (tipAttempts >= maxTipAttempts)
        {
            watching = false;
            if (logEvents)
                Debug.Log($"[떨어짐] {name} {maxTipAttempts}번 밀어도 서 있어 그대로 둡니다 (기울기 {tilt:F0}도)", this);
            return;
        }

        // 물체 위쪽 끝을 수평으로 밀어 바닥 모서리를 축으로 넘어지게 합니다.
        Vector3 pushDirection = Vector3.ProjectOnPlane(longAxis, up);
        if (pushDirection.sqrMagnitude < 0.0001f)
            pushDirection = Vector3.ProjectOnPlane(Random.onUnitSphere, up);
        pushDirection.Normalize();

        Vector3 pointingUp = Vector3.Dot(longAxis, up) >= 0f ? longAxis : -longAxis;
        Vector3 top = body.worldCenterOfMass + pointingUp * HalfLengthAlong(pointingUp);
        body.AddForceAtPosition(pushDirection * (tipPush * body.mass), top, ForceMode.Impulse);
        body.WakeUp();
        tipAttempts++;
        if (logEvents)
            Debug.Log($"[떨어짐] {name} 서 있어 넘어뜨림 {tipAttempts}회 (기울기 {tilt:F0}도)", this);
    }

    /// <summary>무게 중심에서 축 방향으로 물체 끝까지의 거리(Collider 경계 기준)입니다.</summary>
    private float HalfLengthAlong(Vector3 axis)
    {
        float half = 0.05f;
        bool found = false;
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c == null || !c.enabled || c.isTrigger)
                continue;

            Bounds b = c.bounds;
            Vector3 e = b.extents;
            float reach = Vector3.Dot(b.center - body.worldCenterOfMass, axis) +
                Mathf.Abs(axis.x) * e.x + Mathf.Abs(axis.y) * e.y + Mathf.Abs(axis.z) * e.z;
            half = found ? Mathf.Max(half, reach) : reach;
            found = true;
        }

        return Mathf.Max(0.01f, half);
    }

    private Vector3 UpAxis
    {
        get
        {
            BoxCollider area = grab != null ? grab.CoffinInterior : null;
            return area != null ? area.transform.up : Vector3.up;
        }
    }
}
