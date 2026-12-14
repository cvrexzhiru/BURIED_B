using UnityEngine;

/// <summary>
/// 분위기 소리(step10): 숨소리와 심장 소리. 실행할 때 BuriedFx가 GameFlowManager 오브젝트에 붙입니다(씬 변경 없음).
/// - 플레이 중(Playing)에만 납니다. 타이틀·깨어나는 중·실패·탈출에서는 짧게 줄어들어 멈춥니다.
/// - 숨소리: 산소가 줄수록 빨라지고(약 4.2초 → 1.7초에 한 번) 커집니다.
/// - 심장 소리: 산소가 30% 아래로 떨어지면 시작해 점점 빨라지고(72 → 128회/분) 커집니다.
/// 위치 없는(2D) 소리이며 설정 음량을 따릅니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class AmbientSoundscape : MonoBehaviour
{
    [Header("숨소리 (비워 두면 코드로 만든 소리)")]
    [SerializeField] private bool breathing = true;
    [SerializeField] private AudioClip inhaleClip;
    [SerializeField] private AudioClip exhaleClip;
    [SerializeField] private Vector2 breathPeriod = new Vector2(4.2f, 1.7f);   // 산소 가득 → 바닥
    [SerializeField] private Vector2 breathVolume = new Vector2(0.06f, 0.3f);

    [Header("심장 소리")]
    [SerializeField] private bool heartbeat = true;
    [SerializeField] private AudioClip heartbeatClip;
    [Tooltip("산소가 이 비율 아래로 떨어지면 심장 소리를 냅니다.")]
    [SerializeField, Range(0.05f, 1f)] private float heartbeatBelow = 0.3f;
    [SerializeField] private Vector2 heartbeatBpm = new Vector2(72f, 128f);
    [SerializeField] private Vector2 heartbeatVolume = new Vector2(0.12f, 0.5f);

    [Header("시작·끝")]
    [Tooltip("플레이가 아닐 때 소리가 줄어드는 시간(초)")]
    [SerializeField, Range(0.1f, 3f)] private float fadeTime = 0.8f;

    private GameFlowManager flow;
    private OxygenManager oxygen;
    private AudioSource breathSource;
    private AudioSource heartSource;
    private float master;            // 0~1, 플레이 중이면 1로 올라감
    private float nextBreath;
    private bool nextIsInhale = true;
    private float nextBeat;

    private static AudioClip generatedInhale;
    private static AudioClip generatedExhale;
    private static AudioClip generatedHeart;

    public bool IsActive => master > 0.01f;

    private void Awake()
    {
        flow = GetComponent<GameFlowManager>();
        breathSource = BuriedFx.CreateSource(gameObject, false);
        heartSource = BuriedFx.CreateSource(gameObject, false);
    }

    private void Start()
    {
        oxygen = FindFirstObjectByType<OxygenManager>();
        if (oxygen == null)
            Debug.LogWarning("[분위기 소리] OxygenManager를 찾지 못해 산소를 가득으로 보고 소리를 냅니다.", this);
    }

    private void Update()
    {
        bool playing = flow == null || flow.State == GameFlowManager.GameState.Playing;
        master = Mathf.MoveTowards(master, playing ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, fadeTime));
        breathSource.volume = master;
        heartSource.volume = master;
        if (master <= 0f)
        {
            nextBreath = Time.time + 0.5f;
            nextBeat = Time.time + 0.5f;
            return;
        }

        float o = oxygen != null ? oxygen.RemainingFraction : 1f;

        if (breathing && Time.time >= nextBreath)
        {
            float period = BreathPeriod(o);
            AudioClip clip = nextIsInhale
                ? (inhaleClip != null ? inhaleClip : GeneratedInhale)
                : (exhaleClip != null ? exhaleClip : GeneratedExhale);
            breathSource.pitch = Random.Range(0.96f, 1.04f);
            breathSource.PlayOneShot(clip, BreathVolume(o));
            nextBreath = Time.time + period * (nextIsInhale ? 0.45f : 0.55f);
            nextIsInhale = !nextIsInhale;
        }

        float bpm = HeartbeatBpm(o);
        if (heartbeat && bpm > 0f && Time.time >= nextBeat)
        {
            heartSource.PlayOneShot(heartbeatClip != null ? heartbeatClip : GeneratedHeart, HeartbeatVolume(o));
            nextBeat = Time.time + 60f / bpm;
        }
        else if (bpm <= 0f)
        {
            nextBeat = Time.time;
        }
    }

    // 산소 비율(0~1)에 따른 값. 자동 점검도 씁니다.
    public float BreathPeriod(float oxygenFraction) => Mathf.Lerp(breathPeriod.y, breathPeriod.x, Mathf.Clamp01(oxygenFraction));
    public float BreathVolume(float oxygenFraction) => Mathf.Lerp(breathVolume.y, breathVolume.x, Mathf.Clamp01(oxygenFraction));

    /// <summary>분당 박동 수. 심장 소리를 내지 않을 산소면 0</summary>
    public float HeartbeatBpm(float oxygenFraction)
    {
        if (!heartbeat || oxygenFraction >= heartbeatBelow)
            return 0f;
        float t = 1f - Mathf.Clamp01(oxygenFraction / heartbeatBelow);
        return Mathf.Lerp(heartbeatBpm.x, heartbeatBpm.y, t);
    }

    public float HeartbeatVolume(float oxygenFraction)
    {
        float t = 1f - Mathf.Clamp01(oxygenFraction / Mathf.Max(0.01f, heartbeatBelow));
        return Mathf.Lerp(heartbeatVolume.x, heartbeatVolume.y, t);
    }

    public static AudioClip GeneratedInhale => generatedInhale != null ? generatedInhale : (generatedInhale = MakeBreath("Breath_In_Generated", 0.9f, 1300f, 260f, true, 11));
    public static AudioClip GeneratedExhale => generatedExhale != null ? generatedExhale : (generatedExhale = MakeBreath("Breath_Out_Generated", 1.1f, 850f, 200f, false, 12));
    public static AudioClip GeneratedHeart => generatedHeart != null ? generatedHeart : (generatedHeart = MakeHeart());

    /// <summary>숨: 대역 잡음(고역-저역)에 들숨은 앞이 약하고 뒤가 센, 날숨은 앞이 센 모양</summary>
    private static AudioClip MakeBreath(string name, float seconds, float highCut, float lowCut, bool inhale, uint seed)
    {
        int n = BuriedFx.Samples(seconds);
        var data = new float[n];
        var noise = new BuriedFx.Noise(seed);
        float lpHigh = 0f, lpLow = 0f;
        float aHigh = BuriedFx.LowPassAlpha(highCut);
        float aLow = BuriedFx.LowPassAlpha(lowCut);
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float x = noise.Next();
            lpHigh += aHigh * (x - lpHigh);
            lpLow += aLow * (x - lpLow);
            float band = lpHigh - lpLow;
            float env = inhale
                ? Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)) * Mathf.Lerp(0.6f, 1f, u)
                : Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)) * Mathf.Lerp(1f, 0.5f, u);
            data[i] = band * env;
        }

        return BuriedFx.MakeClip(name, data, true, 0.8f);
    }

    /// <summary>심장: 낮은 "쿵(lub)" 뒤에 조금 약한 "쿵(dub)"</summary>
    private static AudioClip MakeHeart()
    {
        int n = BuriedFx.Samples(0.6f);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)BuriedFx.SampleRate;
            data[i] = Thump(t, 0f, 58f, 1f) + Thump(t, 0.24f, 72f, 0.7f);
        }

        return BuriedFx.MakeClip("Heartbeat_Generated", data, true, 0.9f);
    }

    private static float Thump(float t, float start, float freq, float amp)
    {
        float s = t - start;
        if (s < 0f)
            return 0f;
        float pitch = freq * (1f + 0.6f * Mathf.Exp(-s * 40f)); // 처음에 살짝 높다가 내려감
        float env = Mathf.Clamp01(s / 0.005f) * Mathf.Exp(-s * 22f);
        return amp * Mathf.Sin(2f * Mathf.PI * pitch * s) * env;
    }
}
