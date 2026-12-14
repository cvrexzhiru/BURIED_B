using UnityEngine;

/// <summary>
/// 망치로 관 뚜껑을 칠 때 부스러기 연출(step10). 실행할 때 BuriedFx가 BreakableCoffin에 붙입니다(씬 변경 없음).
/// - 맞을 때마다: 작은 나무 조각이 맞은 자리에서 아래(관 안쪽)로 튀어 관 바닥에 떨어져 잠시 남았다가 사라지고, 먼지가 퍼집니다.
/// - 관이 부서질 때: 뚜껑 가운데서 더 많이 터집니다.
/// 기존 BreakableCoffin의 물리 나무 조각(splintersPerHit)은 그대로 두고, 이 입자는 그 위에 더합니다.
/// Quest 성능: 입자 수 제한, 그림자 없음, 바닥 판 하나와만 충돌(관 안 전체 충돌 계산 없음).
/// </summary>
[DisallowMultipleComponent]
public sealed class CoffinHitDebris : MonoBehaviour
{
    [Header("나무 조각")]
    [SerializeField, Range(0, 60)] private int chipsPerHit = 18;
    [SerializeField, Range(0, 120)] private int chipsOnBreak = 45;
    [SerializeField] private Vector2 chipSize = new Vector2(0.005f, 0.014f);
    [SerializeField] private Vector2 chipSpeed = new Vector2(0.4f, 1.4f);
    [Tooltip("바닥에 떨어진 뒤까지 포함해 조각이 보이는 시간(초). 마지막 15% 동안 작아지며 사라짐")]
    [SerializeField, Range(0.5f, 10f)] private float chipLifetime = 3.5f;
    [SerializeField] private Color chipColor = new Color(0.45f, 0.32f, 0.2f, 1f);

    [Header("먼지")]
    [SerializeField, Range(0, 40)] private int dustPerHit = 8;
    [SerializeField, Range(0, 80)] private int dustOnBreak = 20;
    [SerializeField] private Vector2 dustSize = new Vector2(0.03f, 0.08f);
    [SerializeField, Range(0.2f, 4f)] private float dustLifetime = 1.3f;
    [Tooltip("먼지는 빛을 받지 않는 재질이라 어두운 관 안에서 떠 보이지 않게 어둡고 옅게 둡니다.")]
    [SerializeField] private Color dustColor = new Color(0.32f, 0.28f, 0.23f, 0.28f);

    [Header("바닥")]
    [Tooltip("조각이 튕기는 정도(0~1)")]
    [SerializeField, Range(0f, 1f)] private float bounce = 0.25f;

    private BreakableCoffin coffin;
    private ParticleSystem chips;
    private ParticleSystem dust;
    private Transform floorPlane;

    public ParticleSystem Chips => chips;
    public ParticleSystem Dust => dust;
    public Transform FloorPlane => floorPlane;

    private void Awake()
    {
        coffin = GetComponent<BreakableCoffin>();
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

    private void OnHit(Vector3 point, int hitCount) => Burst(point, chipsPerHit, dustPerHit);

    private void OnBroken() => Burst(coffin.LidCenter, chipsOnBreak, dustOnBreak);

    /// <summary>부스러기를 뿌립니다(자동 점검도 부름).</summary>
    public void Burst(Vector3 point, int chipCount, int dustCount)
    {
        EnsureSystems();
        Vector3 down = -Up;

        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < chipCount; i++)
        {
            emit.position = point + Random.insideUnitSphere * 0.015f + down * 0.005f;
            emit.velocity = BuriedFx.RandomCone(down, 60f) * Random.Range(chipSpeed.x, chipSpeed.y);
            float size = Random.Range(chipSize.x, chipSize.y);
            emit.startSize3D = new Vector3(size, size * Random.Range(0.25f, 0.5f), size * Random.Range(1.2f, 2.5f)); // 길쭉한 나무 조각
            emit.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            emit.startLifetime = chipLifetime * Random.Range(0.85f, 1.1f);
            emit.startColor = chipColor * Random.Range(0.75f, 1.1f);
            chips.Emit(emit, 1);
        }

        var dustEmit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < dustCount; i++)
        {
            dustEmit.position = point + Random.insideUnitSphere * 0.03f + down * 0.01f;
            dustEmit.velocity = BuriedFx.RandomCone(down, 85f) * Random.Range(0.05f, 0.3f);
            dustEmit.startSize = Random.Range(dustSize.x, dustSize.y);
            dustEmit.startLifetime = dustLifetime * Random.Range(0.8f, 1.2f);
            dustEmit.rotation = Random.Range(0f, 360f);
            dustEmit.startColor = dustColor;
            dust.Emit(dustEmit, 1);
        }
    }

    private Vector3 Up => coffin != null && coffin.CoffinInterior != null ? coffin.CoffinInterior.transform.up : Vector3.up;

    private void EnsureSystems()
    {
        if (chips != null && dust != null)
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

        chips = BuriedFx.CreateParticles("CoffinChips", transform, BuriedFx.ChipMaterial, 160);
        ParticleSystem.MainModule chipMain = chips.main;
        chipMain.gravityModifier = 1f;
        chipMain.startSize3D = true;
        chipMain.startRotation3D = true;
        var chipRenderer = chips.GetComponent<ParticleSystemRenderer>();
        chipRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        chipRenderer.mesh = CubeMesh();
        chipRenderer.alignment = ParticleSystemRenderSpace.World;
        ParticleSystem.SizeOverLifetimeModule chipSizeLife = chips.sizeOverLifetime;
        chipSizeLife.enabled = true;
        chipSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
        // 날아가는 동안만 돌고, 바닥에 떨어져 멈추면 회전도 멈추도록 속도에 비례해 돌립니다.
        ParticleSystem.RotationBySpeedModule chipRot = chips.rotationBySpeed;
        chipRot.enabled = true;
        chipRot.separateAxes = true;
        chipRot.range = new Vector2(0f, 1f);
        chipRot.x = new ParticleSystem.MinMaxCurve(-14f, 14f);
        chipRot.y = new ParticleSystem.MinMaxCurve(-14f, 14f);
        chipRot.z = new ParticleSystem.MinMaxCurve(-14f, 14f);
        ParticleSystem.CollisionModule collision = chips.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.SetPlane(0, floorPlane);
        collision.bounce = bounce;
        collision.dampen = 0.55f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.5f;

        dust = BuriedFx.CreateParticles("CoffinDust", transform, BuriedFx.AlphaMaterial, 80);
        ParticleSystem.MainModule dustMain = dust.main;
        dustMain.gravityModifier = 0.03f;
        ParticleSystem.SizeOverLifetimeModule dustSizeLife = dust.sizeOverLifetime;
        dustSizeLife.enabled = true;
        dustSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f)));
        ParticleSystem.ColorOverLifetimeModule dustCol = dust.colorOverLifetime;
        dustCol.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        dustCol.color = gradient;
        ParticleSystem.VelocityOverLifetimeModule drag = dust.velocityOverLifetime;
        drag.enabled = false;
        ParticleSystem.LimitVelocityOverLifetimeModule limit = dust.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.08f; // 먼지는 금방 느려져 떠다님
        limit.limit = 0.05f;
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
