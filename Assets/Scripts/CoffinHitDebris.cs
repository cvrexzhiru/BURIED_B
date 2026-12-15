using UnityEngine;

/// <summary>
/// 망치로 관 뚜껑을 칠 때 부스러기 연출(step10, 2차: 가루 느낌).
/// 실행할 때 BuriedFx가 BreakableCoffin에 붙입니다(씬 변경 없음).
/// - 나무 가루: 아주 작은 알갱이가 크기 제각각(대부분 아주 작고 가끔 조금 큼)으로 흩날리며 천천히 떨어지다 사라짐
/// - 잔조각: 작고 얇은 나무 부스러기 몇 개만(크기·모양 제각각), 관 바닥에 떨어져 잠깐 남음
/// - 먼지: 옅게 퍼졌다 사라짐
/// - 기존 BreakableCoffin의 큰 물리 조각(2~4.5cm)은 크고 균일해 보여 실행 중에 끕니다(useBuiltInSplinters).
/// - 타격음(3차): Resources/BuriedSfx/Cut/hammer_hit(나무 타격.mp3에서 자름)을 맞은 자리에서 냅니다. PC·VR 모두.
///   칠 때마다 높낮이·크기를 조금씩 바꾸고, 부서질 때는 낮고 크게 한 번 더 냅니다. 파일이 없으면 소리 없이(VR은 망치의 코드 소리).
/// Quest 성능: 입자 수 제한, 그림자 없음, 바닥 판 하나와만 충돌, 흩날림 노이즈는 낮은 품질.
/// </summary>
[DisallowMultipleComponent]
public sealed class CoffinHitDebris : MonoBehaviour
{
    [Header("나무 가루 (흩날림)")]
    [SerializeField, Range(0, 150)] private int powderPerHit = 45;
    [SerializeField, Range(0, 300)] private int powderOnBreak = 140;
    [Tooltip("알갱이 크기 범위(m). 대부분 최소값 가까이, 가끔 최대값 가까이로 뽑습니다.")]
    [SerializeField] private Vector2 powderSize = new Vector2(0.0008f, 0.0045f);
    [SerializeField] private Vector2 powderSpeed = new Vector2(0.1f, 0.6f);
    [SerializeField] private Vector2 powderLifetime = new Vector2(1.4f, 3f);
    [Tooltip("가루가 떨어지는 정도(중력 배수). 작을수록 오래 떠다님")]
    [SerializeField, Range(0f, 1f)] private float powderGravity = 0.22f;
    [Tooltip("공기에 흩날리는 세기")]
    [SerializeField, Range(0f, 1f)] private float flutter = 0.22f;
    [SerializeField] private Color powderColor = new Color(0.55f, 0.43f, 0.3f, 0.9f);

    [Header("잔조각")]
    [SerializeField, Range(0, 20)] private int sliversPerHit = 4;
    [SerializeField, Range(0, 40)] private int sliversOnBreak = 12;
    [SerializeField] private Vector2 sliverSize = new Vector2(0.0015f, 0.006f);
    [SerializeField, Range(0.5f, 6f)] private float sliverLifetime = 2.5f;

    [Header("먼지")]
    [SerializeField, Range(0, 40)] private int dustPerHit = 8;
    [SerializeField, Range(0, 80)] private int dustOnBreak = 22;
    [SerializeField] private Vector2 dustSize = new Vector2(0.03f, 0.08f);
    [SerializeField, Range(0.2f, 4f)] private float dustLifetime = 1.4f;
    [Tooltip("먼지는 빛을 받지 않는 재질이라 어두운 관 안에서 떠 보이지 않게 어둡고 옅게 둡니다.")]
    [SerializeField] private Color dustColor = new Color(0.32f, 0.28f, 0.23f, 0.28f);

    [Header("타격음 (3차)")]
    [SerializeField] private bool playHitSound = true;
    [SerializeField, Range(0f, 1f)] private float hitVolume = 0.85f;
    [Tooltip("칠 때마다 바뀌는 높낮이 범위")]
    [SerializeField] private Vector2 hitPitch = new Vector2(0.9f, 1.08f);
    [Tooltip("칠 때마다 바뀌는 크기 배수 범위")]
    [SerializeField] private Vector2 hitVolumeJitter = new Vector2(0.8f, 1f);
    [SerializeField, Range(0f, 1f)] private float breakVolume = 1f;
    [SerializeField, Range(0.5f, 1f)] private float breakPitch = 0.78f;

    [Header("기존 물리 조각")]
    [Tooltip("끄면(기본) BreakableCoffin의 큰 물리 나무 조각을 실행 중에 0개로 합니다.")]
    [SerializeField] private bool useBuiltInSplinters = false;

    private BreakableCoffin coffin;
    private ParticleSystem powder;
    private ParticleSystem slivers;
    private ParticleSystem dust;
    private Transform floorPlane;
    private AudioSource hitSource;
    private AudioClip hitClip;

