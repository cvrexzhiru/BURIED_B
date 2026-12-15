using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// 관 뚜껑이 망치에 맞은 횟수를 세고, 정해진 횟수가 되면 부숩니다.
/// 맞을 때마다 맞은 자리에 금이 생기고 뚜껑이 살짝 떨리며, 마지막 직전부터는 금 사이로 빛이 샙니다.
/// 부서지면 뚜껑 조각이 위로 튀고 빛이 쏟아진 뒤 GameFlowManager.TriggerEscape()를 부릅니다.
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
    [Tooltip("이 횟수만큼 맞으면 부서집니다.")]
    [SerializeField, Min(1)] private int hitsToBreak = 4;
    [Header("금 표현")]
    [Tooltip("갈라진 틈(어두운 줄) 재질")]
    [SerializeField] private Material crackMaterial;
    [Tooltip("틈 사이로 새는 빛 재질(Unlit). 어두운 관 안에서 금이 잘 보이게 합니다.")]
    [SerializeField] private Material lightLeakMaterial;
    [Tooltip("한 번 칠 때 생기는 큰 금 줄기 수")]
    [SerializeField, Range(2, 12)] private int crackStrands = 7;
    [Tooltip("큰 금 줄기 길이(m) 범위. 칠수록 조금씩 길어집니다.")]
    [SerializeField] private Vector2 crackLength = new Vector2(0.08f, 0.2f);
    [Tooltip("타격마다 금 길이가 늘어나는 비율")]
    [SerializeField, Range(0f, 1f)] private float crackGrowthPerHit = 0.25f;
    [Tooltip("큰 금 줄기 굵기(m)")]
    [SerializeField, Range(0.002f, 0.03f)] private float crackWidth = 0.012f;
    [Tooltip("줄기마다 생기는 잔가지 수")]
    [SerializeField, Range(0, 3)] private int crackBranches = 1;
    [Tooltip("금을 뚜껑 면에서 안쪽으로 띄우는 거리(m)입니다. 너무 작으면 뚜껑과 겹쳐 깜빡입니다.")]
    [SerializeField, Range(0.001f, 0.02f)] private float surfaceOffset = 0.003f;

    [Header("새는 빛")]
    [Tooltip("이 번째 타격부터 금 사이로 빛이 샙니다(1이면 첫 타격부터).")]
    [SerializeField, Min(1)] private int glowFromHit = 1;
    [Tooltip("새는 빛 밝기(0~1): 처음 / 부서지기 직전")]
    [SerializeField] private Vector2 glowBrightness = new Vector2(0.35f, 1f);
    [Tooltip("금 근처를 비추는 작은 빛. 칠수록 밝아져 주변 금이 보이게 합니다.")]
    [SerializeField] private bool crackLight = true;
    [SerializeField] private Color crackLightColor = new Color(1f, 0.85f, 0.6f);
    [Tooltip("금 빛 세기: 첫 타격 / 부서지기 직전")]
    [SerializeField] private Vector2 crackLightIntensity = new Vector2(0.6f, 2.5f);
    [SerializeField, Range(0.1f, 2f)] private float crackLightRange = 0.7f;

    [Header("파편·떨림")]
    [Tooltip("칠 때마다 뚜껑에서 떨어지는 작은 나뭇조각 수")]
    [SerializeField, Range(0, 8)] private int splintersPerHit = 3;
    [SerializeField, Range(1f, 10f)] private float splinterLifetime = 3f;
    [SerializeField, Range(0f, 0.03f)] private float lidShake = 0.008f;
    [SerializeField, Range(0f, 0.5f)] private float lidShakeDuration = 0.18f;

    [Header("뚜껑 처짐 (step13)")]
    [Tooltip("이 타격부터 뚜껑(안쪽 면)이 조금씩 내려앉습니다. 기본 3번째 타격(4번에 부서짐).")]
    [SerializeField, Min(1)] private int sagFromHit = 3;
    [Tooltip("처짐이 시작된 뒤 타격마다 내려앉는 거리(m)")]
    [SerializeField, Range(0f, 0.04f)] private float sagPerHit = 0.012f;
    [SerializeField, Range(0f, 0.05f)] private float maxSag = 0.02f;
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
    [SerializeField, Range(0f, 3f)] private float escapeDelay = 0.8f;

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

    /// <summary>점을 뚜껑 안쪽 면 위로 옮깁니다(관 벽 안쪽 범위로 제한). 흠집·흙 위치에 씁니다.</summary>
    public Vector3 ProjectToLid(Vector3 worldPoint) => ProjectOntoLid(worldPoint);

    /// <summary>타격 횟수에 따른 뚜껑 처짐 거리(m)</summary>
    public float SagFor(int hitCount)
    {
        if (hitCount < sagFromHit)
            return 0f;
        return Mathf.Min(maxSag, (hitCount - sagFromHit + 1) * sagPerHit);
    }

    public int HitCount { get; private set; }
    public int HitsToBreak => hitsToBreak;
    public bool IsBroken { get; private set; }

    private Transform crackRoot;
    private Light crackLightSource;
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
        Debug.Log($"[관 파괴] 타격 {HitCount}/{hitsToBreak} (속도 {speed:F2} m/s)", this);

        SpawnCrack(worldPoint);
        SpawnSplinters(worldPoint);
        PlayClip(hitClip);
        HitAtPoint?.Invoke(worldPoint, HitCount);
        if (shakeRoutine != null)
            StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine());

        float sag = SagFor(HitCount);
        if (sag > currentSag + 0.0001f && HitCount < hitsToBreak)
        {
            if (sagRoutine != null)
                StopCoroutine(sagRoutine);
            sagRoutine = StartCoroutine(SagRoutine(sag));
            Sagged?.Invoke(sag);
        }

        onHit?.Invoke(HitCount);
        Hit?.Invoke(HitCount, hitsToBreak);

        if (HitCount >= hitsToBreak)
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
        if (crackLightSource != null)
            crackLightSource.enabled = false;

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
        if (escapeDelay > 0f)
            yield return new WaitForSeconds(escapeDelay);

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

    private void SpawnCrack(Vector3 worldPoint)
    {
        if (crackMaterial == null)
            return;

        EnsureCrackRoot();
        Vector3 up = UpAxis;
        Vector3 center = ProjectOntoLid(worldPoint);

        // 뚜껑 면 위의 기준 방향을 만듭니다.
        Vector3 tangent = Vector3.Cross(up, Vector3.right);
        if (tangent.sqrMagnitude < 0.01f)
            tangent = Vector3.Cross(up, Vector3.forward);
        tangent.Normalize();

        // 칠수록 금이 길어지고, 새는 빛이 밝아집니다.
        float progress = hitsToBreak > 1 ? Mathf.Clamp01((HitCount - 1f) / (hitsToBreak - 1f)) : 1f;
        float growth = 1f + crackGrowthPerHit * (HitCount - 1);
        bool glow = lightLeakMaterial != null && HitCount >= glowFromHit;
        Color baseGlow = glow && lightLeakMaterial.HasProperty("_BaseColor") ? lightLeakMaterial.GetColor("_BaseColor") : Color.white;
        Color glowColor = baseGlow * Mathf.Lerp(glowBrightness.x, glowBrightness.y, progress);
        glowColor.a = 1f;

        float startAngle = UnityEngine.Random.Range(0f, 360f);
        for (int i = 0; i < crackStrands; i++)
        {
            float angle = startAngle + i * (360f / crackStrands) + UnityEngine.Random.Range(-18f, 18f);
            Vector3 direction = Quaternion.AngleAxis(angle, up) * tangent;
            float length = UnityEngine.Random.Range(crackLength.x, crackLength.y) * growth;
            AddCrackLine(center, direction, length, crackWidth, up, glow, glowColor);

            // 줄기 중간에서 비스듬히 갈라지는 잔가지
            for (int b = 0; b < crackBranches; b++)
            {
                Vector3 branchStart = center + direction * (length * UnityEngine.Random.Range(0.35f, 0.75f));
                Vector3 branchDirection = Quaternion.AngleAxis(UnityEngine.Random.Range(25f, 45f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f), up) * direction;
                AddCrackLine(branchStart, branchDirection, length * UnityEngine.Random.Range(0.35f, 0.6f), crackWidth * 0.6f, up, glow, glowColor);
            }
        }

        // 맞은 자리 가운데 움푹 들어간 자국
        CreateStrand(center - up * surfaceOffset, tangent, up,
            new Vector3(crackWidth * 2.5f, crackWidth * 0.5f, crackWidth * 2.5f), crackMaterial, null);

        UpdateCrackLight(center, progress);
    }

    /// <summary>어두운 틈 한 줄과, 그 안쪽의 밝은 빛 줄을 만듭니다.</summary>
    private void AddCrackLine(Vector3 start, Vector3 direction, float length, float width, Vector3 up, bool glow, Color glowColor)
    {
        Vector3 middle = start + direction * (length * 0.5f);
        CreateStrand(middle - up * surfaceOffset, direction, up,
            new Vector3(width, width * 0.5f, length), crackMaterial, null);

        if (glow)
        {
            // 빛 줄은 틈보다 가늘고 짧게, 보는 쪽(관 안쪽)으로 조금 더 띄웁니다.
            CreateStrand(middle - up * (surfaceOffset * 1.8f), direction, up,
                new Vector3(width * 0.4f, width * 0.3f, length * 0.85f), lightLeakMaterial, glowColor);
        }
    }

    private void CreateStrand(Vector3 position, Vector3 direction, Vector3 up, Vector3 scale, Material material, Color? tint)
    {
        var strand = new GameObject("CrackStrand", typeof(MeshFilter), typeof(MeshRenderer));
        strand.transform.SetParent(crackRoot, false);
        strand.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, up));
        strand.transform.localScale = scale;
        strand.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
        var renderer = strand.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (tint.HasValue)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint.Value);
            renderer.SetPropertyBlock(block);
        }
    }

    /// <summary>가장 최근 금 근처에 작은 빛을 두고, 칠수록 밝게 합니다(그림자 없음, Quest 부담 적음).</summary>
    private void UpdateCrackLight(Vector3 center, float progress)
    {
        if (!crackLight || HitCount < glowFromHit)
            return;

        if (crackLightSource == null)
        {
            var lightObject = new GameObject("CrackLight");
            lightObject.transform.SetParent(crackRoot, true);
            crackLightSource = lightObject.AddComponent<Light>();
            crackLightSource.type = LightType.Point;
            crackLightSource.shadows = LightShadows.None;
        }

        crackLightSource.color = crackLightColor;
        crackLightSource.range = crackLightRange;
        crackLightSource.intensity = Mathf.Lerp(crackLightIntensity.x, crackLightIntensity.y, progress);
        crackLightSource.transform.position = center - UpAxis * 0.05f;
        crackLightSource.enabled = true;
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
    /// step13: 뚜껑을 길이 방향 판자(plankColumns개)로 보고, 판자마다 plankSegments 조각으로 부러뜨려 튀게 합니다.
    /// 부러진 끝에는 가는 나무 가시(얇은 상자 2~3개)를 붙여 쪼개진 모양을 냅니다. 재질은 뚜껑 재질(step13 나무 재질).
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

        Transform area = coffinInterior.transform;
        Vector3 size = Vector3.Scale(coffinInterior.size, area.lossyScale);
        Vector3 up = area.up;
        Vector3 lidCenter = lidSurface != null
            ? lidSurface.position
            : area.TransformPoint(coffinInterior.center + Vector3.up * coffinInterior.size.y * 0.5f);
        float plankWidth = size.x / plankColumns;
        var block = new MaterialPropertyBlock();

        for (int column = 0; column < plankColumns; column++)
        {
            // 판자마다 부러지는 자리를 조금씩 다르게
            var cuts = new List<float> { 0f, 1f };
            for (int s = 1; s < plankSegments; s++)
                cuts.Add(Mathf.Clamp01((float)s / plankSegments + UnityEngine.Random.Range(-0.12f, 0.12f)));
            cuts.Sort();

            float x = (column + 0.5f) * plankWidth - size.x * 0.5f;
            for (int s = 0; s + 1 < cuts.Count; s++)
            {
                float z0 = cuts[s] * size.z - size.z * 0.5f;
                float z1 = cuts[s + 1] * size.z - size.z * 0.5f;
                float length = Mathf.Max(0.05f, z1 - z0);
                Vector3 position = lidCenter + area.right * x + area.forward * ((z0 + z1) * 0.5f) + up * (pieceThickness * 0.5f);
                float width = plankWidth * UnityEngine.Random.Range(0.86f, 0.96f);

                var piece = new GameObject("LidPlank", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(Rigidbody));
                piece.transform.SetPositionAndRotation(position, area.rotation * Quaternion.Euler(0f, UnityEngine.Random.Range(-3f, 3f), 0f));
                piece.transform.localScale = new Vector3(width, pieceThickness, length);
                piece.GetComponent<MeshFilter>().sharedMesh = CubeMesh;
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SetWoodTiling(renderer, block, width, length);

                // 부러진 끝(관 끝이 아닌 쪽)에 나무 가시
                if (s > 0)
                    AddSplinterTeeth(piece.transform, material, -1f, width, length, block);
                if (s + 2 < cuts.Count)
                    AddSplinterTeeth(piece.transform, material, 1f, width, length, block);

                var body = piece.GetComponent<Rigidbody>();
                body.mass = 0.25f * length;
                Vector3 outward = (area.right * x + area.forward * ((z0 + z1) * 0.5f)).normalized;
                body.linearVelocity = up * (pieceSpeed * UnityEngine.Random.Range(0.7f, 1.2f)) + outward * UnityEngine.Random.Range(0.2f, 0.7f);
                body.angularVelocity = UnityEngine.Random.insideUnitSphere * 5f;

                spawnedPieces.Add(piece);
                Destroy(piece, pieceLifetime);
            }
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
