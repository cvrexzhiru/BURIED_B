using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// step13 관 재질·파괴 단계. BuriedFx가 씬을 불러올 때 BreakableCoffin이 있는 오브젝트에 붙입니다(씬 변경 없음).
/// - 나무 재질: 관(ProBuilder Box)과 뚜껑 안쪽 면이 쓰던 Planks024C 색 재질을 Resources/BuriedFx/M_CoffinWood로 바꿉니다.
///   같은 CC0 텍스처(ambientCG Planks024C)의 요철(노멀)·거칠기·그늘(AO)을 써서 라이터 불빛에 나뭇결과 판자 틈이 살아납니다.
///   (SimpleLit: Quest에서도 가볍게. 그늘은 색에 미리 구워 넣음, 거칠기는 반사 세기 맵으로)
/// - 맞은 자리 흠집: 칠 때마다 맞은 자리에 움푹 팬 자국·쪼개진 나뭇결(코드로 그린 그림, 잘라 내기 방식)을 남깁니다.
/// - 흙: 2번째 타격부터 금 사이로 흙 가루가 흘러내리고(타격이 늘수록 많이), 칠 때마다 흙 알갱이가 툭 떨어집니다.
///   부서질 때는 뚫린 자리로 흙이 쏟아집니다. 관 바닥 판(CoffinHitDebris)에 부딪혀 멈춥니다.
/// - 소리(선택): Resources/BuriedSfx/Cut에 wood_creak(뚜껑이 내려앉을 때), soil_trickle(흙 흐르는 반복 소리) 조각이 있으면 씁니다.
///   없으면 소리 없이 동작합니다(코드로 만든 소리는 쓰지 않음).
/// 뚜껑 처짐과 판자 조각은 BreakableCoffin이 합니다.
/// </summary>
[DisallowMultipleComponent]
public class CoffinWoodFx : MonoBehaviour
{
    public const string WoodMaterialPath = "BuriedFx/M_CoffinWood";
    public const string DentMaterialPath = "BuriedFx/M_CoffinDent";
    private const string OldWoodMaterialName = "Planks024C_1K-JPG_Color";

    [Header("나무 재질")]
    [SerializeField] private bool swapWoodMaterial = true;

    [Header("맞은 자리 흠집")]
    [SerializeField] private bool dents = true;
    [Tooltip("흠집 크기(m): 결 방향 길이, 너비")]
    [SerializeField] private Vector2 dentSize = new Vector2(0.085f, 0.055f);
    [SerializeField, Range(0f, 0.5f)] private float dentSizeJitter = 0.25f;

    [Header("흙")]
    [SerializeField] private bool soil = true;
    [Tooltip("이 타격부터 금 사이로 흙이 흘러내림")]
    [SerializeField, Min(1)] private int trickleFromHit = 2;
    [Tooltip("흘러내리는 자리 하나당 1초에 떨어지는 흙 가루 수(타격이 하나 늘 때마다 더함)")]
    [SerializeField, Range(0f, 40f)] private float tricklePerHit = 6f;
    [Tooltip("칠 때마다 떨어지는 흙 알갱이(가루, 덩어리)")]
    [SerializeField] private Vector2Int burstPerHit = new Vector2Int(24, 3);
    [Tooltip("부서질 때 쏟아지는 흙(가루, 덩어리)")]
    [SerializeField] private Vector2Int burstOnBreak = new Vector2Int(160, 18);
    [SerializeField] private Color soilColor = new Color(0.16f, 0.12f, 0.08f, 1f);

    [Header("소리 (파일이 있을 때만)")]
    [SerializeField, Range(0f, 1f)] private float creakVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float trickleVolume = 0.12f;

    private BreakableCoffin coffin;
    private CoffinHitDebris debris;
    private Material woodMaterial;
    private Material dentMaterial;
    private ParticleSystem soilSystem;
    private AudioSource oneShot;
    private AudioSource trickleSource;
    private AudioClip creakClip;
    private AudioClip trickleClip;
    private readonly List<Vector3> tricklePointsLocal = new List<Vector3>();
    private readonly List<GameObject> dentObjects = new List<GameObject>();
    private float trickleCarry;
    private bool floorHooked;
    private int swappedRenderers;

