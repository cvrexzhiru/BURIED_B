using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// step11 라이터 불빛·불꽃 다듬기. BuriedFx가 씬을 불러올 때 LighterController가 있는 오브젝트에 붙입니다(씬 변경 없음).
/// - 불빛 일렁임: 밝기가 불규칙하게 살짝 오르내리고, 불빛 위치가 몇 mm 흔들려 관 벽의 빛·그림자가 살아 움직입니다.
///   (LighterController가 매 프레임 연료에 맞춰 정한 밝기에 곱합니다.)
/// - 움직임 반응: 라이터를 빠르게 움직이면 불꽃이 움직임 반대쪽으로 휘고, 잠깐 약해졌다가 돌아옵니다.
/// - 불안정: 라이터를 켜 둔 채 남은 시간 20초부터(약한 불 소리와 같은 때) 불꽃이 작아지고 더 크게 흔들리며 가끔 꺼질 듯 깜빡입니다.
/// - 작은 연기: 불꽃 위로 아주 옅은 연기가 올라갑니다.
/// - 불빛 그림자: 지금 그래픽 설정(PC)이 추가 불빛 그림자를 지원할 때만 켭니다. Quest 설정(Mobile)은 꺼져 있어 그대로 꺼짐.
///   켜고 끄기는 castShadows. Quest에서 켤지는 기기 확인 때 정합니다(VR_CHECKLIST의 Quest 목록).
/// 불꽃 모양(파란 심지·날름거림)은 셰이더 BURIED/Lighter Flame이 그리고, 이 컴포넌트는 값(_Lean·_HeightMul·_Unsteady)만 넣습니다.
/// </summary>
[DisallowMultipleComponent]
public class LighterFlameFx : MonoBehaviour
{
    [Header("불빛 일렁임")]
    [Tooltip("평소 밝기 흔들림(±비율)")]
    [SerializeField, Range(0f, 0.5f)] private float flickerAmount = 0.07f;
    [Tooltip("불안정할 때 밝기 흔들림(±비율)")]
    [SerializeField, Range(0f, 0.8f)] private float unsteadyFlickerAmount = 0.3f;
    [SerializeField, Range(1f, 30f)] private float flickerSpeed = 9f;
    [Tooltip("불빛 위치 흔들림(m)")]
    [SerializeField, Range(0f, 0.01f)] private float lightJitter = 0.003f;

    [Header("움직임 반응")]
    [Tooltip("속도 1m/s마다 불꽃 끝이 휘는 거리(m)")]
    [SerializeField, Range(0f, 0.05f)] private float leanPerSpeed = 0.012f;
    [SerializeField, Range(0f, 0.05f)] private float maxLean = 0.02f;
    [Tooltip("휜 불꽃이 따라가는 시간(초)")]
    [SerializeField, Range(0.01f, 0.5f)] private float leanSmoothTime = 0.08f;
    [Tooltip("이 속도(m/s)부터 불빛이 약해지기 시작")]
    [SerializeField, Range(0f, 3f)] private float dimSpeedStart = 0.6f;
    [Tooltip("이 속도(m/s)에서 가장 약해짐")]
    [SerializeField, Range(0.1f, 6f)] private float dimSpeedFull = 2.2f;
    [Tooltip("가장 빠를 때 약해지는 정도(0~1)")]
    [SerializeField, Range(0f, 0.9f)] private float dimAmount = 0.45f;
    [Tooltip("약해졌다가 돌아오는 빠르기(1초당)")]
    [SerializeField, Range(0.5f, 20f)] private float dimRecoverRate = 5f;

    [Header("불안정 (남은 산소)")]
    [Tooltip("라이터를 켜 둔 채 남은 시간(초)이 이보다 적으면 불안정해지기 시작")]
    [SerializeField, Min(1f)] private float unsteadyFromSeconds = 20f;
    [Tooltip("이 시간(초)에서 가장 불안정")]
    [SerializeField, Min(0f)] private float unsteadyFullSeconds = 2f;
    [Tooltip("가장 불안정할 때 불꽃 높이 배수")]
    [SerializeField, Range(0.3f, 1f)] private float unsteadyHeight = 0.75f;
    [Tooltip("가장 불안정할 때 1초에 꺼질 듯 깜빡이는 횟수")]
    [SerializeField, Range(0f, 5f)] private float dipsPerSecond = 1.3f;
    [SerializeField, Range(0f, 0.95f)] private float dipDepth = 0.6f;

