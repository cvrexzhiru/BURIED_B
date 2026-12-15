using UnityEngine;

/// <summary>
/// 양철통이 밀리거나 맞을 때 '탁' 하는 금속 소리(step10). 실행할 때 BuriedFx가 양철통에 붙입니다(씬 변경 없음).
/// TinCanSway.Hit(겹친 깊이 m)을 받아, 깊을수록(세게 밀수록) 크게 냅니다. Hit은 0.25초에 한 번까지만 옵니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class TinCanClack : MonoBehaviour
{
    [Tooltip("비워 두면 코드로 만든 소리")]
    [SerializeField] private AudioClip clackClip;
    [SerializeField, Range(0f, 1f)] private float maxVolume = 0.7f;
    [Tooltip("이 깊이(m)로 밀리면 최대 음량")]
    [SerializeField, Range(0.005f, 0.1f)] private float fullVolumeDepth = 0.03f;
    [SerializeField, Range(0f, 1f)] private float minVolume = 0.15f;

    private TinCanSway sway;
    private GameFlowManager flow;
    private AudioSource source;
    private bool subscribed;
    private static AudioClip generated;

    public AudioSource Source => source;
    public bool IsConnected => subscribed;

    private void Awake()
    {
        source = BuriedFx.CreateSource(gameObject, true, 0.2f, 4f);
    }

    private void Start()
    {
        flow = FindFirstObjectByType<GameFlowManager>();
        Subscribe();
    }
    private void OnEnable() => Subscribe();

    private void OnDisable()
    {
        if (sway != null && subscribed)
            sway.Hit -= OnHit;
        subscribed = false;
    }

    private void Subscribe()
    {
        if (subscribed)
            return;
        if (sway == null)
            sway = GetComponent<TinCanSway>();
        if (sway == null)
            return; // Start에서 다시 시도(흔들림 컴포넌트가 아직 안 붙었을 수 있음)
        sway.Hit += OnHit;
        subscribed = true;
    }

    private void OnHit(float depth)
    {
        // 타이틀·깨어나는 중의 손 위치 보정(PC 시작 손 겹침, VR 시점 재설정)으로 생긴 밀림에는 소리를 내지 않습니다.
        if (flow != null && flow.State != GameFlowManager.GameState.Playing)
            return;
        Play(depth);
    }

    /// <summary>깊이에 맞춰 소리를 냅니다(자동 점검도 부름).</summary>
    public void Play(float depth)
    {
        float k = Mathf.Clamp01(depth / Mathf.Max(0.001f, fullVolumeDepth));
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(clackClip != null ? clackClip : Generated, Mathf.Lerp(minVolume, 1f, k) * maxVolume);
    }

    public static AudioClip Generated => generated != null ? generated : (generated = MakeClack());

    /// <summary>얇은 양철을 두드린 소리: 어긋난 고음 여러 개가 빨리 사라지고, 처음에 짧은 딸깍</summary>
    private static AudioClip MakeClack()
    {
        int n = BuriedFx.Samples(0.35f);
        var data = new float[n];
        var noise = new BuriedFx.Noise(99);
        float[] freqs = { 640f, 1130f, 1790f, 2560f, 3420f };
        float[] amps = { 1f, 0.7f, 0.5f, 0.35f, 0.25f };
        float[] decay = { 14f, 18f, 24f, 30f, 38f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)BuriedFx.SampleRate;
            float v = 0f;
            for (int k = 0; k < freqs.Length; k++)
                v += amps[k] * Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * Mathf.Exp(-decay[k] * t);
            float click = noise.Next() * Mathf.Exp(-t * 400f);
            data[i] = v * Mathf.Clamp01(t / 0.0015f) + click * 0.8f;
        }

        return BuriedFx.MakeClip("TinCan_Clack_Generated", data);
    }
}