    private static Texture2D[] dentAlbedo;
    private static Texture2D[] dentNormal;
    private static Mesh quadMesh;

    public Material WoodMaterial => woodMaterial;
    public Material DentMaterial => dentMaterial;
    public int SwappedRenderers => swappedRenderers;
    public int DentCount => dentObjects.Count;
    public int TricklePoints => tricklePointsLocal.Count;
    public ParticleSystem Soil => soilSystem;
    public bool SoilHitsFloor => floorHooked;
    public bool HasCreakSound => creakClip != null;
    public bool HasTrickleSound => trickleClip != null;
    public static int DentVariants => dentAlbedo != null ? dentAlbedo.Length : 0;

    private void Awake()
    {
        coffin = GetComponent<BreakableCoffin>();
        woodMaterial = Resources.Load<Material>(WoodMaterialPath);
        dentMaterial = Resources.Load<Material>(DentMaterialPath);
        if (dentMaterial != null)
        {
            // 요철 맵은 흠집마다 MaterialPropertyBlock으로 넣으므로 재질 파일에는 비어 있습니다.
            // Unity가 재질을 다시 저장하며 _NORMALMAP 키워드를 지울 수 있어, 실행 중 복사본에서 켜 둡니다.
            dentMaterial = new Material(dentMaterial) { name = "M_CoffinDent (실행 중)" };
            dentMaterial.EnableKeyword("_NORMALMAP");
        }
        if (swapWoodMaterial && woodMaterial != null)
            SwapWoodMaterial();
        else if (woodMaterial == null)
            Debug.LogWarning("[관 재질] Resources/" + WoodMaterialPath + " 재질을 찾지 못해 예전 재질을 그대로 씁니다.", this);

        if (dents && dentMaterial != null)
            EnsureDentTextures();
        if (soil && BuriedFx.MaterialsAvailable)
            soilSystem = CreateSoil();

        creakClip = BuriedSfx.Get("wood_creak");
        trickleClip = BuriedSfx.Get("soil_trickle");
        oneShot = BuriedFx.CreateSource(gameObject, true, 0.3f, 4f);
        if (trickleClip != null)
        {
            var go = new GameObject("SoilTrickleSound");
            go.transform.SetParent(transform, false);
            trickleSource = BuriedFx.CreateSource(go, true, 0.2f, 3f);
            trickleSource.clip = trickleClip;
            trickleSource.loop = true;
            trickleSource.volume = 0f;
        }
    }

    private void Start()
    {
        debris = GetComponent<CoffinHitDebris>();
        TryHookFloor();
    }

    // 관 바닥 판(CoffinHitDebris가 만듦)이 생긴 뒤에 흙 입자 충돌 면으로 연결합니다(만드는 순서가 정해져 있지 않아 Update에서도 시도).
    private void TryHookFloor()
    {
        if (floorHooked || soilSystem == null)
            return;
        if (debris == null)
            debris = GetComponent<CoffinHitDebris>();
        if (debris == null || debris.FloorPlane == null)
            return;
        ParticleSystem.CollisionModule collision = soilSystem.collision;
        collision.SetPlane(0, debris.FloorPlane);
        floorHooked = true;
    }

    private void OnEnable()
    {
        if (coffin == null)
            coffin = GetComponent<BreakableCoffin>();
        if (coffin != null)
        {
            coffin.HitAtPoint += OnHit;
            coffin.Broken += OnBroken;
            coffin.Sagged += OnSagged;
        }
    }

    private void OnDisable()
    {
        if (coffin != null)
        {
            coffin.HitAtPoint -= OnHit;
            coffin.Broken -= OnBroken;
            coffin.Sagged -= OnSagged;
        }
    }

    // ───────────── 나무 재질 ─────────────

