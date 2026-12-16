using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// 관 뚜껑이 망치에 맞은 횟수를 세고, 정해진 횟수가 되면 부숩니다.
/// 맞을 때마다 맞은 자리에서 나뭇결(판자 길이 방향)을 따라 금이 갈라지고, 칠수록 길어지고 벌어집니다.
/// 결을 가로지르는 짧은 금은 판자 이음매에서 멈추고, 두 번째 타격부터는 옆 판자로 옮겨 가거나 틈 가장자리 나무 가시가 들뜹니다.
/// 땅속이라 금 사이로 빛은 새지 않고(어두운 틈), 부서지는 순간에만 뚜껑 조각이 위로 튀며 빛이 쏟아진 뒤
/// GameFlowManager.TriggerEscape()를 부릅니다.
/// 지금은 기본 도형으로 표현하며, 팀원의 부서지는 뚜껑 에셋이 오면 lidRenderers와 조각 표현만 바꾸면 됩니다.
/// </summary>
public sealed class BreakableCoffin : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private GameFlowManager gameFlow;
    [Tooltip("관 안쪽 공간(BoxCollider). 위쪽 방향과 뚜껑 크기를 여기서 읽습니다.")]
    [SerializeField] private BoxCollider coffinInterior;
    [Tooltip("관 뚜껑 안쪽 면(현재 CoffinInteriorCover). 금은 이 면 바로 아래에 생깁니다.")]
    [SerializeField] private Transform lidSurface;
    [Tooltip("부서질 때 숨길 뚜껑 Renderer들입니다.")]
    [SerializeField] private Renderer[] lidRenderers = Array.Empty<Renderer>();
    [Tooltip("부서질 때 끌 뚜껑 Collider들입니다.")]
    [SerializeField] private Collider[] lidColliders = Array.Empty<Collider>();
    [Tooltip("관 상자 메시. 부서질 때 맨 위 면을 지워 바깥(하늘)이 보이게 합니다. 메시가 Read/Write 가능해야 합니다.")]
    [SerializeField] private MeshFilter[] openTopMeshes = Array.Empty<MeshFilter>();

    [Header("타격")]
    [Tooltip("이 횟수만큼 맞으면 부서집니다(2026-12-16 사용자 요청으로 4 → 6).")]
    [SerializeField, Min(1)] private int breakAfterHits = 6;
    [Header("금 표현 (step13: 나뭇결 방향으로 쪼개짐)")]
    [Tooltip("틈 재질의 바탕. 실행할 때 복사해 아주 어두운 색(틈 뒤의 어둠·흙)으로 씁니다.")]
    [SerializeField] private Material crackMaterial;
    [Tooltip("(step13부터 쓰지 않음) 예전에 금 사이로 새던 빛 재질. 땅속이라 금으로는 빛이 새지 않고 부서지는 순간에만 빛이 쏟아집니다.")]
    [SerializeField] private Material lightLeakMaterial;
    [Tooltip("금을 뚜껑 면에서 안쪽으로 띄우는 거리(m)입니다. 너무 작으면 뚜껑과 겹쳐 깜빡입니다.")]
    [SerializeField, Range(0.001f, 0.02f)] private float surfaceOffset = 0.003f;
    [Tooltip("처음 칠 때 결을 따라 쪼개지는 금의 전체 길이(m) 범위")]
    [SerializeField] private Vector2 grainCrackLength = new Vector2(0.18f, 0.32f);
    [Tooltip("같은 금 근처를 다시 칠 때 금 양 끝이 더 뻗는 길이(m) 범위")]
    [SerializeField] private Vector2 grainCrackGrowth = new Vector2(0.06f, 0.12f);
    [Tooltip("처음 생긴 틈의 가장 넓은 폭(m). 머리카락처럼 가늘게 시작합니다.")]
    [SerializeField, Range(0.0005f, 0.01f)] private float crackStartGap = 0.004f;
    [Tooltip("타격마다 틈이 벌어지는 폭(m)")]
    [SerializeField, Range(0f, 0.01f)] private float crackGapPerHit = 0.003f;
    [Tooltip("틈이 벌어지는 최대 폭(m)")]
    [SerializeField, Range(0.002f, 0.03f)] private float crackMaxGap = 0.02f;
    [Tooltip("틈 양옆으로 드러나는 밝은 생나무 결의 폭(m)")]
    [SerializeField, Range(0f, 0.015f)] private float freshWoodRimWidth = 0.006f;
    [Tooltip("타격마다 결을 가로지르는 짧은 금 수(최소·최대). 판자 이음매에서 멈춥니다.")]
    [SerializeField] private Vector2Int crossCracksPerHit = new Vector2Int(1, 2);
    [Tooltip("두 번째 타격부터 금이 옆 판자로 옮겨 가는 확률")]
    [SerializeField, Range(0f, 1f)] private float hopToNeighborChance = 0.55f;
    [Tooltip("이 거리(m) 안을 다시 치면 새 금 대신 있던 금이 길어지고 벌어집니다.")]
    [SerializeField, Range(0.02f, 0.2f)] private float reuseCrackDistance = 0.07f;
    [Tooltip("두 번째 타격부터 틈 가장자리에서 아래로 들뜨는 나무 가시 수(결 방향 금 하나당)")]
    [SerializeField, Range(0, 6)] private int liftedSplinters = 3;
    [Tooltip("뚜껑 나무 텍스처 한 장에 든 판자 수. 텍스처 U 방향을 나뭇결, V 방향으로 판자가 놓인 것으로 보고 뚜껑 메시 UV에서 결 방향과 판자 이음매를 읽습니다(Planks024C = 12).")]
    [SerializeField, Range(1, 32)] private int texturePlanksPerTile = 12;

    [Header("파편·떨림")]
    [Tooltip("칠 때마다 뚜껑에서 떨어지는 작은 나뭇조각 수")]
    [SerializeField, Range(0, 8)] private int splintersPerHit = 3;
    [SerializeField, Range(1f, 10f)] private float splinterLifetime = 3f;
    [SerializeField, Range(0f, 0.03f)] private float lidShake = 0.008f;
    [SerializeField, Range(0f, 0.5f)] private float lidShakeDuration = 0.18f;

    [Header("뚜껑 처짐 (step13)")]
    [Tooltip("이 타격부터 뚜껑(안쪽 면)이 조금씩 내려앉습니다. 기본 4번째 타격(6번에 부서짐).")]
    [SerializeField, Min(1)] private int sagStartHit = 4;
    [Tooltip("처짐이 시작된 뒤 타격마다 내려앉는 거리(m)")]
    [SerializeField, Range(0f, 0.04f)] private float sagStepPerHit = 0.009f;
    [SerializeField, Range(0f, 0.05f)] private float sagLimit = 0.025f;
    [Tooltip("내려앉는 데 걸리는 시간(초)")]
    [SerializeField, Range(0.05f, 1f)] private float sagTime = 0.3f;

    [Header("부서짐")]
    [SerializeField, Range(2, 16)] private int pieceColumns = 2;
    [SerializeField, Range(2, 16)] private int pieceRows = 4;
    [SerializeField, Range(0.005f, 0.05f)] private float pieceThickness = 0.02f;
    [Tooltip("비어 있으면 뚜껑 Renderer의 재질을 씁니다.")]
    [SerializeField] private Material pieceMaterial;
    [SerializeField, Range(0f, 10f)] private float pieceSpeed = 3f;
    [SerializeField, Range(0.5f, 10f)] private float pieceLifetime = 4f;
    [Tooltip("켜면 상자 조각 대신 길쭉하고 끝이 쪼개진 판자 조각으로 부서집니다(step13).")]
    [SerializeField] private bool plankPieces = true;
    [Tooltip("판자 조각: 너비 방향 판자 수")]
    [SerializeField, Range(2, 10)] private int plankColumns = 5;
    [Tooltip("판자 조각: 판자 하나가 길이 방향으로 부러지는 조각 수")]
    [SerializeField, Range(1, 6)] private int plankSegments = 3;
    [Tooltip("부서질 때 켜는 빛(관 위쪽). 비어 있으면 빛 연출을 건너뜁니다.")]
    [SerializeField] private Light breakLight;
    [SerializeField, Range(0f, 30f)] private float breakLightIntensity = 8f;
    [SerializeField, Range(0f, 3f)] private float breakLightRampTime = 0.5f;
    [Tooltip("부서진 뒤 탈출 엔딩(흰 빛)으로 넘어가기까지의 시간(초)입니다.")]
    [SerializeField, Range(0f, 6f)] private float escapeDelaySeconds = 3f;

    [Header("소리 (선택)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private AudioClip breakClip;

    [Header("개발용 (에디터에서만)")]
    [Tooltip("Play 중 이 키를 누르면 망치 없이 뚜껑을 한 번 친 것으로 셉니다(파괴·탈출 흐름 테스트용). 빌드에서는 동작하지 않습니다. 글자 키는 XR Device Simulator가 쓰므로 기능 키를 씁니다.")]
    [SerializeField] private Key lidTestKey = Key.F7;

    [Header("이벤트")]
    public UnityEvent<int> onHit;
    public UnityEvent onBroken;

    /// <summary>(지금까지 맞은 횟수, 부서지는 횟수)</summary>
    public event Action<int, int> Hit;
    public event Action Broken;

    /// <summary>뚜껑이 맞은 자리(월드)와 타격 횟수. 부스러기 연출(CoffinHitDebris)이 받습니다.</summary>
    public event Action<Vector3, int> HitAtPoint;

    /// <summary>관 내부 영역(부스러기가 떨어질 바닥을 정할 때 씀)</summary>
    public BoxCollider CoffinInterior => coffinInterior;

    /// <summary>뚜껑 안쪽면 가운데(월드). 뚜껑 정보가 없으면 관 내부 윗면 가운데</summary>
    public Vector3 LidCenter
    {
        get
        {
            if (coffinInterior != null)
            {
                Vector3 top = coffinInterior.center + Vector3.up * (coffinInterior.size.y * 0.5f);
                return coffinInterior.transform.TransformPoint(top);
            }

            return lidSurface != null ? lidSurface.position : transform.position;
        }
    }

    /// <summary>타격마다 나오는 물리 나무 조각 수. 부스러기 연출(CoffinHitDebris)이 가루 느낌을 위해 실행 중에 줄입니다(씬 값은 그대로).</summary>
    public int SplintersPerHit
    {
        get => splintersPerHit;
        set => splintersPerHit = Mathf.Clamp(value, 0, 8);
    }

    /// <summary>뚜껑이 내려앉을 때(새 처짐 거리 m). CoffinWoodFx가 삐걱 소리에 씁니다.</summary>
    public event Action<float> Sagged;

    /// <summary>관 위쪽 방향(월드)</summary>
    public Vector3 UpDirection => UpAxis;
    /// <summary>뚜껑 안쪽 면(월드 위치). 지금 처진 만큼 포함</summary>
    public Transform LidSurface => lidSurface;
    /// <summary>지금 뚜껑이 내려앉은 거리(m)</summary>
    public float CurrentSag => currentSag;
    public bool UsesPlankPieces => plankPieces;
    public int PlankColumns => plankColumns;
    public int PlankSegments => plankSegments;
    /// <summary>(쓰지 않음) 예전 새는 빛 재질. 씬 설정 메뉴가 연결하는 필드라 남겨 둡니다.</summary>
    public Material LegacyLightLeakMaterial => lightLeakMaterial;

    /// <summary>점을 뚜껑 안쪽 면 위로 옮깁니다(관 벽 안쪽 범위로 제한). 흠집·흙 위치에 씁니다.</summary>
    public Vector3 ProjectToLid(Vector3 worldPoint) => ProjectOntoLid(worldPoint);

    /// <summary>타격 횟수에 따른 뚜껑 처짐 거리(m)</summary>
    public float SagFor(int hitCount)
    {
        if (hitCount < sagStartHit)
            return 0f;
        return Mathf.Min(sagLimit, (hitCount - sagStartHit + 1) * sagStepPerHit);
    }

    public int HitCount { get; private set; }
    public int HitsToBreak => breakAfterHits;
    /// <summary>부서진 뒤 탈출 엔딩(흰 빛)까지 기다리는 시간(초)</summary>
    public float EscapeDelay => escapeDelaySeconds;
    /// <summary>부서질 때 켜지는 빛(관 위쪽). CoffinOutsideFx가 달빛처럼 바꿉니다.</summary>
    public Light BreakLight => breakLight;
    public bool IsBroken { get; private set; }

    private Transform crackRoot;
    private Vector3 lidSurfaceRestLocalPosition;
    private Vector3 crackRootRestPosition;
    private Coroutine shakeRoutine;
    private Coroutine sagRoutine;
    private float currentSag;
    private Vector3 shakeOffsetWorld;
    private static Mesh cubeMesh;
    private readonly List<GameObject> spawnedPieces = new List<GameObject>();

    private void Awake()
    {
        if (lidSurface != null)
            lidSurfaceRestLocalPosition = lidSurface.localPosition;
        if (breakLight != null)
        {
            breakLight.intensity = 0f;
            breakLight.enabled = false;
        }
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (Application.isFocused && Keyboard.current != null && Keyboard.current[lidTestKey].wasPressedThisFrame)
            DebugHitOnce();
    }
#endif

    /// <summary>
    /// 망치가 뚜껑을 쳤을 때 부릅니다. 플레이 중이 아니거나 이미 부서졌으면 false를 돌려줍니다.
    /// </summary>
    public bool RegisterHit(Vector3 worldPoint, float speed)
    {
        if (IsBroken)
            return false;
        if (gameFlow != null && gameFlow.State != GameFlowManager.GameState.Playing)
            return false;

        HitCount++;
        Debug.Log($"[관 파괴] 타격 {HitCount}/{breakAfterHits} (속도 {speed:F2} m/s)", this);

        SpawnCrack(worldPoint);
        SpawnSplinters(worldPoint);
        PlayClip(hitClip);
        HitAtPoint?.Invoke(worldPoint, HitCount);
        if (shakeRoutine != null)
            StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine());

        float sag = SagFor(HitCount);
        if (sag > currentSag + 0.0001f && HitCount < breakAfterHits)
        {
            if (sagRoutine != null)
                StopCoroutine(sagRoutine);
            sagRoutine = StartCoroutine(SagRoutine(sag));
            Sagged?.Invoke(sag);
        }

        onHit?.Invoke(HitCount);
        Hit?.Invoke(HitCount, breakAfterHits);

        if (HitCount >= breakAfterHits)
            Break();

        return true;
    }

    private void Break()
    {
        if (IsBroken)
            return;

        IsBroken = true;
        Debug.Log("[관 파괴] 관 뚜껑이 부서졌습니다.", this);

        if (shakeRoutine != null)
        {
            StopCoroutine(shakeRoutine);
            shakeRoutine = null;
        }

        if (sagRoutine != null)
        {
            StopCoroutine(sagRoutine);
            sagRoutine = null;
        }

        if (lidSurface != null)
            lidSurface.localPosition = lidSurfaceRestLocalPosition;

        foreach (Renderer lid in lidRenderers)
        {
            if (lid != null)
                lid.enabled = false;
        }

        foreach (Collider lid in lidColliders)
        {
            if (lid != null)
                lid.enabled = false;
        }

        if (crackRoot != null)
            crackRoot.gameObject.SetActive(false);

        OpenTops();
        SpawnPieces();
        PlayClip(breakClip);
        if (breakLight != null)
            StartCoroutine(BreakLightRoutine());

        onBroken?.Invoke();
        Broken?.Invoke();
        StartCoroutine(EscapeAfterDelay());
    }

    private IEnumerator EscapeAfterDelay()
    {
        // 부서진 뒤 관 밖(밤의 묘지, CoffinOutsideFx)을 잠시 보여 준 다음 탈출 엔딩으로 넘어갑니다.
        if (escapeDelaySeconds > 0f)
            yield return new WaitForSeconds(escapeDelaySeconds);

        if (gameFlow != null)
            gameFlow.TriggerEscape();
        else
            Debug.LogWarning("[관 파괴] GameFlowManager가 연결되지 않아 탈출 엔딩으로 넘어가지 않습니다.", this);
    }

    private IEnumerator BreakLightRoutine()
    {
        breakLight.enabled = true;
        float t = 0f;
        while (t < breakLightRampTime)
        {
            t += Time.deltaTime;
            breakLight.intensity = Mathf.Lerp(0f, breakLightIntensity, breakLightRampTime > 0f ? t / breakLightRampTime : 1f);
            yield return null;
        }

        breakLight.intensity = breakLightIntensity;
    }

    private IEnumerator ShakeRoutine()
    {
        if (lidShake <= 0f || lidShakeDuration <= 0f || lidSurface == null)
            yield break;

        float t = 0f;
        while (t < lidShakeDuration)
        {
            t += Time.deltaTime;
            float strength = lidShake * (1f - t / lidShakeDuration);
            shakeOffsetWorld = UpAxis * (UnityEngine.Random.Range(-1f, 1f) * strength);
            ApplyLidPose();
            yield return null;
        }

        shakeOffsetWorld = Vector3.zero;
        ApplyLidPose();
        shakeRoutine = null;
    }

    private IEnumerator SagRoutine(float target)
    {
        float start = currentSag;
        float t = 0f;
        while (t < sagTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / sagTime);
            currentSag = Mathf.Lerp(start, target, k * k * (3f - 2f * k));
            ApplyLidPose();
            yield return null;
        }

        currentSag = target;
        ApplyLidPose();
        sagRoutine = null;
    }

    /// <summary>뚜껑 안쪽 면과 금을 (처짐 + 떨림) 위치로 옮깁니다.</summary>
    private void ApplyLidPose()
    {
        if (IsBroken || lidSurface == null)
            return;
        Vector3 offsetWorld = shakeOffsetWorld - UpAxis * currentSag;
        Transform parent = lidSurface.parent;
        Vector3 offsetLocal = parent != null ? parent.InverseTransformVector(offsetWorld) : offsetWorld;
        lidSurface.localPosition = lidSurfaceRestLocalPosition + offsetLocal;
        if (crackRoot != null)
            crackRoot.position = crackRootRestPosition + offsetWorld;
    }

    private Vector3 UpAxis => coffinInterior != null ? coffinInterior.transform.up : Vector3.up;

    // ───────────── 금 (step13: 나뭇결 방향 갈라짐) ─────────────
    // 뚜껑 좌표: x = 관 너비 방향(판자를 가로지름), y = 관 길이 방향(나뭇결·판자 방향), 단위 m, 원점은 뚜껑 가운데.

    private sealed class Crack
    {
        internal bool alongGrain;
        internal int bornHit;
        internal float gapScale = 1f;
        internal float plankMin;
        internal float plankMax;
        internal Vector2 origin;                                  // 폭이 가장 넓은 곳(맞은 자리 또는 큰 금과 만나는 곳)
        internal readonly List<Vector2> points = new List<Vector2>();
        internal readonly List<Vector2> jag = new List<Vector2>();    // 틈 왼쪽·오른쪽 가장자리 배율(들쭉날쭉)
        internal readonly List<Vector2> rimJag = new List<Vector2>(); // 생나무 결 가장자리 배율
        internal readonly List<float> noise = new List<float>();      // 폭 흔들림
        internal readonly List<LiftedSplinter> splinters = new List<LiftedSplinter>();
        internal Mesh gapMesh;
        internal Mesh rimMesh;
    }

    private sealed class LiftedSplinter
    {
        internal int index;
        internal float side;
        internal float length;
        internal float width;
        internal float angle;
        internal Transform transform;
    }

    private readonly List<Crack> cracks = new List<Crack>();
    private Vector2 lastHitLid;

    /// <summary>마지막으로 맞은 자리(뚜껑 안쪽 면, 월드). 처짐을 따라갑니다.</summary>
    public Vector3 LastHitLidPoint => coffinInterior != null ? LidWorld(lastHitLid, 0f) : LidCenter;
    private Material crackGapMaterial;
    private Material crackRimMaterial;

    /// <summary>지금 뚜껑에 난 금 수(결 방향 + 가로)</summary>
    public int CrackCount => cracks.Count;
    /// <summary>결(판자 길이 방향)을 따라 쪼개진 금 수</summary>
    public int GrainCrackCount { get { int n = 0; foreach (Crack c in cracks) if (c.alongGrain) n++; return n; } }
    /// <summary>결을 가로지르는 짧은 금 수</summary>
    public int CrossCrackCount => cracks.Count - GrainCrackCount;
    /// <summary>틈 가장자리에서 들뜬 나무 가시 수</summary>
    public int LiftedSplinterCount { get { int n = 0; foreach (Crack c in cracks) n += c.splinters.Count; return n; } }
    /// <summary>금 사이로 빛이 새는지(점광원). step13부터는 늘 false여야 합니다.</summary>
    public bool HasCrackLight => crackRoot != null && crackRoot.GetComponentInChildren<Light>(true) != null;

    /// <summary>결 방향 금의 양 끝을 이은 선이 관 길이 방향과 이루는 가장 큰 각도(도)</summary>
    public float MaxGrainCrackAngle
    {
        get
        {
            float max = 0f;
            foreach (Crack c in cracks)
            {
                if (!c.alongGrain || c.points.Count < 2)
                    continue;
                Vector2 d = c.points[c.points.Count - 1] - c.points[0];
                max = Mathf.Max(max, Vector2.Angle(d, Vector2.up));
            }
            return max;
        }
    }

    /// <summary>가장 긴 결 방향 금의 길이(m)</summary>
    public float LongestGrainCrack
    {
        get
        {
            float max = 0f;
            foreach (Crack c in cracks)
                if (c.alongGrain)
                    max = Mathf.Max(max, PathLength(c));
            return max;
        }
    }

    /// <summary>첫 금(첫 타격에 생김)이 지금 벌어져 있어야 할 폭(m). 자동 점검용</summary>
    public float ExpectedWidestGap => Mathf.Min(crackMaxGap, crackStartGap + crackGapPerHit * Mathf.Max(0, HitCount - 1));

    /// <summary>지금 가장 넓은 틈의 폭(m)</summary>
    public float WidestGap
    {
        get
        {
            float max = 0f;
            foreach (Crack c in cracks)
                max = Mathf.Max(max, GapWidth(c));
            return max;
        }
    }

    /// <summary>가로 금이 모두 자기 판자 안(이음매까지)에서 멈췄는지</summary>
    public bool CrossCracksStayInPlank
    {
        get
        {
            foreach (Crack c in cracks)
            {
                if (c.alongGrain)
                    continue;
                foreach (Vector2 p in c.points)
                    if (p.x < c.plankMin - 0.0005f || p.x > c.plankMax + 0.0005f)
                        return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 뚜껑 위의 금 자리 하나(월드)를 고릅니다. 넓게 벌어진 틈일수록 잘 뽑힙니다. 흙이 틈에서 흘러내리게 할 때 씁니다.
    /// </summary>
    public bool TrySampleCrackGap(out Vector3 world)
    {
        world = Vector3.zero;
        if (cracks.Count == 0 || IsBroken || coffinInterior == null)
            return false;

        float total = 0f;
        foreach (Crack c in cracks)
            total += GapWidth(c) * PathLength(c);
        if (total <= 0f)
            return false;

        float pick = UnityEngine.Random.value * total;
        foreach (Crack c in cracks)
        {
            pick -= GapWidth(c) * PathLength(c);
            if (pick > 0f || c.points.Count < 2)
                continue;
            // 폭이 넓은 쪽(가운데 근처)을 고릅니다.
            int best = 0;
            float bestScore = -1f;
            for (int k = 0; k < 3; k++)
            {
                int i = UnityEngine.Random.Range(0, c.points.Count);
                float score = Profile(c, i);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            world = LidWorld(c.points[best], surfaceOffset);
            return true;
        }

        return false;
    }

    private void SpawnCrack(Vector3 worldPoint)
    {
        if (coffinInterior == null)
            return;

        EnsureCrackRoot();
        EnsureCrackMaterials();
        Vector2 hit = ToLid(ProjectOntoLid(worldPoint));
        lastHitLid = hit;

        // 1) 가까운 결 방향 금이 있으면 그 금이 더 뻗고 벌어집니다. 없으면 새로 쪼개집니다.
        Crack main = FindNearestGrainCrack(hit, reuseCrackDistance);
        if (main != null)
            ExtendGrainCrack(main);
        else
            main = CreateGrainCrack(hit, PlankIndex(hit.x), 1f, 1f);

        // 2) 맞은 자리 근처에서 결을 가로지르는 짧은 금(판자 이음매에서 멈춤)
        int crossCount = UnityEngine.Random.Range(Mathf.Max(0, crossCracksPerHit.x), Mathf.Max(crossCracksPerHit.x, crossCracksPerHit.y) + 1);
        for (int i = 0; i < crossCount; i++)
            CreateCrossCrack(main, hit);

        // 3) 두 번째 타격부터: 충격이 이음매를 넘어 옆 판자도 쪼개짐
        if (HitCount >= 2 && UnityEngine.Random.value < hopToNeighborChance)
        {
            int plank = PlankIndex(hit.x);
            int step = UnityEngine.Random.value < 0.5f ? -1 : 1;
            int neighbor = PlankOnLid(plank + step) ? plank + step : plank - step;
            if (PlankOnLid(neighbor))
            {
                PlankBounds(neighbor, out float min, out float max);
                var point = new Vector2(UnityEngine.Random.Range(min + 0.012f, max - 0.012f), hit.y + UnityEngine.Random.Range(-0.04f, 0.04f));
                if (FindNearestGrainCrack(point, 0.02f) == null)
                    CreateGrainCrack(point, neighbor, 0.6f, 0.8f);
            }
        }

        // 4) 두 번째 타격부터 틈 가장자리 나무 가시가 아래로 들뜸
        if (HitCount >= 2)
        {
            foreach (Crack c in cracks)
            {
                if (c.alongGrain && c.splinters.Count == 0)
                    AddLiftedSplinters(c);
            }
        }

        RebuildCracks();
    }

    private Crack CreateGrainCrack(Vector2 hit, int plank, float lengthScale, float gapScale)
    {
        PlankBounds(plank, out float min, out float max);
        const float edgeMargin = 0.008f;
        float x0 = Mathf.Clamp(hit.x, min + edgeMargin, max - edgeMargin);
        float halfLength = LidHalfLength - 0.03f;
        float y0 = Mathf.Clamp(hit.y, -halfLength, halfLength);

        var crack = new Crack
        {
            alongGrain = true,
            bornHit = HitCount,
            gapScale = gapScale,
            plankMin = min,
            plankMax = max,
            origin = new Vector2(x0, y0)
        };

        float total = UnityEngine.Random.Range(grainCrackLength.x, grainCrackLength.y) * lengthScale;
        float forwardShare = UnityEngine.Random.Range(0.35f, 0.65f);
        AddPoint(crack, crack.origin, false);
        GrowGrainEnd(crack, true, total * forwardShare);
        GrowGrainEnd(crack, false, total * (1f - forwardShare));
        cracks.Add(crack);
        return crack;
    }

    private void ExtendGrainCrack(Crack crack)
    {
        GrowGrainEnd(crack, true, UnityEngine.Random.Range(grainCrackGrowth.x, grainCrackGrowth.y));
        GrowGrainEnd(crack, false, UnityEngine.Random.Range(grainCrackGrowth.x, grainCrackGrowth.y));
    }

    /// <summary>결 방향 금의 한쪽 끝(+y 또는 -y)을 length(m)만큼 지그재그로 늘립니다. 판자 안에서만 좌우로 흔들립니다.</summary>
    private void GrowGrainEnd(Crack crack, bool forward, float length)
    {
        float halfLength = LidHalfLength - 0.03f;
        float sign = forward ? 1f : -1f;
        Vector2 last = forward ? crack.points[crack.points.Count - 1] : crack.points[0];
        float grown = 0f;
        bool zig = UnityEngine.Random.value < 0.5f;
        while (grown < length)
        {
            float step = UnityEngine.Random.Range(0.011f, 0.02f);
            float y = last.y + sign * step;
            if (Mathf.Abs(y) > halfLength)
                break;
            zig = !zig;
            float x = last.x + UnityEngine.Random.Range(-0.0018f, 0.0018f) + (zig ? 0.0008f : -0.0008f);
            x = Mathf.Clamp(x, crack.origin.x - 0.007f, crack.origin.x + 0.007f);
            x = Mathf.Clamp(x, crack.plankMin + 0.004f, crack.plankMax - 0.004f);
            last = new Vector2(x, y);
            AddPoint(crack, last, !forward);
            grown += step;
        }
    }

    /// <summary>큰 금에서 결을 가로질러 뻗는 짧고 거친 금. 판자 이음매에 닿으면 멈춥니다.</summary>
    private void CreateCrossCrack(Crack main, Vector2 hit)
    {
        if (main == null || main.points.Count < 2)
            return;

        // 맞은 자리 높이 근처의 큰 금 위 점에서 시작합니다.
        float targetY = hit.y + UnityEngine.Random.Range(-0.03f, 0.03f);
        int start = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < main.points.Count; i++)
        {
            float d = Mathf.Abs(main.points[i].y - targetY);
            if (d < bestDistance)
            {
                bestDistance = d;
                start = i;
            }
        }

        Vector2 from = main.points[start];
        float direction = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        float room = direction > 0f ? main.plankMax - from.x : from.x - main.plankMin;
        if (room < 0.01f)
        {
            direction = -direction;
            room = direction > 0f ? main.plankMax - from.x : from.x - main.plankMin;
        }

        float length = Mathf.Min(UnityEngine.Random.Range(0.02f, 0.06f), room - 0.001f);
        if (length < 0.008f)
            return;

        var crack = new Crack
        {
            alongGrain = false,
            bornHit = HitCount,
            gapScale = 0.7f,
            plankMin = main.plankMin,
            plankMax = main.plankMax,
            origin = from
        };

        AddPoint(crack, from, false);
        Vector2 last = from;
        float grown = 0f;
        while (grown < length)
        {
            float step = Mathf.Min(UnityEngine.Random.Range(0.005f, 0.008f), length - grown);
            if (step < 0.001f)
                break;
            float x = Mathf.Clamp(last.x + direction * step, crack.plankMin, crack.plankMax);
            float y = last.y + UnityEngine.Random.Range(-0.0025f, 0.0025f);
            last = new Vector2(x, y);
            AddPoint(crack, last, false);
            grown += step;
        }

        if (crack.points.Count >= 2)
            cracks.Add(crack);
    }

    private static void AddPoint(Crack crack, Vector2 point, bool atStart)
    {
        var jag = new Vector2(UnityEngine.Random.Range(0.55f, 1.45f), UnityEngine.Random.Range(0.55f, 1.45f));
        var rimJag = new Vector2(UnityEngine.Random.Range(0.25f, 1.6f), UnityEngine.Random.Range(0.25f, 1.6f));
        float noise = UnityEngine.Random.Range(0.7f, 1.25f);
        if (atStart)
        {
            crack.points.Insert(0, point);
            crack.jag.Insert(0, jag);
            crack.rimJag.Insert(0, rimJag);
            crack.noise.Insert(0, noise);
            foreach (LiftedSplinter s in crack.splinters)
                s.index++;
        }
        else
        {
            crack.points.Add(point);
            crack.jag.Add(jag);
            crack.rimJag.Add(rimJag);
            crack.noise.Add(noise);
        }
    }

    private void AddLiftedSplinters(Crack crack)
    {
        if (liftedSplinters <= 0 || crack.points.Count < 4 || crackRimMaterial == null)
            return;

        var block = new MaterialPropertyBlock();
        for (int n = 0; n < liftedSplinters; n++)
        {
            int index = UnityEngine.Random.Range(1, crack.points.Count - 1);
            if (Profile(crack, index) < 0.35f)
                continue;

            var splinter = new LiftedSplinter
            {
                index = index,
                side = UnityEngine.Random.value < 0.5f ? -1f : 1f,
                length = UnityEngine.Random.Range(0.015f, 0.03f),
                width = UnityEngine.Random.Range(0.0025f, 0.005f),
                angle = UnityEngine.Random.Range(4f, 12f)
            };

            var go = new GameObject("CrackSplinter", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(crackRoot, false);
            go.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = crackRimMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetWoodTiling(renderer, block, splinter.width, splinter.length);
            splinter.transform = go.transform;
            crack.splinters.Add(splinter);
        }
    }

    private Crack FindNearestGrainCrack(Vector2 point, float maxDistance)
    {
        Crack best = null;
        float bestDistance = maxDistance;
        foreach (Crack c in cracks)
        {
            if (!c.alongGrain)
                continue;
            for (int i = 0; i + 1 < c.points.Count; i++)
            {
                float d = DistanceToSegment(point, c.points[i], c.points[i + 1]);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
        }
        return best;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static float PathLength(Crack crack)
    {
        float length = 0f;
        for (int i = 0; i + 1 < crack.points.Count; i++)
            length += Vector2.Distance(crack.points[i], crack.points[i + 1]);
        return length;
    }

    /// <summary>지금 이 금의 가장 넓은 틈 폭(m). 생긴 뒤 칠 때마다 벌어집니다.</summary>
    private float GapWidth(Crack crack)
    {
        float gap = crackStartGap + crackGapPerHit * Mathf.Max(0, HitCount - crack.bornHit);
        return Mathf.Min(crackMaxGap, gap) * crack.gapScale;
    }

    /// <summary>점 i의 폭 비율(0~1). 가장 넓은 곳(origin)에서 양 끝으로 가늘어지고 끝은 0입니다.</summary>
    private static float Profile(Crack crack, int i)
    {
        int last = crack.points.Count - 1;
        if (i <= 0 || i >= last)
            return crack.alongGrain || i >= last ? 0f : 1f; // 가로 금은 큰 금과 만나는 시작점이 가장 넓음

        float t;
        if (crack.alongGrain)
        {
            float y = crack.points[i].y;
            float start = crack.points[0].y;
            float end = crack.points[last].y;
            t = y >= crack.origin.y
                ? (end - crack.origin.y > 1e-4f ? (y - crack.origin.y) / (end - crack.origin.y) : 1f)
                : (crack.origin.y - start > 1e-4f ? (crack.origin.y - y) / (crack.origin.y - start) : 1f);
        }
        else
        {
            t = (float)i / last;
        }

        float shape = 1f - Mathf.Pow(Mathf.Clamp01(t), crack.alongGrain ? 1.6f : 1.2f);
        return Mathf.Clamp01(shape * crack.noise[i]);
    }

    private void RebuildCracks()
    {
        if (crackRoot == null)
            return;

        foreach (Crack crack in cracks)
        {
            if (crack.gapMesh == null)
            {
                crack.rimMesh = CreateCrackMeshObject("CrackRim", crackRimMaterial);
                crack.gapMesh = CreateCrackMeshObject("CrackGap", crackGapMaterial);
            }

            float gap = GapWidth(crack);
            float rim = freshWoodRimWidth * (crack.alongGrain ? 1f : 0.6f) * Mathf.Lerp(0.6f, 1.2f, Mathf.InverseLerp(crackStartGap, crackMaxGap, gap));
            BuildRibbon(crack, crack.rimMesh, gap, rim, surfaceOffset * 0.75f, true);
            BuildRibbon(crack, crack.gapMesh, gap, 0f, surfaceOffset, false);
            PlaceLiftedSplinters(crack, gap);
        }
    }

    private Mesh CreateCrackMeshObject(string name, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(crackRoot, false);
        var mesh = new Mesh { name = name };
        mesh.MarkDynamic();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return mesh;
    }

    /// <summary>금 선을 따라 가장자리가 들쭉날쭉한 띠 메시를 만듭니다(뚜껑 안쪽, 관 안을 향함).</summary>
    private void BuildRibbon(Crack crack, Mesh mesh, float gap, float rim, float depth, bool isRim)
    {
        int count = crack.points.Count;
        var vertices = new Vector3[count * 2];
        var normals = new Vector3[count * 2];
        var uvs = new Vector2[count * 2];
        var triangles = new int[Mathf.Max(0, count - 1) * 6];
        Vector3 normalLocal = crackRoot.InverseTransformDirection(-UpAxis).normalized;
        float along = 0f;

        for (int i = 0; i < count; i++)
        {
            Vector2 p = crack.points[i];
            Vector2 prev = crack.points[Mathf.Max(0, i - 1)];
            Vector2 next = crack.points[Mathf.Min(count - 1, i + 1)];
            Vector2 tangent = (next - prev).sqrMagnitude > 1e-10f ? (next - prev).normalized : Vector2.up;
            Vector2 side = new Vector2(-tangent.y, tangent.x);
            if (i > 0)
                along += Vector2.Distance(prev, p);

            float profile = Profile(crack, i);
            float left = gap * 0.5f * profile * crack.jag[i].x;
            float right = gap * 0.5f * profile * crack.jag[i].y;
            if (isRim)
            {
                float rimProfile = Mathf.Clamp01(profile * 3f);
                left += rim * rimProfile * crack.rimJag[i].x;
                right += rim * rimProfile * crack.rimJag[i].y;
            }

            vertices[i * 2] = crackRoot.InverseTransformPoint(LidWorld(p + side * left, depth));
            vertices[i * 2 + 1] = crackRoot.InverseTransformPoint(LidWorld(p - side * right, depth));
            normals[i * 2] = normals[i * 2 + 1] = normalLocal;
            uvs[i * 2] = new Vector2(left, along);
            uvs[i * 2 + 1] = new Vector2(-right, along);
        }

        for (int i = 0; i + 1 < count; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            int k = i * 6;
            triangles[k] = a; triangles[k + 1] = c; triangles[k + 2] = b;
            triangles[k + 3] = b; triangles[k + 4] = c; triangles[k + 5] = d;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    /// <summary>들뜬 가시를 지금 틈 가장자리에 붙이고, 끝이 관 안쪽(아래)으로 처지게 기울입니다.</summary>
    private void PlaceLiftedSplinters(Crack crack, float gap)
    {
        Vector3 up = UpAxis;
        foreach (LiftedSplinter s in crack.splinters)
        {
            if (s.transform == null || s.index <= 0 || s.index >= crack.points.Count - 1)
                continue;

            Vector2 p = crack.points[s.index];
            Vector2 tangent = (crack.points[s.index + 1] - crack.points[s.index - 1]).normalized;
            Vector2 side = new Vector2(-tangent.y, tangent.x) * s.side;
            float edge = gap * 0.5f * Profile(crack, s.index) * (s.side > 0f ? crack.jag[s.index].x : crack.jag[s.index].y);
            Vector3 attach = LidWorld(p + side * (edge + s.width * 0.5f), surfaceOffset * 0.6f);
            Vector3 grain = (LidWorld(p + tangent, 0f) - LidWorld(p, 0f)).normalized;
            Vector3 sideWorld = Vector3.Cross(up, grain).normalized;
            // 붙은 끝에서 결 방향으로 뻗다가 관 안쪽(아래)으로 처집니다.
            Vector3 direction = Quaternion.AngleAxis(s.angle, sideWorld) * grain;
            if (Vector3.Dot(direction, up) > 0f)
                direction = Quaternion.AngleAxis(-s.angle, sideWorld) * grain;
            Vector3 center = attach + direction * (s.length * 0.5f) - up * 0.0008f;
            s.transform.SetPositionAndRotation(center, Quaternion.LookRotation(direction, -up));
            Vector3 parentScale = crackRoot.lossyScale;
            s.transform.localScale = new Vector3(
                s.width / Mathf.Max(1e-4f, Mathf.Abs(parentScale.x)),
                0.0015f / Mathf.Max(1e-4f, Mathf.Abs(parentScale.y)),
                s.length / Mathf.Max(1e-4f, Mathf.Abs(parentScale.z)));
        }
    }

    private void EnsureCrackMaterials()
    {
        if (crackGapMaterial == null)
        {
            // 틈: 땅속이라 빛이 들지 않는 아주 어두운 흙빛. 양면을 그려 메시 방향과 상관없이 보이게 합니다.
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            crackGapMaterial = crackMaterial != null ? new Material(crackMaterial) : new Material(unlit != null ? unlit : Shader.Find("Sprites/Default"));
            crackGapMaterial.name = "CrackGap (실행 중)";
            SetColor(crackGapMaterial, new Color(0.018f, 0.014f, 0.011f, 1f));
            if (crackGapMaterial.HasProperty("_EmissionColor"))
                crackGapMaterial.SetColor("_EmissionColor", Color.black);
            crackGapMaterial.DisableKeyword("_EMISSION");
            if (crackGapMaterial.HasProperty("_Smoothness"))
                crackGapMaterial.SetFloat("_Smoothness", 0f);
            SetDoubleSided(crackGapMaterial);
        }

        if (crackRimMaterial == null)
        {
            // 틈 가장자리: 새로 드러난 생나무(겉보다 밝고 노란 결)
            Material wood = Resources.Load<Material>("BuriedFx/M_CoffinWood");
            if (wood == null)
            {
                foreach (Renderer lid in lidRenderers)
                {
                    if (lid != null && lid.sharedMaterial != null)
                    {
                        wood = lid.sharedMaterial;
                        break;
                    }
                }
            }

            // 관 나무 텍스처는 어두워서 그대로 밝히면 틈과 대비가 약합니다. 색 텍스처는 빼고 갓 쪼개진 밝은 속나무 색을 쓰고,
            // 요철(노멀) 맵은 남겨 불빛에 결이 보이게 합니다.
            crackRimMaterial = wood != null ? new Material(wood) : new Material(crackGapMaterial);
            crackRimMaterial.name = "CrackFreshWood (실행 중)";
            if (crackRimMaterial.HasProperty("_BaseMap"))
                crackRimMaterial.SetTexture("_BaseMap", null);
            if (crackRimMaterial.HasProperty("_MainTex"))
                crackRimMaterial.SetTexture("_MainTex", null);
            SetColor(crackRimMaterial, new Color(0.66f, 0.5f, 0.32f, 1f));
            SetDoubleSided(crackRimMaterial);
        }
    }

    private static void SetColor(Material material, Color color)
    {
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
    }

    private static void SetDoubleSided(Material material)
    {
        if (material.HasProperty("_Cull"))
            material.SetFloat("_Cull", 0f);
    }

    // ── 뚜껑 좌표 ──
    // y축 = 나뭇결 방향, x축 = 결을 가로지르는 방향(판자가 나란히 놓인 방향). 뚜껑 메시 UV와 텍스처에서 읽습니다.

    private bool lidLayoutReady;
    private bool lidLayoutFromUv;
    private Vector3 grainAxis = Vector3.forward;
    private Vector3 acrossAxis = Vector3.right;
    private float plankVAtOrigin;       // 원점에서 텍스처 V(판자 번호 방향) 값
    private float plankVPerMeterAcross; // 결을 가로질러 1m 갈 때 V 변화

    /// <summary>뚜껑 나뭇결 방향(월드). 흠집 방향 등에 씁니다.</summary>
    public Vector3 GrainDirection { get { EnsureLidLayout(); return grainAxis; } }
    /// <summary>나뭇결·판자 이음매를 뚜껑 텍스처(UV)에서 읽었는지(false면 관 길이 방향으로 가정)</summary>
    public bool GrainFromTexture { get { EnsureLidLayout(); return lidLayoutFromUv; } }

    private void EnsureLidLayout()
    {
        if (lidLayoutReady || coffinInterior == null)
            return;
        lidLayoutReady = true;

        Vector3 up = UpAxis;
        grainAxis = Vector3.ProjectOnPlane(coffinInterior.transform.forward, up).normalized;
        acrossAxis = Vector3.Cross(up, grainAxis).normalized;
        lidLayoutFromUv = false;

        MeshFilter filter = lidSurface != null ? lidSurface.GetComponent<MeshFilter>() : null;
        Renderer renderer = lidSurface != null ? lidSurface.GetComponent<Renderer>() : null;
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh != null && mesh.isReadable && renderer != null)
        {
            Vector3[] vertices = mesh.vertices;
            Vector2[] uvs = mesh.uv;
            int[] triangles = mesh.triangles;
            if (uvs.Length == vertices.Length && triangles.Length >= 3)
            {
                Transform tr = filter.transform;
                Vector3 p0 = tr.TransformPoint(vertices[triangles[0]]);
                Vector3 e1 = tr.TransformPoint(vertices[triangles[1]]) - p0;
                Vector3 e2 = tr.TransformPoint(vertices[triangles[2]]) - p0;
                Vector2 uv0 = uvs[triangles[0]];
                Vector2 d1 = uvs[triangles[1]] - uv0;
                Vector2 d2 = uvs[triangles[2]] - uv0;
                float det = d1.x * d2.y - d2.x * d1.y;
                if (Mathf.Abs(det) > 1e-8f)
                {
                    Vector3 dPdu = (e1 * d2.y - e2 * d1.y) / det;
                    Vector3 dPdv = (e2 * d1.x - e1 * d2.x) / det;
                    float tt = Vector3.Dot(dPdu, dPdu), tb = Vector3.Dot(dPdu, dPdv), bb = Vector3.Dot(dPdv, dPdv);
                    float gram = tt * bb - tb * tb;
                    Vector3 grain = Vector3.ProjectOnPlane(dPdu, up);
                    if (gram > 1e-10f && grain.sqrMagnitude > 1e-8f)
                    {
                        Vector3 vGradient = (tt * dPdv - tb * dPdu) / gram; // 월드 1m당 V 변화
                        Vector2 scale = Vector2.one, offset = Vector2.zero;
                        Material material = renderer.sharedMaterial;
                        if (material != null && material.HasProperty("_BaseMap"))
                        {
                            scale = material.GetTextureScale("_BaseMap");
                            offset = material.GetTextureOffset("_BaseMap");
                        }
                        if (renderer.HasPropertyBlock())
                        {
                            var block = new MaterialPropertyBlock();
                            renderer.GetPropertyBlock(block);
                            Vector4 st = block.GetVector("_BaseMap_ST");
                            if (st.x != 0f || st.y != 0f)
                            {
                                scale = new Vector2(st.x, st.y);
                                offset = new Vector2(st.z, st.w);
                            }
                        }

                        grainAxis = grain.normalized;
                        acrossAxis = Vector3.Cross(up, grainAxis).normalized;
                        float vOrigin = uv0.y + Vector3.Dot(vGradient, LidOrigin - p0);
                        plankVAtOrigin = vOrigin * scale.y + offset.y;
                        plankVPerMeterAcross = Vector3.Dot(vGradient, acrossAxis) * scale.y;
                        lidLayoutFromUv = Mathf.Abs(plankVPerMeterAcross) > 1e-3f;
                    }
                }
            }
        }

        if (!lidLayoutFromUv)
        {
            grainAxis = Vector3.ProjectOnPlane(coffinInterior.transform.forward, up).normalized;
            acrossAxis = Vector3.Cross(up, grainAxis).normalized;
        }

        float plankWidth = lidLayoutFromUv ? 1f / (Mathf.Abs(plankVPerMeterAcross) * texturePlanksPerTile) : HalfAcrossGrain * 2f / Mathf.Max(1, plankColumns);
        Debug.Log($"[관 파괴] 금 방향: {(lidLayoutFromUv ? "뚜껑 텍스처에서 읽은 나뭇결" : "관 길이 방향(텍스처 정보 없음)")}, " +
                  $"결 방향이 관 길이 방향과 {Vector3.Angle(grainAxis, coffinInterior.transform.forward):F0}도, 판자 폭 {plankWidth * 100f:F1}cm", this);
    }

    private Vector3 LidRight { get { EnsureLidLayout(); return acrossAxis; } }
    private Vector3 LidForward { get { EnsureLidLayout(); return grainAxis; } }

    private float InteriorHalfWidth => coffinInterior != null ? coffinInterior.size.x * 0.5f * Mathf.Abs(coffinInterior.transform.lossyScale.x) : 0.3f;
    private float InteriorHalfLength => coffinInterior != null ? coffinInterior.size.z * 0.5f * Mathf.Abs(coffinInterior.transform.lossyScale.z) : 1f;

    private float HalfExtent(Vector3 axis)
    {
        if (coffinInterior == null)
            return 0.3f;
        return Mathf.Abs(Vector3.Dot(axis, coffinInterior.transform.right)) * InteriorHalfWidth +
               Mathf.Abs(Vector3.Dot(axis, coffinInterior.transform.forward)) * InteriorHalfLength;
    }

    /// <summary>나뭇결 방향으로 뚜껑 절반 길이(m)</summary>
    private float LidHalfLength => HalfExtent(LidForward);
    /// <summary>결을 가로지르는 방향으로 뚜껑 절반 폭(m)</summary>
    private float HalfAcrossGrain => HalfExtent(LidRight);

    /// <summary>지금(처짐·떨림 포함) 뚜껑 안쪽 면 위의 원점(관 가운데 바로 위)</summary>
    private Vector3 LidOrigin
    {
        get
        {
            Vector3 up = UpAxis;
            Vector3 center = coffinInterior != null ? coffinInterior.transform.TransformPoint(coffinInterior.center) : transform.position;
            Vector3 plane = lidSurface != null ? lidSurface.position : LidCenter;
            return center + up * Vector3.Dot(plane - center, up);
        }
    }

    private Vector2 ToLid(Vector3 world)
    {
        Vector3 d = world - LidOrigin;
        return new Vector2(Vector3.Dot(d, LidRight), Vector3.Dot(d, LidForward));
    }

    private Vector3 LidWorld(Vector2 lid, float depth)
    {
        return LidOrigin + LidRight * lid.x + LidForward * lid.y - UpAxis * depth;
    }

    private int PlankIndex(float x)
    {
        EnsureLidLayout();
        if (lidLayoutFromUv)
            return Mathf.FloorToInt((plankVAtOrigin + plankVPerMeterAcross * x) * texturePlanksPerTile);
        float width = HalfAcrossGrain * 2f / Mathf.Max(1, plankColumns);
        return Mathf.Clamp(Mathf.FloorToInt((x + HalfAcrossGrain) / width), 0, plankColumns - 1);
    }

    /// <summary>판자 하나의 결을 가로지르는 범위(뚜껑 x, m). 뚜껑 밖으로 나가는 부분은 잘라 냅니다.</summary>
    private void PlankBounds(int plank, out float min, out float max)
    {
        EnsureLidLayout();
        float half = HalfAcrossGrain;
        if (lidLayoutFromUv)
        {
            float a = (plank / (float)texturePlanksPerTile - plankVAtOrigin) / plankVPerMeterAcross;
            float b = ((plank + 1) / (float)texturePlanksPerTile - plankVAtOrigin) / plankVPerMeterAcross;
            min = Mathf.Max(-half, Mathf.Min(a, b));
            max = Mathf.Min(half, Mathf.Max(a, b));
            return;
        }

        float width = half * 2f / Mathf.Max(1, plankColumns);
        min = -half + plank * width;
        max = min + width;
    }

    /// <summary>판자가 뚜껑 안에 금이 날 만큼(3cm 이상) 들어와 있는지</summary>
    private bool PlankOnLid(int plank)
    {
        if (!lidLayoutFromUv && (plank < 0 || plank >= plankColumns))
            return false;
        PlankBounds(plank, out float min, out float max);
        return max - min > 0.03f;
    }

    /// <summary>맞은 자리에서 작은 나뭇조각이 떨어지게 합니다.</summary>
    private void SpawnSplinters(Vector3 worldPoint)
    {
        if (splintersPerHit <= 0)
            return;

        Material material = pieceMaterial;
        if (material == null)
        {
            foreach (Renderer lid in lidRenderers)
            {
                if (lid != null && lid.sharedMaterial != null)
                {
                    material = lid.sharedMaterial;
                    break;
                }
            }
        }

        Vector3 up = UpAxis;
        Vector3 center = ProjectOntoLid(worldPoint) - up * (surfaceOffset + 0.01f);
        for (int i = 0; i < splintersPerHit; i++)
        {
            var chip = new GameObject("Splinter", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(Rigidbody));
            Vector3 offset = Vector3.ProjectOnPlane(UnityEngine.Random.insideUnitSphere, up) * 0.03f;
            chip.transform.SetPositionAndRotation(center + offset, UnityEngine.Random.rotation);
            chip.transform.localScale = new Vector3(
                UnityEngine.Random.Range(0.006f, 0.015f),
                UnityEngine.Random.Range(0.003f, 0.006f),
                UnityEngine.Random.Range(0.02f, 0.045f));
            chip.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
            var renderer = chip.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var body = chip.GetComponent<Rigidbody>();
            body.mass = 0.01f;
            body.linearVelocity = -up * UnityEngine.Random.Range(0.3f, 0.8f) + offset * 8f;
            body.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            Destroy(chip, splinterLifetime);
        }
    }

    private Vector3 ProjectOntoLid(Vector3 worldPoint)
    {
        Vector3 up = UpAxis;
        Vector3 planePoint = lidSurface != null ? lidSurface.position : worldPoint;
        Vector3 projected = worldPoint - up * Vector3.Dot(worldPoint - planePoint, up);

        if (coffinInterior == null)
            return projected;

        // 금이 관 벽 밖으로 나가지 않게 뚜껑 안쪽 범위로 제한합니다.
        Transform area = coffinInterior.transform;
        Vector3 local = area.InverseTransformPoint(projected) - coffinInterior.center;
        Vector3 half = coffinInterior.size * 0.5f;
        const float margin = 0.05f;
        local.x = Mathf.Clamp(local.x, -half.x + margin, half.x - margin);
        local.z = Mathf.Clamp(local.z, -half.z + margin, half.z - margin);
        return area.TransformPoint(local + coffinInterior.center);
    }

    private void EnsureCrackRoot()
    {
        if (crackRoot != null)
            return;

        crackRoot = new GameObject("LidCracks").transform;
        Transform parent = lidSurface != null ? lidSurface.parent : transform;
        crackRoot.SetParent(parent, false);
        // 부모에 크기 배율이 있어도 금 크기가 m 단위로 유지되도록 월드 배율을 1로 맞춥니다.
        Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
        crackRoot.localScale = new Vector3(
            parentScale.x != 0f ? 1f / parentScale.x : 1f,
            parentScale.y != 0f ? 1f / parentScale.y : 1f,
            parentScale.z != 0f ? 1f / parentScale.z : 1f);
        crackRootRestPosition = crackRoot.position;
    }

    private void SpawnPieces()
    {
        if (coffinInterior == null)
            return;
        if (plankPieces)
        {
            SpawnPlankPieces();
            return;
        }

        Material material = pieceMaterial;
        if (material == null)
        {
            foreach (Renderer lid in lidRenderers)
            {
                if (lid != null && lid.sharedMaterial != null)
                {
                    material = lid.sharedMaterial;
                    break;
                }
            }
        }

        Transform area = coffinInterior.transform;
        Vector3 size = Vector3.Scale(coffinInterior.size, area.lossyScale);
        Vector3 up = area.up;
        Vector3 lidCenter = lidSurface != null
            ? lidSurface.position
            : area.TransformPoint(coffinInterior.center + Vector3.up * coffinInterior.size.y * 0.5f);
        float cellWidth = size.x / pieceColumns;
        float cellLength = size.z / pieceRows;

        for (int column = 0; column < pieceColumns; column++)
        {
            for (int row = 0; row < pieceRows; row++)
            {
                float x = (column + 0.5f) * cellWidth - size.x * 0.5f;
                float z = (row + 0.5f) * cellLength - size.z * 0.5f;
                Vector3 position = lidCenter + area.right * x + area.forward * z;

                var piece = new GameObject("LidPiece", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(Rigidbody));
                piece.transform.SetPositionAndRotation(position, area.rotation);
                piece.transform.localScale = new Vector3(cellWidth * 0.95f, pieceThickness, cellLength * 0.95f);
                piece.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var body = piece.GetComponent<Rigidbody>();
                body.mass = 0.5f;
                Vector3 outward = (area.right * x + area.forward * z).normalized;
                body.linearVelocity = up * (pieceSpeed * UnityEngine.Random.Range(0.8f, 1.2f)) + outward * UnityEngine.Random.Range(0.3f, 0.8f);
                body.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f;

                spawnedPieces.Add(piece);
                Destroy(piece, pieceLifetime);
            }
        }
    }

    /// <summary>
    /// step13: 뚜껑을 판자로 나눠 부러뜨려 튀게 합니다. 부러진 끝에는 가는 나무 가시(얇은 상자 2~3개)를 붙여 쪼개진 모양을 냅니다.
    /// 판자 방향·이음매는 금과 같이 뚜껑 텍스처에서 읽은 나뭇결을 따릅니다(지금 텍스처는 관 너비 방향이 결, 판자 폭 약 18cm).
    /// 텍스처 정보가 없으면 예전처럼 관 길이 방향 판자 plankColumns개로 나눕니다. 재질은 뚜껑 재질(step13 나무 재질).
    /// </summary>
    private void SpawnPlankPieces()
    {
        Material material = pieceMaterial;
        if (material == null)
        {
            foreach (Renderer lid in lidRenderers)
            {
                if (lid != null && lid.sharedMaterial != null)
                {
                    material = lid.sharedMaterial;
                    break;
                }
            }
        }

        EnsureLidLayout();
        Vector3 up = UpAxis;
        Vector3 grain = LidForward;
        Vector3 across = LidRight;
        float halfAlong = LidHalfLength;
        var block = new MaterialPropertyBlock();
        lastPlankPieceCount = 0;
        lastPlankPiecesAlongGrain = true;

        // 판자 길이(결 방향)에 따라 부러지는 조각 수: 판자가 짧으면 적게(약 30cm마다 한 번)
        int segments = lidLayoutFromUv
            ? Mathf.Clamp(Mathf.RoundToInt(halfAlong * 2f / 0.3f), 1, plankSegments)
            : plankSegments;

        foreach (int plank in PlanksOnLid())
        {
            PlankBounds(plank, out float min, out float max);
            float plankWidth = max - min;
            if (plankWidth < 0.02f)
                continue;
            float x = (min + max) * 0.5f;

            // 판자마다 부러지는 자리를 조금씩 다르게
            var cuts = new List<float> { 0f, 1f };
            for (int s = 1; s < segments; s++)
                cuts.Add(Mathf.Clamp01((float)s / segments + UnityEngine.Random.Range(-0.12f, 0.12f)));
            cuts.Sort();

            for (int s = 0; s + 1 < cuts.Count; s++)
            {
                float y0 = cuts[s] * halfAlong * 2f - halfAlong;
                float y1 = cuts[s + 1] * halfAlong * 2f - halfAlong;
                float length = Mathf.Max(0.05f, y1 - y0);
                float width = plankWidth * UnityEngine.Random.Range(0.86f, 0.96f);
                Vector3 position = LidWorld(new Vector2(x, (y0 + y1) * 0.5f), 0f) + up * (pieceThickness * 0.5f);

                // 상자의 로컬 X = 나뭇결(텍스처 U가 X를 따라가므로 결이 판자 길이 방향으로 보임), 로컬 Z = 판자 폭 방향
                var piece = new GameObject("LidPlank", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(Rigidbody));
                Quaternion rotation = Quaternion.LookRotation(across, up) * Quaternion.Euler(0f, UnityEngine.Random.Range(-3f, 3f), 0f);
                piece.transform.SetPositionAndRotation(position, rotation);
                piece.transform.localScale = new Vector3(length, pieceThickness, width);
                piece.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SetWoodTiling(renderer, block, length, width);
                if (Mathf.Abs(Vector3.Dot(piece.transform.right, grain)) < 0.95f)
                    lastPlankPiecesAlongGrain = false;

                // 부러진 끝(뚜껑 가장자리가 아닌 쪽)에 나무 가시. 가시는 로컬 Z 끝에 붙으므로 결 방향 끝을 가리키게 따로 돌린 자식에 붙입니다.
                if (s > 0 || s + 2 < cuts.Count)
                {
                    var teethFrame = new GameObject("Ends").transform;
                    teethFrame.SetParent(piece.transform, false);
                    teethFrame.localRotation = Quaternion.Euler(0f, 90f, 0f); // 자식의 Z = 부모의 X(결 방향)
                    // 90도로 돌렸으므로 자식 공간의 배율은 그대로 (폭, 두께, 길이)가 됩니다.
                    if (s + 2 < cuts.Count)
                        AddSplinterTeeth(teethFrame, material, 1f, width, length, block);
                    if (s > 0)
                        AddSplinterTeeth(teethFrame, material, -1f, width, length, block);
                }

                var body = piece.GetComponent<Rigidbody>();
                body.mass = 0.25f * length;
                Vector3 outward = (across * x + grain * ((y0 + y1) * 0.5f)).normalized;
                body.linearVelocity = up * (pieceSpeed * UnityEngine.Random.Range(0.7f, 1.2f)) + outward * UnityEngine.Random.Range(0.2f, 0.7f);
                body.angularVelocity = UnityEngine.Random.insideUnitSphere * 5f;

                spawnedPieces.Add(piece);
                lastPlankPieceCount++;
                Destroy(piece, pieceLifetime);
            }
        }

        Debug.Log($"[관 파괴] 판자 조각 {lastPlankPieceCount}개(판자 {LidPlankCount}개 × 최대 {segments}조각, 나뭇결 방향 {(lastPlankPiecesAlongGrain ? "맞음" : "어긋남")})", this);
    }

    private int lastPlankPieceCount;
    private bool lastPlankPiecesAlongGrain = true;

    /// <summary>마지막으로 부서질 때 만든 판자 조각 수</summary>
    public int LastPlankPieceCount => lastPlankPieceCount;
    /// <summary>마지막 판자 조각이 모두 나뭇결 방향으로 길쭉했는지</summary>
    public bool LastPlankPiecesAlongGrain => lastPlankPiecesAlongGrain;
    /// <summary>뚜껑에 놓인 판자 수(나뭇결·이음매 기준)</summary>
    public int LidPlankCount { get { int n = 0; foreach (int _ in PlanksOnLid()) n++; return n; } }

    /// <summary>뚜껑 안에 들어와 있는 판자 번호들(결을 가로지르는 방향으로 차례대로)</summary>
    private IEnumerable<int> PlanksOnLid()
    {
        EnsureLidLayout();
        if (!lidLayoutFromUv)
        {
            for (int i = 0; i < plankColumns; i++)
                yield return i;
            yield break;
        }

        float half = HalfAcrossGrain - 0.001f;
        int a = PlankIndex(-half), b = PlankIndex(half);
        for (int i = Mathf.Min(a, b); i <= Mathf.Max(a, b); i++)
        {
            PlankBounds(i, out float min, out float max);
            if (max - min > 0.02f)
                yield return i;
        }
    }

    private static void AddSplinterTeeth(Transform piece, Material material, float end, float width, float length, MaterialPropertyBlock block)
    {
        int teeth = UnityEngine.Random.Range(2, 4);
        for (int i = 0; i < teeth; i++)
        {
            var tooth = new GameObject("Splinter", typeof(MeshFilter), typeof(MeshRenderer));
            tooth.transform.SetParent(piece, false);
            float toothLength = UnityEngine.Random.Range(0.02f, 0.06f);
            float toothWidth = width * UnityEngine.Random.Range(0.12f, 0.3f);
            float across = UnityEngine.Random.Range(-0.5f, 0.5f) * (width - toothWidth);
            // 부모 배율을 나눠 로컬 크기·위치를 m 단위로 맞춥니다.
            tooth.transform.localPosition = new Vector3(across / width, UnityEngine.Random.Range(-0.2f, 0.2f), end * (0.5f + toothLength * 0.5f / length));
            tooth.transform.localRotation = Quaternion.Euler(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(-12f, 12f), 0f);
            tooth.transform.localScale = new Vector3(toothWidth / width, UnityEngine.Random.Range(0.4f, 0.8f), toothLength / length);
            tooth.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
            var renderer = tooth.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetWoodTiling(renderer, block, toothWidth, toothLength);
        }
    }

    // 큐브 UV(면마다 0~1)에 나무 텍스처가 m 단위 크기로 보이게 타일링을 맞춥니다(관 본체는 1m에 한 번).
    private static void SetWoodTiling(Renderer renderer, MaterialPropertyBlock block, float width, float length)
    {
        renderer.GetPropertyBlock(block);
        block.SetVector("_BaseMap_ST", new Vector4(Mathf.Max(0.02f, width), Mathf.Max(0.02f, length), UnityEngine.Random.value, UnityEngine.Random.value));
        renderer.SetPropertyBlock(block);
    }

    // 상자 메시의 맨 위 면(가장 높은 정점들로만 이뤄진 삼각형)을 지워 뚫린 하늘이 보이게 합니다.
    private void OpenTops()
    {
        foreach (MeshFilter filter in openTopMeshes)
        {
            if (filter == null || filter.sharedMesh == null)
                continue;

            Mesh source = filter.sharedMesh;
            if (!source.isReadable)
            {
                Debug.LogWarning($"[관 파괴] {filter.name} 메시를 읽을 수 없어 위쪽 면을 열지 못했습니다(Read/Write 필요).", this);
                continue;
            }

            Mesh opened = Instantiate(source);
            opened.name = source.name + "_Opened";
            Vector3[] vertices = opened.vertices;
            Vector3 upLocal = filter.transform.InverseTransformDirection(UpAxis).normalized;
            float top = float.NegativeInfinity;
            foreach (Vector3 v in vertices)
                top = Mathf.Max(top, Vector3.Dot(v, upLocal));

            const float epsilon = 0.001f;
            for (int sub = 0; sub < opened.subMeshCount; sub++)
            {
                int[] triangles = opened.GetTriangles(sub);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    bool allTop =
                        Vector3.Dot(vertices[triangles[i]], upLocal) >= top - epsilon &&
                        Vector3.Dot(vertices[triangles[i + 1]], upLocal) >= top - epsilon &&
                        Vector3.Dot(vertices[triangles[i + 2]], upLocal) >= top - epsilon;
                    if (allTop)
                        continue;

                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }

                opened.SetTriangles(kept, sub);
            }

            filter.sharedMesh = opened;
            var meshCollider = filter.GetComponent<MeshCollider>();
            if (meshCollider != null && meshCollider.sharedMesh == source)
                meshCollider.sharedMesh = opened;
        }
    }

    private void PlayClip(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    private static Mesh CubeMesh
    {
        get
        {
            if (cubeMesh == null)
                cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            return cubeMesh;
        }
    }

#if UNITY_EDITOR
    /// <summary>개발용(자동 점검 9c): 망치 없이 뚜껑을 한 번 칩니다.</summary>
    public void DevHitOnce() => DebugHitOnce();
#endif

    [ContextMenu("테스트: 뚜껑 한 번 치기 (Play 중)")]
    private void DebugHitOnce()
    {
        if (!Application.isPlaying)
            return;

        Vector3 point = lidSurface != null ? lidSurface.position : transform.position;
        point += new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), 0f, UnityEngine.Random.Range(-0.4f, 0.4f));
        if (!RegisterHit(point, 0f))
            Debug.Log("[관 파괴] 지금은 타격을 받지 않습니다(플레이 중이 아니거나 이미 부서짐).", this);
    }
}