    [Header("불빛 그림자")]
    [SerializeField] private bool castShadows = true;
    [SerializeField, Range(0f, 1f)] private float shadowStrength = 0.8f;

    [Header("작은 연기")]
    [SerializeField] private bool smoke = true;
    [Tooltip("1초에 나오는 연기 입자 수(평소 / 불안정)")]
    [SerializeField] private Vector2 smokeRate = new Vector2(5f, 12f);
    [SerializeField] private Color smokeColor = new Color(0.22f, 0.19f, 0.17f, 0.1f);

    private LighterController lighter;
    private Light flameLight;
    private Renderer flameRenderer;
    private Transform pivot;
    private OxygenManager oxygen;
    private MaterialPropertyBlock block;
    private ParticleSystem smokeSystem;

    private Vector3 lightBaseLocal;
    private Vector3 pivotBaseLocal;
    private bool basesCaptured;
    private bool wasLit;
    private Vector3 lastPos;
    private Vector3 smoothedVelocity;
    private Vector3 lean;
    private Vector3 leanVelocity;
    private float dim;
    private float dipStart = -10f;
    private float dipLength;
    private float dipStrength;
    private float smokeCarry;
    private float seed;

    private static readonly int LeanId = Shader.PropertyToID("_Lean");
    private static readonly int HeightMulId = Shader.PropertyToID("_HeightMul");
    private static readonly int UnsteadyId = Shader.PropertyToID("_Unsteady");

    /// <summary>지금 불안정 정도(0~1)</summary>
    public float Unsteady { get; private set; }
    /// <summary>지금 밝기에 곱한 값(일렁임·움직임·깜빡임)</summary>
    public float CurrentLightFactor { get; private set; } = 1f;
    /// <summary>지금 불꽃 높이 배수</summary>
    public float CurrentHeightMul { get; private set; } = 1f;
    public Vector3 CurrentLean => lean;
    public float MotionDim => dim;
    public Light FlameLight => flameLight;
    public ParticleSystem Smoke => smokeSystem;
    public bool ShadowsEnabled => flameLight != null && flameLight.shadows != LightShadows.None;

