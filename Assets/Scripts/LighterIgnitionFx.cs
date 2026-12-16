using UnityEngine;

/// <summary>
/// 라이터 점화 연출(step10). 실행할 때 BuriedFx가 LighterController에 붙입니다(씬 변경 없음).
/// - 부싯돌을 돌릴 때마다(Struck): "칙" 소리 + 불꽃 스파크가 튀었다 떨어짐 + 쥔 손에 약한 진동
/// - 불이 붙으면(Ignited): "훅" 소리, 켜져 있는 동안 불 타는 소리(연료가 줄면 작아짐)
/// - 꺼지면(Extinguished): 불 타는 소리를 짧게 줄여 멈춤
/// 소리 고르는 순서: 칸에 넣은 파일 → Resources/BuriedSfx/Cut 조각(점화 소리·불 타는 소리 원본에서 자름) → 코드로 만든 소리.
/// 불 타는 소리는 두 가지를 섞습니다: 평소엔 고르게 타는 불(fire_loop_strong), 남은 산소가 20초 아래로 줄면
/// 점점 약하게 일렁이는 불(fire_loop_weak)로 넘어갑니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class LighterIgnitionFx : MonoBehaviour
{
    [Header("소리 (비워 두면 코드로 만든 소리)")]
    [SerializeField] private AudioClip strikeClip;
    [SerializeField] private AudioClip igniteClip;
    [SerializeField] private AudioClip burnLoopClip;
    [SerializeField, Range(0f, 1f)] private float strikeVolume = 0.7f;
    [SerializeField, Range(0f, 1f)] private float igniteVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float burnVolume = 0.11f;
    [Header("소리 파일 조각 (Resources/BuriedSfx/Cut)")]
    [SerializeField] private bool useCutSounds = true;
    [Tooltip("파일 조각을 쓸 때 칙(딸깍) 크기")]
    [SerializeField, Range(0f, 1f)] private float cutStrikeVolume = 0.75f;
    [Tooltip("파일 조각을 쓸 때 불 타는 소리 크기(step13에서 0.3 → 0.15로 절반)")]
    [SerializeField, Range(0f, 1f)] private float cutBurnVolume = 0.15f;
    [Tooltip("남은 산소가 이 시간(초)보다 적으면 약하게 일렁이는 불 소리로 넘어갑니다.")]
    [SerializeField, Min(1f)] private float weakFlameBelowSeconds = 20f;
    [Tooltip("불이 붙을 때 불 타는 소리가 커지는 시간(초)")]
    [SerializeField, Range(0.02f, 1f)] private float burnFadeIn = 0.12f;
    [Tooltip("꺼질 때 불 타는 소리가 줄어드는 시간(초)")]
    [SerializeField, Range(0.02f, 1f)] private float burnFadeOut = 0.15f;

    [Header("스파크 (칙 할 때 확 튀었다 바로 사라짐)")]
    [SerializeField, Range(0, 40)] private int sparksPerStrike = 9;
    [SerializeField] private Vector2 sparkSpeed = new Vector2(0.7f, 1.8f);
    [Tooltip("스파크가 보이는 시간(초). 짧을수록 '확' 하고 사라짐")]
    [SerializeField] private Vector2 sparkLifetime = new Vector2(0.03f, 0.09f);
    [SerializeField] private Vector2 sparkSize = new Vector2(0.0012f, 0.0026f);
    [SerializeField] private Color sparkColor = new Color(1f, 0.78f, 0.4f, 1f);
    [Tooltip("스파크가 떨어지는 정도(중력 배수)")]
    [SerializeField, Range(0f, 2f)] private float sparkGravity = 0.15f;
    [Tooltip("부싯돌 자리에서 순간적으로 번쩍이는 빛(0이면 끔)")]
    [SerializeField, Range(0f, 4f)] private float flashIntensity = 1.4f;
    [SerializeField, Range(0.02f, 0.2f)] private float flashDuration = 0.05f;
    [SerializeField, Range(0.05f, 1f)] private float flashRange = 0.35f;

    [Header("진동")]
    [SerializeField, Range(0f, 1f)] private float strikeHaptic = 0.2f;

    private LighterController lighter;
    private AudioSource oneShot;
    private AudioSource burn;
    private AudioSource burnWeak;
    private AudioClip[] cutStrikes = System.Array.Empty<AudioClip>();
    private bool cutBurn;
    private OxygenManager oxygen;
    private ParticleSystem sparks;
    private Light flash;
    private float flashUntil;
    private float burnTarget;

    private static AudioClip generatedStrike;
    private static AudioClip generatedIgnite;
    private static AudioClip generatedBurn;

    public ParticleSystem Sparks => sparks;
    public AudioSource BurnSource => burn;
    public AudioSource WeakBurnSource => burnWeak;
    public bool IsBurning => (burn != null && burn.isPlaying) || (burnWeak != null && burnWeak.isPlaying);
    /// <summary>파일 조각으로 낸 칙 소리 수(0이면 코드로 만든 소리)</summary>
    public int CutStrikeCount => cutStrikes.Length;
    /// <summary>불 타는 소리에 파일 조각(강·약 두 가지)을 쓰는지</summary>
    public bool UsesCutBurn => cutBurn;
    /// <summary>파일 조각 불 소리의 최대 크기(자동 점검용)</summary>
    public float CutBurnVolume => cutBurnVolume;

    /// <summary>남은 산소 비율에 따른 약한 불 소리의 비중(0 = 고르게 타는 불, 1 = 약하게 일렁이는 불). 자동 점검도 씁니다.</summary>
    public float WeakFlameWeight(float oxygenFraction)
    {
        if (oxygen == null)
            return 0f;
        // 라이터를 켜 둔 채로 남은 시간 기준(실제로 느끼는 시간)
        float start = oxygen.FractionForLitSeconds(weakFlameBelowSeconds);
        float full = oxygen.FractionForLitSeconds(2f);
        float t = Mathf.InverseLerp(start, full, oxygenFraction);
        return t * t * (3f - 2f * t);
    }

    private void Awake()
    {
        lighter = GetComponent<LighterController>();
        oneShot = BuriedFx.CreateSource(gameObject, true);
        burn = BuriedFx.CreateSource(gameObject, true);
        burn.loop = true;
        burn.volume = 0f;

        AudioClip strong = useCutSounds ? BuriedSfx.Get("fire_loop_strong") : null;
        AudioClip weak = useCutSounds ? BuriedSfx.Get("fire_loop_weak") : null;
        cutBurn = burnLoopClip == null && strong != null && weak != null;
        burn.clip = burnLoopClip != null ? burnLoopClip : (cutBurn ? strong : GeneratedBurn);
        if (cutBurn)
        {
            burnWeak = BuriedFx.CreateSource(gameObject, true);
            burnWeak.loop = true;
            burnWeak.volume = 0f;
            burnWeak.clip = weak;
        }

        if (useCutSounds && strikeClip == null)
            cutStrikes = BuriedSfx.Group("lighter_strike");
    }

    private void Start()
    {
        oxygen = FindFirstObjectByType<OxygenManager>();
    }

    private void OnEnable()
    {
        if (lighter == null)
            lighter = GetComponent<LighterController>();
        if (lighter == null)
            return;
        lighter.Struck += OnStruck;
        lighter.Ignited += OnIgnited;
        lighter.Extinguished += OnExtinguished;
    }

    private void OnDisable()
    {
        if (lighter != null)
        {
            lighter.Struck -= OnStruck;
            lighter.Ignited -= OnIgnited;
            lighter.Extinguished -= OnExtinguished;
        }

        if (burn != null)
        {
            burn.Stop();
            burn.volume = 0f;
        }

        if (burnWeak != null)
        {
            burnWeak.Stop();
            burnWeak.volume = 0f;
        }

        burnTarget = 0f;
    }

    private void Update()
    {
        if (burn == null)
            return;

        bool lit = lighter != null && lighter.IsLit;
        if (cutBurn)
        {
            // 파일 조각: 고르게 타는 불 ↔ 약하게 일렁이는 불을 남은 산소에 따라 섞습니다(약한 불 조각은 원래 더 작게 잘라 둠).
            float weakWeight = WeakFlameWeight(oxygen != null ? oxygen.RemainingFraction : 1f);
            float total = lit ? cutBurnVolume : 0f;
            burnTarget = total;
            FadeTo(burn, total * Mathf.Sqrt(1f - weakWeight), cutBurnVolume);
            FadeTo(burnWeak, total * Mathf.Sqrt(weakWeight), cutBurnVolume);
        }
        else
        {
            // 코드로 만든 소리: 연료(산소)가 줄면 불빛과 함께 소리도 작아집니다.
            burnTarget = lit ? burnVolume * Mathf.Lerp(0.5f, 1f, lighter.LightStrength) : 0f;
            FadeTo(burn, burnTarget, burnVolume);
        }

        if (flash != null && flash.enabled)
        {
            float left = flashUntil - Time.time;
            if (left <= 0f)
                flash.enabled = false;
            else
                flash.intensity = flashIntensity * Mathf.Clamp01(left / flashDuration);
        }
    }

    private void FadeTo(AudioSource source, float target, float fullVolume)
    {
        if (source == null)
            return;
        float time = target > source.volume ? burnFadeIn : burnFadeOut;
        float rate = Mathf.Max(fullVolume, 0.01f) / Mathf.Max(0.02f, time);
        source.volume = Mathf.MoveTowards(source.volume, target, rate * Time.deltaTime);
        if (target <= 0f && source.volume <= 0.0001f && source.isPlaying)
            source.Stop();
    }

    /// <summary>부싯돌 한 번(자동 점검도 부름)</summary>
    public void PlayStrike(int index)
    {
        if (cutStrikes.Length > 0)
        {
            // 점화 소리.mp3의 딸깍 두 번을 순서대로(첫 번째, 두 번째) 냅니다.
            oneShot.pitch = Random.Range(0.97f, 1.03f);
            oneShot.PlayOneShot(cutStrikes[Mathf.Clamp(index, 0, cutStrikes.Length - 1)], cutStrikeVolume);
        }
        else
        {
            oneShot.pitch = Random.Range(0.92f, 1.08f) + index * 0.03f;
            oneShot.PlayOneShot(strikeClip != null ? strikeClip : GeneratedStrike, strikeVolume);
        }

        EmitSparks();
        Flash();

        bool? left = lighter != null ? lighter.HeldByLeftHand : null;
        if (left.HasValue)
            BuriedFx.Haptic(left.Value ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand, strikeHaptic, 0.04f);
    }

    private void OnStruck(int index) => PlayStrike(index);

    private void OnIgnited()
    {
        // 파일 조각을 쓸 때는 따로 "훅" 소리를 내지 않고 불 타는 소리가 짧게 커지며 시작합니다(두 번째 딸깍이 점화 소리).
        if (igniteClip != null || !cutBurn)
        {
            oneShot.pitch = Random.Range(0.95f, 1.05f);
            oneShot.PlayOneShot(igniteClip != null ? igniteClip : GeneratedIgnite, igniteVolume);
        }

        StartLoop(burn);
        StartLoop(burnWeak);
    }

    private static void StartLoop(AudioSource source)
    {
        if (source == null || source.clip == null || source.isPlaying)
            return;
        source.volume = 0f;
        source.time = Random.Range(0f, Mathf.Max(0f, source.clip.length - 0.1f));
        source.Play();
    }

    private void OnExtinguished()
    {
        burnTarget = 0f; // Update가 burnFadeOut 동안 줄여 멈춤
    }

    private void EmitSparks()
    {
        if (sparksPerStrike <= 0)
            return;
        if (sparks == null)
        {
            sparks = BuriedFx.CreateParticles("LighterSparks", transform, BuriedFx.AdditiveMaterial, 120);
            ParticleSystem.MainModule main = sparks.main;
            main.gravityModifier = sparkGravity;
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; // 짧은 줄처럼 보이게
            renderer.velocityScale = 0.018f; // 아주 짧은 줄
            renderer.lengthScale = 1f;
            ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;
        }

        Vector3 origin = lighter != null ? lighter.FlamePosition : transform.position;
        Vector3 up = transform.up;
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < sparksPerStrike; i++)
        {
            emit.position = origin + Random.insideUnitSphere * 0.004f;
            emit.velocity = BuriedFx.RandomCone(up, 55f) * Random.Range(sparkSpeed.x, sparkSpeed.y);
            emit.startLifetime = Random.Range(sparkLifetime.x, sparkLifetime.y);
            emit.startSize = Random.Range(sparkSize.x, sparkSize.y);
            emit.startColor = sparkColor;
            sparks.Emit(emit, 1);
        }
    }

    /// <summary>부싯돌 자리에서 짧게 번쩍임(점광원 하나를 잠깐 켬)</summary>
    private void Flash()
    {
        if (flashIntensity <= 0f)
            return;
        if (flash == null)
        {
            var go = new GameObject("StrikeFlash");
            go.transform.SetParent(transform, false);
            flash = go.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.7f, 0.35f);
            flash.shadows = LightShadows.None;
            flash.renderMode = LightRenderMode.ForceVertex; // Quest: 픽셀 조명 수를 늘리지 않음
            flash.enabled = false;
        }

        flash.transform.position = lighter != null ? lighter.FlamePosition : transform.position;
        flash.range = flashRange;
        flash.intensity = flashIntensity;
        flashUntil = Time.time + flashDuration;
        flash.enabled = true;
    }

    // ───────────── 코드로 만든 소리 ─────────────

    public static AudioClip GeneratedStrike => generatedStrike != null ? generatedStrike : (generatedStrike = MakeStrike());
    public static AudioClip GeneratedIgnite => generatedIgnite != null ? generatedIgnite : (generatedIgnite = MakeIgnite());
    public static AudioClip GeneratedBurn => generatedBurn != null ? generatedBurn : (generatedBurn = MakeBurnLoop());

    /// <summary>"칙": 부싯돌 휠이 긁히는 짧고 거친 고음 잡음 + 딸깍</summary>
    private static AudioClip MakeStrike()
    {
        int n = BuriedFx.Samples(0.14f);
        var data = new float[n];
        var noise = new BuriedFx.Noise(1234);
        float hpPrev = 0f, hpOut = 0f;
        float hpA = 1f - BuriedFx.LowPassAlpha(1800f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)BuriedFx.SampleRate;
            float x = noise.Next();
            // 고역 통과(쉭 소리)
            hpOut = hpA * (hpOut + x - hpPrev);
            hpPrev = x;
            // 휠이 긁히는 떨림(약 180Hz 오돌토돌)
            float grit = 0.6f + 0.4f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 180f * t)) * (noise.Next() > 0.2f ? 1f : 0.3f);
            float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 28f);
            float click = t < 0.006f ? Mathf.Sin(2f * Mathf.PI * 3200f * t) * (1f - t / 0.006f) : 0f;
            data[i] = hpOut * grit * env + click * 0.6f;
        }

        return BuriedFx.MakeClip("Lighter_Strike_Generated", data);
    }

    /// <summary>"훅": 불이 붙는 낮은 바람 소리</summary>
    private static AudioClip MakeIgnite()
    {
        int n = BuriedFx.Samples(0.35f);
        var data = new float[n];
        var noise = new BuriedFx.Noise(777);
        float lp = 0f;
        float a = BuriedFx.LowPassAlpha(700f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)BuriedFx.SampleRate;
            lp += a * (noise.Next() - lp);
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 9f);
            data[i] = lp * env;
        }

        return BuriedFx.MakeClip("Lighter_Ignite_Generated", data, true, 0.8f);
    }

    /// <summary>불 타는 소리(2초 반복): 낮은 잡음이 살짝 일렁이고 가끔 탁탁 튐. 앞뒤를 겹쳐 이음매 없이 반복</summary>
    private static AudioClip MakeBurnLoop()
    {
        const float seconds = 2f;
        const float overlap = 0.25f;
        int n = BuriedFx.Samples(seconds);
        int extra = BuriedFx.Samples(overlap);
        var raw = new float[n + extra];
        var noise = new BuriedFx.Noise(4242);
        float lp1 = 0f, lp2 = 0f;
        float a1 = BuriedFx.LowPassAlpha(900f);
        float a2 = BuriedFx.LowPassAlpha(240f);
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)BuriedFx.SampleRate;
            float x = noise.Next();
            lp1 += a1 * (x - lp1);
            lp2 += a2 * (x - lp2);
            float flicker = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 3.1f * t) * Mathf.Sin(2f * Mathf.PI * 0.7f * t + 1f);
            float crackle = noise.Next() > 0.9993f ? 1.5f : 0f; // 드문 탁 소리
            raw[i] = (lp1 * 0.6f + lp2 * 1.2f) * flicker + crackle * 0.3f;
        }

        // 끝부분 overlap을 앞부분에 섞어 이음매를 없앰
        var data = new float[n];
        for (int i = 0; i < n; i++)
            data[i] = raw[i];
        for (int i = 0; i < extra; i++)
        {
            float w = i / (float)extra;
            data[i] = raw[n + i] * (1f - w) + raw[i] * w;
        }

        return BuriedFx.MakeClip("Lighter_BurnLoop_Generated", data, true, 0.7f);
    }
}