    public ParticleSystem Powder => powder;
    public ParticleSystem Slivers => slivers;
    public ParticleSystem Dust => dust;
    public Transform FloorPlane => floorPlane;
    public Vector2 PowderSizeRange => powderSize;
    public Vector2 SliverSizeRange => sliverSize;
    /// <summary>타격음 파일 조각(없으면 null)</summary>
    public AudioClip HitClip => hitClip;
    public AudioSource HitSource => hitSource;

    private void Awake()
    {
        coffin = GetComponent<BreakableCoffin>();
        if (coffin != null && !useBuiltInSplinters)
            coffin.SplintersPerHit = 0;

        hitClip = BuriedSfx.Get("hammer_hit");
        if (playHitSound && hitClip != null)
        {
            var go = new GameObject("HitSound");
            go.transform.SetParent(transform, false);
            hitSource = BuriedFx.CreateSource(go, true, 0.3f, 5f);
        }
    }

    private void OnEnable()
    {
        if (coffin == null)
            coffin = GetComponent<BreakableCoffin>();
        if (coffin == null)
            return;
        coffin.HitAtPoint += OnHit;
        coffin.Broken += OnBroken;
    }

    private void OnDisable()
    {
        if (coffin == null)
            return;
        coffin.HitAtPoint -= OnHit;
        coffin.Broken -= OnBroken;
    }

    private void OnHit(Vector3 point, int hitCount)
    {
        PlayHit(point, Random.Range(hitPitch.x, hitPitch.y), hitVolume * Random.Range(hitVolumeJitter.x, hitVolumeJitter.y));
        Burst(point, powderPerHit, sliversPerHit, dustPerHit);
    }

    private void OnBroken()
    {
        PlayHit(coffin.LidCenter, breakPitch, breakVolume);
        Burst(coffin.LidCenter, powderOnBreak, sliversOnBreak, dustOnBreak);
    }

    /// <summary>타격음 한 번(자동 점검도 부름). 파일 조각이 없으면 아무것도 안 함</summary>
    public void PlayHit(Vector3 point, float pitch, float volume)
    {
        if (hitSource == null || hitClip == null)
            return;
        hitSource.transform.position = point;
        hitSource.pitch = pitch;
        hitSource.PlayOneShot(hitClip, volume);
    }

    /// <summary>부스러기를 뿌립니다(자동 점검도 부름).</summary>
    public void Burst(Vector3 point, int powderCount, int sliverCount, int dustCount)
    {
        EnsureSystems();
        Vector3 down = -Up;

        // 나무 가루: 크기를 한쪽으로 치우친 분포로 뽑아 대부분 아주 작고 가끔 조금 큰 알갱이
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < powderCount; i++)
        {
            p.position = point + Random.insideUnitSphere * 0.02f + down * 0.004f;
            p.velocity = BuriedFx.RandomCone(down, 75f) * Random.Range(powderSpeed.x, powderSpeed.y);
            p.startSize = Mathf.Lerp(powderSize.x, powderSize.y, Mathf.Pow(Random.value, 2.6f));
            p.startLifetime = Random.Range(powderLifetime.x, powderLifetime.y);
            float shade = Random.Range(0.65f, 1.15f);
            p.startColor = new Color(powderColor.r * shade, powderColor.g * shade, powderColor.b * shade, powderColor.a);
            p.rotation = Random.Range(0f, 360f);
            powder.Emit(p, 1);
        }

