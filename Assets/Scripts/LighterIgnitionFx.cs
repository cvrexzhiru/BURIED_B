using UnityEngine;

/// <summary>
/// 라이터 점화 연출(step10). 실행할 때 BuriedFx가 LighterController에 붙입니다(씬 변경 없음).
/// - 부싯돌을 돌릴 때마다(Struck): "칙" 소리 + 불꽃 스파크가 튀었다 떨어짐 + 쥔 손에 약한 진동
/// - 불이 붙으면(Ignited): "훅" 소리, 켜져 있는 동안 불 타는 소리(연료가 줄면 작아짐)
/// - 꺼지면(Extinguished): 불 타는 소리를 짧게 줄여 멈춤
/// 소리 파일을 칸에 넣으면 코드로 만든 소리 대신 그 파일을 씁니다.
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
    [SerializeField, Range(0f, 1f)] private float burnVolume = 0.22f;
    [Tooltip("꺼질 때 불 타는 소리가 줄어드는 시간(초)")]
    [SerializeField, Range(0.02f, 1f)] private float burnFadeOut = 0.15f;

    [Header("스파크")]
    [SerializeField, Range(0, 60)] private int sparksPerStrike = 18;
    [SerializeField] private Vector2 sparkSpeed = new Vector2(0.25f, 1.1f);
    [SerializeField] private Vector2 sparkLifetime = new Vector2(0.18f, 0.45f);
    [SerializeField] private Vector2 sparkSize = new Vector2(0.002f, 0.0045f);
    [SerializeField] private Color sparkColor = new Color(1f, 0.72f, 0.3f, 1f);
    [Tooltip("스파크가 떨어지는 정도(중력 배수)")]
    [SerializeField, Range(0f, 2f)] private float sparkGravity = 0.6f;

    [Header("진동")]
    [SerializeField, Range(0f, 1f)] private float strikeHaptic = 0.2f;

    private LighterController lighter;
    private AudioSource oneShot;
    private AudioSource burn;
    private ParticleSystem sparks;
    private float burnTarget;

    private static AudioClip generatedStrike;
    private static AudioClip generatedIgnite;
    private static AudioClip generatedBurn;

    public ParticleSystem Sparks => sparks;
    public AudioSource BurnSource => burn;
    public bool IsBurning => burn != null && burn.isPlaying;

    private void Awake()
    {
        lighter = GetComponent<LighterController>();
        oneShot = BuriedFx.CreateSource(gameObject, true);
        burn = BuriedFx.CreateSource(gameObject, true);
        burn.loop = true;
        burn.clip = burnLoopClip != null ? burnLoopClip : GeneratedBurn;
        burn.volume = 0f;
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

        burnTarget = 0f;
    }

    private void Update()
    {
        if (burn == null)
            return;

        // 연료(산소)가 줄면 불빛과 함께 소리도 작아집니다.
        burnTarget = lighter != null && lighter.IsLit ? burnVolume * Mathf.Lerp(0.5f, 1f, lighter.LightStrength) : 0f;
        float rate = Mathf.Max(burnVolume, 0.01f) / (burnTarget > burn.volume ? 0.1f : Mathf.Max(0.02f, burnFadeOut));
        burn.volume = Mathf.MoveTowards(burn.volume, burnTarget, rate * Time.deltaTime);
        if (burnTarget <= 0f && burn.volume <= 0.0001f && burn.isPlaying)
            burn.Stop();
    }

    /// <summary>부싯돌 한 번(자동 점검도 부름)</summary>
    public void PlayStrike(int index)
    {
        oneShot.pitch = Random.Range(0.92f, 1.08f) + index * 0.03f;
        oneShot.PlayOneShot(strikeClip != null ? strikeClip : GeneratedStrike, strikeVolume);
        EmitSparks();

        bool? left = lighter != null ? lighter.HeldByLeftHand : null;
        if (left.HasValue)
            BuriedFx.Haptic(left.Value ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand, strikeHaptic, 0.04f);
    }

    private void OnStruck(int index) => PlayStrike(index);

    private void OnIgnited()
    {
        oneShot.pitch = Random.Range(0.95f, 1.05f);
        oneShot.PlayOneShot(igniteClip != null ? igniteClip : GeneratedIgnite, igniteVolume);
        if (!burn.isPlaying)
        {
            burn.volume = 0f;
            burn.time = Random.Range(0f, Mathf.Max(0f, burn.clip.length - 0.1f));
            burn.Play();
        }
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
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1.2f;
            ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;
        }

        Vector3 origin = lighter != null ? lighter.FlamePosition : transform.position;
        Vector3 up = transform.up;
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < sparksPerStrike; i++)
        {
            emit.position = origin + Random.insideUnitSphere * 0.004f;
            emit.velocity = BuriedFx.RandomCone(up, 70f) * Random.Range(sparkSpeed.x, sparkSpeed.y);
            emit.startLifetime = Random.Range(sparkLifetime.x, sparkLifetime.y);
            emit.startSize = Random.Range(sparkSize.x, sparkSize.y);
            emit.startColor = sparkColor;
            sparks.Emit(emit, 1);
        }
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