    private void SwapWoodMaterial()
    {
        swappedRenderers = 0;
        foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (renderer.gameObject.scene != gameObject.scene)
                continue;
            Material[] mats = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == OldWoodMaterialName)
                {
                    mats[i] = woodMaterial;
                    changed = true;
                }
            }

            if (changed)
            {
                renderer.sharedMaterials = mats;
                swappedRenderers++;
            }
        }

        Debug.Log($"[관 재질] 나무 재질을 바꿨습니다(렌더러 {swappedRenderers}개).", this);
    }

    // ───────────── 타격 ─────────────

    private void OnHit(Vector3 point, int hitCount)
    {
        if (coffin == null)
            return;
        Vector3 onLid = coffin.ProjectToLid(point);
        if (dents && dentMaterial != null)
            AddDent(onLid);

        if (soilSystem != null && hitCount >= trickleFromHit)
        {
            Transform lid = coffin.LidSurface != null ? coffin.LidSurface : transform;
            tricklePointsLocal.Add(lid.InverseTransformPoint(onLid));
            BurstSoil(onLid, burstPerHit.x, burstPerHit.y, 0.03f, 0.25f);
        }
    }

    private void OnSagged(float sag)
    {
        if (creakClip != null && oneShot != null)
        {
            oneShot.transform.position = coffin.LidSurface != null ? coffin.LidSurface.position : transform.position;
            oneShot.pitch = Random.Range(0.92f, 1.05f);
            oneShot.PlayOneShot(creakClip, creakVolume);
        }

        if (soilSystem != null && coffin != null)
            BurstSoil(coffin.LidCenter - coffin.UpDirection * 0.01f, burstPerHit.x / 2, 0, 0.25f, 0.1f);
    }

    private void OnBroken()
    {
        tricklePointsLocal.Clear();
        if (trickleSource != null)
            trickleSource.Stop();
        if (soilSystem != null && coffin != null)
            BurstSoil(coffin.LidCenter, burstOnBreak.x, burstOnBreak.y, 0.3f, 0.6f);
        foreach (GameObject dent in dentObjects)
        {
            if (dent != null)
                dent.SetActive(false); // 뚜껑과 함께 사라짐
        }
    }

    private void Update()
    {
        TryHookFloor();
        if (soilSystem == null || coffin == null || coffin.IsBroken || tricklePointsLocal.Count == 0)
        {
            if (trickleSource != null && trickleSource.isPlaying && (coffin == null || coffin.IsBroken))
                trickleSource.Stop();
            return;
        }

        int extraHits = Mathf.Max(0, coffin.HitCount - trickleFromHit + 1);
        float rate = tricklePerHit * extraHits * tricklePointsLocal.Count;
        trickleCarry += rate * Time.deltaTime;
        int count = Mathf.FloorToInt(trickleCarry);
        trickleCarry -= count;
        Transform lid = coffin.LidSurface != null ? coffin.LidSurface : transform;
        Vector3 up = coffin.UpDirection;
        for (int i = 0; i < count; i++)
        {
            // 흙은 주로 벌어진 틈(금)에서 흘러내립니다. 금이 없으면 맞은 자리에서.
            Vector3 point = Random.value < 0.75f && coffin.TrySampleCrackGap(out Vector3 crackPoint)
                ? crackPoint
                : lid.TransformPoint(tricklePointsLocal[Random.Range(0, tricklePointsLocal.Count)]);
            EmitGrain(point - up * 0.004f + Random.insideUnitSphere * 0.006f, -up * Random.Range(0.02f, 0.12f), Random.Range(0.0008f, 0.0022f));
        }

        if (trickleSource != null)
        {
            if (!trickleSource.isPlaying)
            {
                trickleSource.transform.position = lid.TransformPoint(tricklePointsLocal[tricklePointsLocal.Count - 1]);
                trickleSource.Play();
            }

            trickleSource.volume = Mathf.MoveTowards(trickleSource.volume, trickleVolume * Mathf.Clamp01(extraHits / 2f), Time.deltaTime);
        }
    }

    // ───────────── 흠집 ─────────────

    private void AddDent(Vector3 onLid)
    {
        Vector3 up = coffin.UpDirection;
        // 흠집도 금과 같은 나뭇결 방향(뚜껑 텍스처에서 읽음)으로 둡니다.
        Vector3 along = coffin.GrainDirection;
        along = Vector3.ProjectOnPlane(along, up).normalized;
        if (along.sqrMagnitude < 0.01f)
            along = Vector3.ProjectOnPlane(Vector3.forward, up).normalized;

        var dent = new GameObject("LidDent", typeof(MeshFilter), typeof(MeshRenderer));
        Transform parent = coffin.LidSurface != null ? coffin.LidSurface : transform;
        // 금(뚜껑 면에서 3mm 아래)보다 뚜껑 쪽에 두어 금이 흠집 위에 그려지게 합니다.
        dent.transform.position = onLid - up * 0.0015f;
        // 판의 앞면(-Z 쪽에서 보임)이 아래(관 안쪽)를 보게: 앞쪽(+Z) = 위, 그림의 위쪽 = 나뭇결 방향
        dent.transform.rotation = Quaternion.LookRotation(up, along) * Quaternion.Euler(0f, 0f, Random.Range(-12f, 12f));
        dent.transform.SetParent(parent, true);
        float jitter = 1f + Random.Range(-dentSizeJitter, dentSizeJitter);
        SetWorldScale(dent.transform, new Vector3(dentSize.y * jitter, dentSize.x * jitter, 1f));

        dent.GetComponent<MeshFilter>().sharedMesh = QuadMesh;
        var renderer = dent.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = dentMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        int variant = Random.Range(0, dentAlbedo.Length);
        var block = new MaterialPropertyBlock();
        block.SetTexture("_BaseMap", dentAlbedo[variant]);
        block.SetTexture("_BumpMap", dentNormal[variant]);
        renderer.SetPropertyBlock(block);
        dentObjects.Add(dent);
    }

    private static void SetWorldScale(Transform t, Vector3 world)
    {
        Vector3 parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
        // 흠집 판은 뚜껑 면과 같은 방향이 아닐 수 있어 대략값(축별 나눗셈)으로 맞춥니다. 크기 차이는 몇 mm 수준.
        Vector3 local = new Vector3(
            parentScale.x != 0f ? world.x / Mathf.Abs(parentScale.x) : world.x,
            parentScale.y != 0f ? world.y / Mathf.Abs(parentScale.y) : world.y,
            parentScale.z != 0f ? world.z / Mathf.Abs(parentScale.z) : world.z);
        t.localScale = local;
        // 회전이 섞여 축이 바뀌었으면 월드 크기를 다시 재서 보정
        Vector3 lossy = t.lossyScale;
        t.localScale = new Vector3(
            local.x * (lossy.x != 0f ? world.x / Mathf.Abs(lossy.x) : 1f),
            local.y * (lossy.y != 0f ? world.y / Mathf.Abs(lossy.y) : 1f),
            local.z);
    }

    private static Mesh QuadMesh
    {
        get
        {
            if (quadMesh == null)
                quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            return quadMesh;
        }
    }

    /// <summary>흠집 그림 3가지(색·요철)를 한 번 만들어 둡니다.</summary>
    public static void EnsureDentTextures()
    {
        if (dentAlbedo != null && dentAlbedo[0] != null)
            return;
        const int variants = 3;
        dentAlbedo = new Texture2D[variants];
        dentNormal = new Texture2D[variants];
        for (int v = 0; v < variants; v++)
            MakeDentTexture(v, out dentAlbedo[v], out dentNormal[v]);
    }

    private static void MakeDentTexture(int variant, out Texture2D albedo, out Texture2D normal)
    {
        const int size = 128;
        var rng = new System.Random(4127 + variant * 977);
        float seed = variant * 13.37f;
        var height = new float[size * size];
        var alpha = new float[size * size];
        var col = new Color32[size * size];
        var nrm = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // u: 너비(-1~1), v: 결 방향(-1~1)
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float angle = Mathf.Atan2(v, u);
                float edgeNoise = Mathf.PerlinNoise(seed + Mathf.Cos(angle) * 2.2f + 5f, seed + Mathf.Sin(angle) * 2.2f + 5f);
                // 결 방향으로 쪼개져 길쭉하고 가장자리가 들쭉날쭉
                float r = Mathf.Sqrt(u * u * 1.0f + v * v * 0.55f) / (0.72f + 0.35f * edgeNoise);
                float grain = Mathf.PerlinNoise(seed + u * 9f, seed * 0.3f + v * 1.2f);
                float splinter = Mathf.Pow(Mathf.PerlinNoise(seed + u * 22f, seed + v * 2.5f), 3f);
                // 결을 따라 뻗은 가는 갈라짐
                float streak = Mathf.Clamp01((splinter - 0.18f) * 4f) * Mathf.Clamp01(1.6f - Mathf.Abs(u) * 1.4f);
                float inside = Mathf.Clamp01((1f - r) * 6f);
                float a = Mathf.Max(inside, streak * Mathf.Clamp01(1.4f - r));
                alpha[y * size + x] = a;
                // 가운데가 움푹(높이 낮음), 결 따라 패임
                float bowl = Mathf.Clamp01(1f - r);
                height[y * size + x] = -(bowl * bowl) * 1.2f - streak * 0.5f + (grain - 0.5f) * 0.25f * inside;

                // 색: 눌린 가운데는 어둡게, 가장자리 쪼개진 결은 갓 드러난 밝은 나무
                float fresh = Mathf.Clamp01((r - 0.55f) * 3f) * inside + streak * 0.6f;
                Color dark = new Color(0.07f, 0.05f, 0.03f);
                Color freshWood = new Color(0.36f, 0.25f, 0.14f);
                Color c = Color.Lerp(dark, freshWood, Mathf.Clamp01(fresh * (0.6f + 0.6f * grain)));
                c *= 0.85f + 0.3f * (float)rng.NextDouble();
                col[y * size + x] = new Color(c.r, c.g, c.b, a);
            }
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float hl = height[y * size + Mathf.Max(0, x - 1)];
                float hr = height[y * size + Mathf.Min(size - 1, x + 1)];
                float hd = height[Mathf.Max(0, y - 1) * size + x];
                float hu = height[Mathf.Min(size - 1, y + 1) * size + x];
                var n = new Vector3((hl - hr) * 6f, (hd - hu) * 6f, 1f).normalized;
                nrm[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }

        albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "FX_LidDent" + variant, wrapMode = TextureWrapMode.Clamp };
        albedo.SetPixels32(col);
        albedo.Apply(true, true);
        normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "FX_LidDentNormal" + variant, wrapMode = TextureWrapMode.Clamp };
        normal.SetPixels32(nrm);
        normal.Apply(true, true);
    }

    // ───────────── 흙 ─────────────

    private ParticleSystem CreateSoil()
    {
        ParticleSystem ps = BuriedFx.CreateParticles("CoffinSoil", transform, BuriedFx.AlphaMaterial, 600);
        ParticleSystem.MainModule main = ps.main;
        main.gravityModifier = 1f;

        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.dampen = 0.9f;
        collision.bounce = 0.05f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.5f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = gradient;
        return ps;
    }

    private void EmitGrain(Vector3 position, Vector3 velocity, float size)
    {
        var emit = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startSize = size,
            startLifetime = Random.Range(2.5f, 4f),
            startColor = soilColor * Random.Range(0.75f, 1.15f),
        };
        soilSystem.Emit(emit, 1);
    }

    /// <summary>흙 가루(grains)와 덩어리(clumps)를 한꺼번에 떨어뜨립니다(자동 점검도 부름).</summary>
    public void BurstSoil(Vector3 center, int grains, int clumps, float spread, float pushDown)
    {
        if (soilSystem == null || coffin == null)
            return;
        Vector3 up = coffin.UpDirection;
        for (int i = 0; i < grains; i++)
        {
            Vector3 offset = Vector3.ProjectOnPlane(Random.insideUnitSphere, up) * spread;
            EmitGrain(center + offset - up * 0.005f, -up * Random.Range(0.05f, 0.3f + pushDown) + offset * 0.5f, Random.Range(0.001f, 0.003f));
        }

        for (int i = 0; i < clumps; i++)
        {
            Vector3 offset = Vector3.ProjectOnPlane(Random.insideUnitSphere, up) * spread;
            EmitGrain(center + offset - up * 0.006f, -up * Random.Range(0.1f, 0.4f + pushDown) + offset, Random.Range(0.004f, 0.008f));
        }
    }
}