        // 잔조각: 몇 개만, 길이·두께를 따로 뽑아 모양이 제각각
        var s = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < sliverCount; i++)
        {
            s.position = point + Random.insideUnitSphere * 0.012f + down * 0.004f;
            s.velocity = BuriedFx.RandomCone(down, 55f) * Random.Range(0.3f, 1.1f);
            float length = Mathf.Lerp(sliverSize.x, sliverSize.y, Mathf.Pow(Random.value, 1.8f));
            s.startSize3D = new Vector3(
                length * Random.Range(0.2f, 0.55f),
                length * Random.Range(0.08f, 0.25f),
                length * Random.Range(1f, 2.2f));
            s.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            s.startLifetime = sliverLifetime * Random.Range(0.7f, 1.15f);
            slivers.Emit(s, 1);
        }

        var d = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < dustCount; i++)
        {
            d.position = point + Random.insideUnitSphere * 0.03f + down * 0.01f;
            d.velocity = BuriedFx.RandomCone(down, 85f) * Random.Range(0.05f, 0.3f);
            d.startSize = Random.Range(dustSize.x, dustSize.y);
            d.startLifetime = dustLifetime * Random.Range(0.8f, 1.2f);
            d.rotation = Random.Range(0f, 360f);
            d.startColor = dustColor;
            dust.Emit(d, 1);
        }
    }

    private Vector3 Up => coffin != null && coffin.CoffinInterior != null ? coffin.CoffinInterior.transform.up : Vector3.up;

    private void EnsureSystems()
    {
        if (powder != null && slivers != null && dust != null)
            return;

        // 관 바닥(내부 영역 아랫면)에 충돌 판을 둡니다. 판의 위쪽(up)이 법선입니다.
        floorPlane = new GameObject("DebrisFloorPlane").transform;
        floorPlane.SetParent(transform, false);
        BoxCollider interior = coffin != null ? coffin.CoffinInterior : null;
        if (interior != null)
        {
            Vector3 bottom = interior.center - Vector3.up * (interior.size.y * 0.5f);
            floorPlane.SetPositionAndRotation(interior.transform.TransformPoint(bottom), interior.transform.rotation);
        }
        else
        {
            floorPlane.SetPositionAndRotation(transform.position - Vector3.up * 0.5f, Quaternion.identity);
            Debug.LogWarning("[부스러기] 관 내부 영역이 없어 관 아래 0.5m를 바닥으로 씁니다.", this);
        }

        // 나무 가루: 부드러운 점, 천천히 떨어지며 흩날리고 마지막에 옅어짐
        powder = BuriedFx.CreateParticles("CoffinPowder", transform, BuriedFx.AlphaMaterial, 400);
        ParticleSystem.MainModule powderMain = powder.main;
        powderMain.gravityModifier = powderGravity;
        ParticleSystem.NoiseModule noise = powder.noise;
        noise.enabled = flutter > 0f;
        noise.strength = flutter;
        noise.frequency = 1.6f;
        noise.scrollSpeed = 0.6f;
        noise.damping = true;
        noise.quality = ParticleSystemNoiseQuality.Low;
        ParticleSystem.LimitVelocityOverLifetimeModule drag = powder.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.25f;     // 공기 저항: 처음 튄 뒤 금방 느려져 떠다님
        drag.dampen = 0.12f;
        ParticleSystem.ColorOverLifetimeModule powderCol = powder.colorOverLifetime;
        powderCol.enabled = true;
        powderCol.color = FadeGradient(0f, 0.05f, 0.6f);
        ParticleSystem.CollisionModule powderHit = powder.collision;
        powderHit.enabled = true;
        powderHit.type = ParticleSystemCollisionType.Planes;
        powderHit.SetPlane(0, floorPlane);
        powderHit.bounce = 0f;
        powderHit.dampen = 1f;  // 바닥에 닿으면 그대로 내려앉음
        powderHit.radiusScale = 0.5f;

        // 잔조각: 작은 상자 메시(빛을 받음), 날아가는 동안만 회전, 바닥에 떨어져 잠깐 남았다 작아지며 사라짐
        slivers = BuriedFx.CreateParticles("CoffinSlivers", transform, BuriedFx.ChipMaterial, 60);
        ParticleSystem.MainModule sliverMain = slivers.main;
        sliverMain.gravityModifier = 1f;
        sliverMain.startSize3D = true;
        sliverMain.startRotation3D = true;
        var sliverRenderer = slivers.GetComponent<ParticleSystemRenderer>();
        sliverRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        sliverRenderer.mesh = CubeMesh();
        sliverRenderer.alignment = ParticleSystemRenderSpace.World;
        ParticleSystem.SizeOverLifetimeModule sliverSizeLife = slivers.sizeOverLifetime;
        sliverSizeLife.enabled = true;
        sliverSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
        ParticleSystem.RotationBySpeedModule sliverRot = slivers.rotationBySpeed;
        sliverRot.enabled = true;
        sliverRot.separateAxes = true;
        sliverRot.range = new Vector2(0f, 1f);
        sliverRot.x = new ParticleSystem.MinMaxCurve(-14f, 14f);
        sliverRot.y = new ParticleSystem.MinMaxCurve(-14f, 14f);
        sliverRot.z = new ParticleSystem.MinMaxCurve(-14f, 14f);
        ParticleSystem.CollisionModule sliverHit = slivers.collision;
        sliverHit.enabled = true;
        sliverHit.type = ParticleSystemCollisionType.Planes;
        sliverHit.SetPlane(0, floorPlane);
        sliverHit.bounce = 0.2f;
        sliverHit.dampen = 0.6f;
        sliverHit.radiusScale = 0.5f;

        dust = BuriedFx.CreateParticles("CoffinDust", transform, BuriedFx.AlphaMaterial, 80);
        ParticleSystem.MainModule dustMain = dust.main;
        dustMain.gravityModifier = 0.03f;
        ParticleSystem.SizeOverLifetimeModule dustSizeLife = dust.sizeOverLifetime;
        dustSizeLife.enabled = true;
        dustSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f)));
        ParticleSystem.ColorOverLifetimeModule dustCol = dust.colorOverLifetime;
        dustCol.enabled = true;
        dustCol.color = FadeGradient(0f, 0.15f, 0f);
        ParticleSystem.LimitVelocityOverLifetimeModule limit = dust.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.08f;
        limit.limit = 0.05f;
    }

    /// <summary>처음 fadeIn까지 나타나고, holdUntil 뒤부터 끝까지 사라지는 흰색 그라데이션</summary>
    private static Gradient FadeGradient(float start, float fadeIn, float holdUntil)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            holdUntil > fadeIn
                ? new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0f, 1f) });
        return gradient;
    }

    private static Mesh cube;

    private static Mesh CubeMesh()
    {
        if (cube != null)
            return cube;
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube = temp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(temp);
        return cube;
    }
}
