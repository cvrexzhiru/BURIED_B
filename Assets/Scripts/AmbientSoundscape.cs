using System.Collections;
using UnityEngine;

/// <summary>
/// 분위기 소리(step10): 숨소리와 심장 소리. 실행할 때 BuriedFx가 GameFlowManager 오브젝트에 붙입니다(씬 변경 없음).
/// - 플레이 중(Playing)에만 납니다. 타이틀·깨어나는 중·실패·탈출에서는 짧게 줄어들어 멈춥니다.
/// - 숨소리(3차, 파일 조각): 숨소리.mp3를 상황별로 잘라 둔 조각(Resources/BuriedSfx/Cut/breath_*)을 상황에 맞게 냅니다.
///     (남은 시간은 라이터를 켜 둔 채 기준) 깨어날 때 groan(낮게 가라앉는 숨) 몇 번 → 플레이 중 calm(조용함, 남은 60초 넘음) → tense(긴장, 60~20초)
///     → gasp(헐떡임, 20초 아래). 망치로 관을 치면 몇 초 effort(힘쓴 뒤 헐떡임). 탈출하면 조용히(모든 소리 끔, relief는 옵션),
///     실패(산소 고갈)하면 마지막 gasp 한 번. 조각은 원래 순서대로(들숨·날숨 차례) 이어 내고 날숨 뒤에 쉼을 둡니다.
///   조각이 없으면 예전처럼 코드로 만든 숨소리: 산소가 줄수록 빨라지고(약 4.2초 → 1.7초에 한 번) 커집니다.
/// - 심장 소리: 남은 시간 20초(산소 결핍 증상과 같은 때)부터 시작해 점점 빨라지고(72 → 128회/분) 커집니다.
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

    [Header("숨소리 파일 조각 (3차)")]
    [SerializeField] private bool useCutBreaths = true;
    [Tooltip("숨소리 전체 크기 배수")]
    [SerializeField, Range(0f, 2f)] private float cutBreathVolume = 1f;
    [Tooltip("남은 시간(초)이 이보다 적으면 긴장한 숨(tense)")]
    [SerializeField, Min(1f)] private float tenseBelowSeconds = 60f;
    [Tooltip("남은 시간(초)이 이보다 적으면 헐떡이는 숨(gasp). 산소 결핍 증상과 같은 때")]
    [SerializeField, Min(1f)] private float gaspBelowSeconds = 20f;
    [Tooltip("망치로 관을 친 뒤 힘쓴 숨(effort)을 내는 시간(초)")]
    [SerializeField, Range(0.5f, 8f)] private float effortSeconds = 3f;
    [SerializeField] private MoodSetting calm = new MoodSetting(0.30f, new Vector2(0.9f, 1.6f));
    [SerializeField] private MoodSetting tense = new MoodSetting(0.36f, new Vector2(0.35f, 0.8f));
    [SerializeField] private MoodSetting effort = new MoodSetting(0.38f, new Vector2(0f, 0.12f));
    [SerializeField] private MoodSetting gasp = new MoodSetting(0.42f, new Vector2(0f, 0.25f));
    [SerializeField] private MoodSetting groan = new MoodSetting(0.34f, new Vector2(0.3f, 0.6f));
    [SerializeField] private MoodSetting relief = new MoodSetting(0.28f, new Vector2(0.8f, 1.4f));
    [Tooltip("깨어날 때 낼 신음 섞인 숨 조각 수")]
    [SerializeField, Range(0, 9)] private int wakeGroans = 3;
    [Tooltip("켜면 탈출한 뒤 잦아드는 숨을 냅니다. 기본은 끔(탈출하면 모든 소리를 끔).")]
    [SerializeField] private bool playReliefOnEscape = false;
    [Tooltip("탈출한 뒤 잦아드는 숨을 내는 시간(초)")]
    [SerializeField, Range(0f, 15f)] private float reliefSeconds = 6f;

    [System.Serializable]
    public struct MoodSetting
    {
        [Range(0f, 1f)] public float volume;
        [Tooltip("날숨 뒤 쉬는 시간(초) 범위")]
        public Vector2 pause;

        public MoodSetting(float volume, Vector2 pause)
        {
            this.volume = volume;
            this.pause = pause;
        }
    }

    public enum BreathMood { Calm, Tense, Effort, Gasp, Groan, Relief }

    [Header("심장 소리")]
    [SerializeField] private bool heartbeat = true;
    [SerializeField] private AudioClip heartbeatClip;
    [Tooltip("산소가 이 비율 아래로 떨어지면 심장 소리를 냅니다(heartbeatBySeconds가 꺼져 있을 때).")]
    [SerializeField, Range(0.05f, 1f)] private float heartbeatBelow = 0.3f;
    [Tooltip("켜면 '남은 시간 heartbeatBelowSeconds초'부터 심장 소리(산소 결핍 증상과 같은 때)")]
    [SerializeField] private bool heartbeatBySeconds = true;
    [SerializeField, Min(1f)] private float heartbeatBelowSeconds = 20f;
    [SerializeField] private Vector2 heartbeatBpm = new Vector2(72f, 128f);
    [SerializeField] private Vector2 heartbeatVolume = new Vector2(0.12f, 0.5f);

    [Header("시작·끝")]
    [Tooltip("플레이가 아닐 때 소리가 줄어드는 시간(초)")]
    [SerializeField, Range(0.1f, 3f)] private float fadeTime = 0.8f;

    private GameFlowManager flow;
    private OxygenManager oxygen;
    private AudioSource breathSource;
    private AudioSource eventSource;   // 깨어남·탈출·실패 때의 숨(플레이 중 페이드와 상관없이)
    private BreakableCoffin coffin;
    private readonly AudioClip[][] moodClips = new AudioClip[6][];
    private bool hasCutBreaths;
    private BreathMood currentMood = BreathMood.Calm;
    private int moodIndex;
    private float effortUntil = float.NegativeInfinity;
    private Coroutine eventRoutine;
    private AudioSource heartSource;
    private float master;            // 0~1, 플레이 중이면 1로 올라감
    private float nextBreath;
    private bool nextIsInhale = true;
    private float nextBeat;

    private static AudioClip generatedInhale;
    private static AudioClip generatedExhale;
    private static AudioClip generatedHeart;

    public bool IsActive => master > 0.01f;
    /// <summary>숨소리 파일 조각을 쓰는지(자동 점검용)</summary>
    public bool UsesCutBreaths => hasCutBreaths;
    public BreathMood CurrentMood => currentMood;
    public int MoodClipCount(BreathMood mood) => moodClips[(int)mood]?.Length ?? 0;

    private void Awake()
    {
        flow = GetComponent<GameFlowManager>();
        breathSource = BuriedFx.CreateSource(gameObject, false);
        heartSource = BuriedFx.CreateSource(gameObject, false);
        eventSource = BuriedFx.CreateSource(gameObject, false);

        string[] kinds = { "breath_calm", "breath_tense", "breath_effort", "breath_gasp", "breath_groan", "breath_relief" };
        hasCutBreaths = useCutBreaths && inhaleClip == null && exhaleClip == null;
        for (int i = 0; i < kinds.Length; i++)
        {
            moodClips[i] = useCutBreaths ? BuriedSfx.Group(kinds[i]) : System.Array.Empty<AudioClip>();
            if (moodClips[i].Length == 0)
                hasCutBreaths = false; // 하나라도 없으면 예전 소리(섞여 어색해지지 않게)
        }
    }

    private void OnEnable()
    {
        if (flow != null)
            flow.StateChanged += OnStateChanged;
    }

    private void OnDisable()
    {
        if (flow != null)
            flow.StateChanged -= OnStateChanged;
        if (coffin != null)
            coffin.HitAtPoint -= OnCoffinHit;
    }

    private void Start()
    {
        oxygen = FindFirstObjectByType<OxygenManager>();
        if (oxygen == null)
            Debug.LogWarning("[분위기 소리] OxygenManager를 찾지 못해 산소를 가득으로 보고 소리를 냅니다.", this);
        coffin = FindFirstObjectByType<BreakableCoffin>();
        if (coffin != null)
            coffin.HitAtPoint += OnCoffinHit;
        Debug.Log(hasCutBreaths
            ? $"[분위기 소리] 숨소리 파일 조각 사용: calm {MoodClipCount(BreathMood.Calm)}, tense {MoodClipCount(BreathMood.Tense)}, effort {MoodClipCount(BreathMood.Effort)}, gasp {MoodClipCount(BreathMood.Gasp)}, groan {MoodClipCount(BreathMood.Groan)}, relief {MoodClipCount(BreathMood.Relief)}"
            : "[분위기 소리] 숨소리 파일 조각이 없어 코드로 만든 숨소리를 씁니다.", this);
    }

    private void OnCoffinHit(Vector3 point, int hitCount)
    {
        if (flow != null && flow.State != GameFlowManager.GameState.Playing)
            return;
        bool wasEffort = Time.time < effortUntil;
        effortUntil = Time.time + effortSeconds;
        if (!wasEffort)
            nextBreath = Mathf.Min(nextBreath, Time.time + 0.15f); // 친 직후 바로 헐떡이기 시작
    }

    private void OnStateChanged(GameFlowManager.GameState state)
    {
        if (!hasCutBreaths)
            return;
        if (eventRoutine != null)
        {
            StopCoroutine(eventRoutine);
            eventRoutine = null;
        }

        switch (state)
        {
            case GameFlowManager.GameState.WakingUp:
                eventRoutine = StartCoroutine(PlaySequence(BreathMood.Groan, wakeGroans, 0f, 0.6f));
                break;
            case GameFlowManager.GameState.Escaped:
                // 탈출하면 모든 소리를 끄므로(GameFlowManager) 잦아드는 숨은 내지 않습니다(relief 조각은 남겨 둠).
                if (playReliefOnEscape)
                    eventRoutine = StartCoroutine(PlaySequence(BreathMood.Relief, 99, reliefSeconds, 0.8f));
                break;
            case GameFlowManager.GameState.Failed:
                eventRoutine = StartCoroutine(PlaySequence(BreathMood.Gasp, 1, 0f, 0f, longest: true));
                break;
        }
    }

    /// <summary>깨어남·탈출·실패 때 숨을 순서대로 냅니다(count개 또는 seconds초까지).</summary>
    private IEnumerator PlaySequence(BreathMood mood, int count, float seconds, float startDelay, bool longest = false)
    {
        AudioClip[] clips = moodClips[(int)mood];
        MoodSetting setting = Setting(mood);
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);
        float end = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
        for (int i = 0; i < count && Time.time < end; i++)
        {
            AudioClip clip = longest ? Longest(clips) : clips[i % clips.Length];
            float fade = seconds > 0f ? Mathf.Clamp01((end - Time.time) / 2f) : 1f; // 탈출 숨은 끝 2초 동안 잦아듦
            eventSource.pitch = Random.Range(0.97f, 1.03f);
            eventSource.PlayOneShot(clip, setting.volume * cutBreathVolume * fade);
            float wait = clip.length / eventSource.pitch;
            if (i % 2 == 1)
                wait += Random.Range(setting.pause.x, setting.pause.y);
            yield return new WaitForSeconds(wait);
        }

        eventRoutine = null;
    }

    private static AudioClip Longest(AudioClip[] clips)
    {
        AudioClip best = clips[0];
        foreach (AudioClip c in clips)
        {
            if (c.length > best.length)
                best = c;
        }

        return best;
    }

    private MoodSetting Setting(BreathMood mood)
    {
        switch (mood)
        {
            case BreathMood.Tense: return tense;
            case BreathMood.Effort: return effort;
            case BreathMood.Gasp: return gasp;
            case BreathMood.Groan: return groan;
            case BreathMood.Relief: return relief;
            default: return calm;
        }
    }

    /// <summary>플레이 중 숨의 종류: 친 직후면 effort, 아니면 남은 시간으로 calm/tense/gasp. 자동 점검도 씁니다.</summary>
    public BreathMood MoodFor(float oxygenFraction, bool afterHit)
    {
        if (afterHit)
            return BreathMood.Effort;
        if (oxygen == null)
            return BreathMood.Calm;
        if (oxygenFraction < oxygen.FractionForLitSeconds(gaspBelowSeconds))
            return BreathMood.Gasp;
        if (oxygenFraction < oxygen.FractionForLitSeconds(tenseBelowSeconds))
            return BreathMood.Tense;
        return BreathMood.Calm;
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

        if (breathing && hasCutBreaths && eventRoutine != null)
        {
            nextBreath = Mathf.Max(nextBreath, Time.time + 0.3f); // 깨어나는 숨이 끝난 뒤 이어서
        }
        else if (breathing && hasCutBreaths && Time.time >= nextBreath)
        {
            BreathMood mood = MoodFor(o, Time.time < effortUntil);
            if (mood != currentMood)
            {
                currentMood = mood;
                moodIndex = 0; // 새 종류는 처음(들숨)부터
            }

            AudioClip[] clips = moodClips[(int)mood];
            MoodSetting setting = Setting(mood);
            AudioClip clip = clips[moodIndex % clips.Length];
            breathSource.pitch = Random.Range(0.97f, 1.03f);
            breathSource.PlayOneShot(clip, setting.volume * cutBreathVolume);
            float wait = clip.length / breathSource.pitch + Random.Range(0.01f, 0.06f);
            if (moodIndex % 2 == 1)
                wait += Random.Range(setting.pause.x, setting.pause.y); // 날숨 뒤 쉼
            nextBreath = Time.time + wait;
            moodIndex = (moodIndex + 1) % clips.Length;
        }
        else if (breathing && !hasCutBreaths && Time.time >= nextBreath)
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

    /// <summary>심장 소리를 시작하는 산소 비율(기본: 남은 시간 20초에 해당하는 비율)</summary>
    public float HeartbeatThreshold => heartbeatBySeconds && oxygen != null ? oxygen.FractionForLitSeconds(heartbeatBelowSeconds) : heartbeatBelow;

    /// <summary>분당 박동 수. 심장 소리를 내지 않을 산소면 0</summary>
    public float HeartbeatBpm(float oxygenFraction)
    {
        float below = HeartbeatThreshold;
        if (!heartbeat || oxygenFraction >= below)
            return 0f;
        float t = 1f - Mathf.Clamp01(oxygenFraction / Mathf.Max(0.01f, below));
        return Mathf.Lerp(heartbeatBpm.x, heartbeatBpm.y, t);
    }

    public float HeartbeatVolume(float oxygenFraction)
    {
        float t = 1f - Mathf.Clamp01(oxygenFraction / Mathf.Max(0.01f, HeartbeatThreshold));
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