    /// <summary>지금 그래픽 설정이 추가 불빛(라이터 같은 점광원) 그림자를 지원하는지</summary>
    public static bool PipelineSupportsShadows
    {
        get
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return asset != null && asset.supportsAdditionalLightShadows;
        }
    }

    private void Awake()
    {
        lighter = GetComponent<LighterController>();
        block = new MaterialPropertyBlock();
        seed = Random.Range(0f, 100f);
        if (lighter != null)
        {
            flameLight = lighter.FlameLight;
            flameRenderer = lighter.FlameRenderer;
            pivot = lighter.FlamePivot;
        }

        CaptureBases();
        SetupShadows();
        if (smoke && BuriedFx.MaterialsAvailable)
            smokeSystem = CreateSmoke();
    }

    private void Start()
    {
        oxygen = FindFirstObjectByType<OxygenManager>();
    }

    private void OnDisable()
    {
        RestoreBases();
        ApplyBlock(Vector3.zero, 1f, 0f);
    }

    private void CaptureBases()
    {
        if (flameLight != null)
            lightBaseLocal = flameLight.transform.localPosition;
        if (pivot != null)
            pivotBaseLocal = pivot.localPosition;
        basesCaptured = true;
    }

    private void RestoreBases()
    {
        if (!basesCaptured)
            return;
        if (flameLight != null)
            flameLight.transform.localPosition = lightBaseLocal;
        if (pivot != null)
            pivot.localPosition = pivotBaseLocal;
    }

    private void SetupShadows()
    {
        if (flameLight == null)
            return;

        bool on = castShadows && PipelineSupportsShadows;
        if (!on)
        {
            flameLight.shadows = LightShadows.None;
            return;
        }

        var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        flameLight.shadows = asset != null && asset.supportsSoftShadows ? LightShadows.Soft : LightShadows.Hard;
        flameLight.shadowStrength = shadowStrength;
        flameLight.shadowNearPlane = 0.1f; // 라이터를 쥔 손가락처럼 아주 가까운 것은 그림자를 만들지 않음
        UniversalAdditionalLightData data = flameLight.GetUniversalAdditionalLightData();
        if (data != null)
        {
            // 해상도 단계는 그래픽 설정의 기본값(PC: 중간 512)을 씁니다. 편향만 관 크기에 맞춤.
            data.usePipelineSettings = false;
            flameLight.shadowBias = 0.04f;
            flameLight.shadowNormalBias = 0.3f;
        }
    }

    private ParticleSystem CreateSmoke()
    {
        ParticleSystem ps = BuriedFx.CreateParticles("FlameSmoke", transform, BuriedFx.AlphaMaterial, 60);
        ParticleSystem.MainModule main = ps.main;
        main.gravityModifier = 0f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = gradient;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.04f;
        noise.frequency = 2.5f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        return ps;
    }

    // ───────────── 계산(자동 점검도 부름) ─────────────

    /// <summary>시간 t의 밝기 흔들림 배수(깜빡임 제외). 평소 ±flickerAmount, 불안정하면 ±unsteadyFlickerAmount 안.</summary>
    public float FlickerAt(float time, float unsteady)
    {
        float a = (Mathf.PerlinNoise(time * flickerSpeed, seed) - 0.5f) * 2f;
        float b = (Mathf.PerlinNoise(time * flickerSpeed * 2.7f, seed + 7.3f) - 0.5f) * 2f;
        float noise = Mathf.Clamp(a * 0.7f + b * 0.3f, -1f, 1f);
        return 1f + noise * Mathf.Lerp(flickerAmount, unsteadyFlickerAmount, Mathf.Clamp01(unsteady));
    }

    /// <summary>이 속도로 움직일 때 불꽃 끝이 가려는 위치(움직임 반대쪽, 수평만, 최대 maxLean)</summary>
    public Vector3 TargetLean(Vector3 velocity)
    {
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        return Vector3.ClampMagnitude(-horizontal * leanPerSpeed, maxLean);
    }

    /// <summary>이 속도에서 불빛이 약해지는 정도(0~dimAmount)</summary>
    public float TargetDim(float speed)
    {
        float t = Mathf.InverseLerp(dimSpeedStart, dimSpeedFull, speed);
        return t * t * (3f - 2f * t) * dimAmount;
    }

    /// <summary>남은 산소 비율에 따른 불안정 정도(0~1)</summary>
    public float UnsteadyFor(float oxygenFraction)
    {
        if (oxygen == null)
            return 0f;
        float start = oxygen.FractionForLitSeconds(unsteadyFromSeconds);
        float full = oxygen.FractionForLitSeconds(unsteadyFullSeconds);
        float t = Mathf.InverseLerp(start, full, oxygenFraction);
        return t * t * (3f - 2f * t);
    }

    /// <summary>불꽃 높이 배수(일렁임·움직임·불안정)</summary>
    public float HeightFor(float flicker, float motionDim, float unsteady, float dipFactor)
    {
        float h = 1f + (flicker - 1f) * 0.6f;
        h *= 1f - motionDim * 0.5f;
        h *= Mathf.Lerp(1f, unsteadyHeight, Mathf.Clamp01(unsteady));
        h *= Mathf.Lerp(1f, dipFactor, 0.7f);
        return Mathf.Clamp(h, 0.2f, 1.6f);
    }

    // ───────────── 매 프레임 ─────────────

    private void LateUpdate()
    {
        bool lit = lighter != null && lighter.IsLit;
        if (!lit)
        {
            if (wasLit)
            {
                RestoreBases();
                ApplyBlock(Vector3.zero, 1f, 0f);
                lean = leanVelocity = smoothedVelocity = Vector3.zero;
                dim = 0f;
                CurrentLightFactor = 1f;
            }

            wasLit = false;
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        RestoreBases();
        Vector3 pos = lighter.FlamePosition;
        if (!wasLit)
        {
            lastPos = pos; // 켜는 순간에는 움직임으로 보지 않음
            smoothedVelocity = Vector3.zero;
        }

        wasLit = true;

        // 움직임
        Vector3 velocity = (pos - lastPos) / dt;
        lastPos = pos;
        if (velocity.sqrMagnitude > 100f)
            velocity = Vector3.zero; // 순간 이동(다시 잡기 등)은 무시
        smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, 1f - Mathf.Exp(-15f * dt));
        lean = Vector3.SmoothDamp(lean, TargetLean(smoothedVelocity), ref leanVelocity, leanSmoothTime, Mathf.Infinity, dt);
        float targetDim = TargetDim(smoothedVelocity.magnitude);
        dim = targetDim > dim ? Mathf.MoveTowards(dim, targetDim, 20f * dt) : Mathf.MoveTowards(dim, targetDim, dimRecoverRate * dimAmount * dt);

        // 불안정과 깜빡임
        Unsteady = UnsteadyFor(oxygen != null ? oxygen.RemainingFraction : 1f);
        if (Unsteady > 0.05f && Time.time > dipStart + dipLength && Random.value < dipsPerSecond * Unsteady * dt)
        {
            dipStart = Time.time;
            dipLength = Random.Range(0.1f, 0.28f);
            dipStrength = dipDepth * Unsteady * Random.Range(0.6f, 1f);
        }

        float dipFactor = 1f;
        if (Time.time < dipStart + dipLength)
            dipFactor = 1f - dipStrength * Mathf.Sin(Mathf.PI * (Time.time - dipStart) / dipLength);

        float flicker = FlickerAt(Time.time, Unsteady);
        CurrentLightFactor = Mathf.Max(0.05f, flicker * (1f - dim) * dipFactor);
        CurrentHeightMul = HeightFor(flicker, dim, Unsteady, dipFactor);

        if (flameLight != null)
        {
            // LighterController가 이번 프레임에 정한 밝기(연료 반영)에 곱합니다.
            flameLight.intensity *= CurrentLightFactor;
            if (lightJitter > 0f)
            {
                Vector3 pivotWorld = pivot != null ? pivot.position : Vector3.zero;
                float t = Time.time * flickerSpeed * 0.6f;
                var jitter = new Vector3(
                    Mathf.PerlinNoise(t, seed + 1f) - 0.5f,
                    Mathf.PerlinNoise(t, seed + 2f) - 0.5f,
                    Mathf.PerlinNoise(t, seed + 3f) - 0.5f) * (2f * lightJitter * (1f + Unsteady));
                Transform lt = flameLight.transform;
                lt.position += jitter;
                if (pivot != null && pivot.IsChildOf(lt))
                    pivot.position = pivotWorld; // 불빛만 흔들고 보이는 불꽃은 제자리
            }
        }

        ApplyBlock(lean, CurrentHeightMul, Unsteady);
        EmitSmoke(pos, dt);
    }

    private void ApplyBlock(Vector3 leanValue, float heightMul, float unsteady)
    {
        if (flameRenderer == null || block == null)
            return;
        flameRenderer.GetPropertyBlock(block);
        block.SetVector(LeanId, leanValue);
        block.SetFloat(HeightMulId, heightMul);
        block.SetFloat(UnsteadyId, unsteady);
        flameRenderer.SetPropertyBlock(block);
    }

    private void EmitSmoke(Vector3 flamePos, float dt)
    {
        if (smokeSystem == null)
            return;
        float rate = Mathf.Lerp(smokeRate.x, smokeRate.y, Unsteady) * (1f + dim * 2f);
        smokeCarry += rate * dt;
        int count = Mathf.FloorToInt(smokeCarry);
        if (count <= 0)
            return;
        smokeCarry -= count;

        float tip = 0.045f * CurrentHeightMul;
        for (int i = 0; i < count; i++)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = flamePos + Vector3.up * tip + lean + Random.insideUnitSphere * 0.003f,
                velocity = Vector3.up * Random.Range(0.04f, 0.09f) - smoothedVelocity * 0.15f,
                startSize = Random.Range(0.008f, 0.016f),
                startLifetime = Random.Range(1f, 1.6f),
                startColor = smokeColor,
                rotation = Random.Range(0f, 360f),
            };
            smokeSystem.Emit(emit, 1);
        }
    }
}
