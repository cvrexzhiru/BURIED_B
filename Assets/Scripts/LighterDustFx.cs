using UnityEngine;

/// <summary>
/// step14: 라이터 불빛 근처에서만 보이는 작은 먼지(공기 중에 떠다니는 티끌).
/// - 불이 켜져 있을 때만 불꽃 둘레(반경 약 0.3m)에 조금씩 생겨 천천히 떠다니고, 불꽃 바로 위에서는 살짝 올라갑니다.
/// - 입자는 빛을 받지 않는 재질이라, 불꽃에서 멀수록·불빛이 약할수록 투명하게 해 "불빛이 닿는 곳에서만" 보이게 합니다.
///   불을 끄면 바로 보이지 않습니다.
/// - 최대 48개, 그림자 없음(Quest 부담 적음). 씬을 불러올 때 BuriedFx가 라이터에 붙입니다(씬 변경 없음).
/// </summary>
[DisallowMultipleComponent]
public sealed class LighterDustFx : MonoBehaviour
{
    [SerializeField, Range(8, 128)] private int maxDust = 48;
    [Tooltip("불이 켜져 있을 때 1초에 생기는 먼지 수")]
    [SerializeField, Range(0f, 30f)] private float dustPerSecond = 7f;
    [Tooltip("먼지가 생기는 반경(m, 불꽃 둘레)")]
    [SerializeField, Range(0.05f, 0.6f)] private float spawnRadius = 0.3f;
    [Tooltip("이 거리(m)보다 불꽃에서 멀면 보이지 않습니다.")]
    [SerializeField, Range(0.1f, 1f)] private float visibleRange = 0.45f;
    [SerializeField] private Vector2 dustSize = new Vector2(0.0018f, 0.0038f);
    [SerializeField] private Vector2 dustLifetime = new Vector2(5f, 9f);
    [SerializeField] private Color dustColor = new Color(1f, 0.86f, 0.62f, 0.55f);
    [Tooltip("떠다니는 세기(m/s², 무작위로 방향이 바뀜)")]
    [SerializeField, Range(0f, 0.05f)] private float drift = 0.012f;
    [Tooltip("불꽃 바로 위에서 올라가는 세기(m/s²)")]
    [SerializeField, Range(0f, 0.2f)] private float heatRise = 0.05f;

    private LighterController lighter;
    private ParticleSystem dust;
    private ParticleSystem.Particle[] buffer;
    private float carry;

    /// <summary>지금 떠다니는 먼지 수(자동 점검용)</summary>
    public int DustCount => dust != null ? dust.particleCount : 0;
    public int MaxDust => maxDust;

    private void Start()
    {
        lighter = GetComponent<LighterController>();
        Material material = BuriedFx.AlphaMaterial;
        if (lighter == null || material == null)
        {
            enabled = false;
            return;
        }

        // 라이터를 따라다니지 않게 부모 없이 만듭니다(월드 공간).
        dust = BuriedFx.CreateParticles("LighterDust", null, material, maxDust);
        dust.gameObject.name = "LighterDust (실행 중)";
        ParticleSystem.MainModule main = dust.main;
        main.gravityModifier = 0f;
        var renderer = dust.GetComponent<ParticleSystemRenderer>();
        renderer.sortingFudge = 10f;
        buffer = new ParticleSystem.Particle[maxDust];
    }

    private void OnDestroy()
    {
        if (dust != null)
            Destroy(dust.gameObject);
    }

    private void LateUpdate()
    {
        if (dust == null || lighter == null)
            return;

        float dt = Time.deltaTime;
        bool lit = lighter.IsLit;
        Vector3 flame = lighter.FlamePosition;

        if (lit)
        {
            carry += dustPerSecond * dt;
            int count = Mathf.FloorToInt(carry);
            carry -= count;
            for (int i = 0; i < count && dust.particleCount < maxDust; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = flame + Random.insideUnitSphere * spawnRadius,
                    velocity = Random.insideUnitSphere * 0.01f,
                    startSize = Random.Range(dustSize.x, dustSize.y),
                    startLifetime = Random.Range(dustLifetime.x, dustLifetime.y),
                    startColor = new Color(dustColor.r, dustColor.g, dustColor.b, 0f),
                };
                dust.Emit(emit, 1);
            }
        }

        int alive = dust.GetParticles(buffer);
        if (alive == 0)
            return;

        float strength = lit ? Mathf.Clamp01(lighter.LightStrength) : 0f;
        for (int i = 0; i < alive; i++)
        {
            ParticleSystem.Particle p = buffer[i];
            Vector3 offset = p.position - flame;
            float distance = offset.magnitude;

            // 천천히 이리저리 떠다니고, 불꽃 바로 위에서는 데워진 공기를 타고 조금 올라갑니다.
            Vector3 velocity = p.velocity + Random.insideUnitSphere * (drift * dt * 10f);
            float above = Vector3.Dot(offset, Vector3.up);
            float sideways = Vector3.ProjectOnPlane(offset, Vector3.up).magnitude;
            if (above > -0.02f && sideways < 0.06f)
                velocity += Vector3.up * (heatRise * dt);
            velocity = Vector3.ClampMagnitude(velocity * (1f - 0.5f * dt), 0.04f);
            p.velocity = velocity;

            // 불빛이 닿는 곳에서만 보임: 불꽃에서 멀수록, 생기고 사라질 때, 불빛이 약할수록 투명하게
            float near = 1f - Mathf.Clamp01(distance / visibleRange);
            float life = p.startLifetime > 0f ? 1f - p.remainingLifetime / p.startLifetime : 0f;
            float fade = Mathf.Clamp01(life / 0.15f) * Mathf.Clamp01((1f - life) / 0.25f);
            float alpha = dustColor.a * near * near * fade * strength;
            p.startColor = new Color(dustColor.r, dustColor.g, dustColor.b, alpha);
            buffer[i] = p;
        }

        dust.SetParticles(buffer, alive);
    }
}
