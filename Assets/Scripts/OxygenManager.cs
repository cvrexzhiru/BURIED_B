using UnityEngine;
using UnityEngine.Events;

public class OxygenManager : MonoBehaviour
{
    [Header("산소 설정")]
    public float maxOxygen = 100f;
    public float decayRate = 1.2f;
    [Tooltip("켜면 Play 시작과 동시에 줄어듭니다. 끄면 StartDepletion()이 호출될 때부터 줄어듭니다(GameFlowManager가 눈 뜨기 연출 후 호출).")]
    [SerializeField] private bool depleteOnStart = true;

    [Header("제한 시간 (step10)")]
    [Tooltip("켜면 decayRate를 무시하고, 라이터를 끈 채로 unlitTimeLimitSeconds 동안 산소가 다 줄도록 맞춥니다.")]
    [SerializeField] private bool useTimeLimit = true;
    [Tooltip("라이터를 끈 채로 있을 때 산소가 다 떨어지기까지 걸리는 시간(초). 기본 4분 → 라이터를 계속 켜 두면 2분.")]
    [SerializeField, Min(10f)] private float unlitTimeLimitSeconds = 240f;
    [Tooltip("라이터를 켜 두는 동안 산소가 줄어드는 빠르기(배수). 2면 두 배로 빨리 줄어듭니다.")]
    [SerializeField, Range(1f, 5f)] private float litDrainMultiplier = 2f;

    [Header("개발 로그")]
    [SerializeField] private bool enableDebugLogging = false;
    [SerializeField, Min(0.1f)] private float debugLogInterval = 1f;

    [Header("이벤트 설정")]
    public UnityEvent<float> onOxygenChanged;
    public UnityEvent onDepleted;

    private float current;
    private bool isDepleted;
    private bool isDepleting;
    private float nextDebugLogTime;

    public bool HasOxygenRemaining => !isDepleted && current > 0f;
    public float RemainingFraction => maxOxygen > 0f ? Mathf.Clamp01(current / maxOxygen) : 0f;
    public bool IsDepleting => isDepleting && !isDepleted;
    /// <summary>제한 시간 방식이면 true(라이터 추가 소모도 이 값을 따름)</summary>
    public bool UsesTimeLimit => useTimeLimit;
    /// <summary>라이터를 끈 채로 버티는 시간(초)</summary>
    public float TimeLimitSeconds => unlitTimeLimitSeconds;
    /// <summary>라이터를 계속 켜 둔 채로 버티는 시간(초)</summary>
    public float LitTimeLimitSeconds => unlitTimeLimitSeconds / LitMultiplier;
    private float LitMultiplier => useTimeLimit ? Mathf.Max(1f, litDrainMultiplier) : 1f;
    /// <summary>라이터를 켜지 않고 그대로 있을 때 남은 시간(초)</summary>
    public float SecondsRemaining => decayRate > 0f ? Mathf.Max(0f, current) / decayRate : float.PositiveInfinity;
    /// <summary>"남은 시간 s초"에 해당하는 산소 비율(0~1). 산소 결핍 증상·심장 소리 시작점에 씀</summary>
    public float FractionForSeconds(float seconds) => maxOxygen > 0f ? Mathf.Clamp01(seconds * decayRate / maxOxygen) : 0f;
    /// <summary>
    /// "라이터를 켜 둔 채로 남은 시간 s초"에 해당하는 산소 비율(0~1). 관 안은 어두워 거의 늘 켜 두므로,
    /// 산소 결핍 증상·심장·헐떡임·약한 불 소리는 이 기준(실제로 느끼는 남은 시간)으로 시작합니다.
    /// </summary>
    public float FractionForLitSeconds(float seconds) => FractionForSeconds(seconds * LitMultiplier);
    /// <summary>라이터가 켜져 있을 때 초마다 더 줄일 양. 제한 시간 방식이 아니면 -1(라이터의 기존 값 사용)</summary>
    public float LitExtraDrainPerSecond => useTimeLimit ? decayRate * (litDrainMultiplier - 1f) : -1f;

    private void Awake()
    {
        // 다른 스크립트의 Start에서 StartDepletion()을 먼저 불러도 덮어쓰지 않도록 Awake에서 정합니다.
        isDepleting = depleteOnStart;
        if (useTimeLimit && unlitTimeLimitSeconds > 0f)
            decayRate = maxOxygen / unlitTimeLimitSeconds; // 씬에 저장된 decayRate 대신 제한 시간으로 맞춤
    }

    private void Start()
    {
        current = maxOxygen;
        nextDebugLogTime = Time.unscaledTime;
    }

    /// <summary>연료(산소) 감소를 시작합니다. 이미 시작했으면 아무것도 하지 않습니다.</summary>
    public void StartDepletion()
    {
        isDepleting = true;
    }

    /// <summary>연료(산소) 감소를 멈춥니다(탈출 성공 시). 남은 양은 그대로 둡니다.</summary>
    public void StopDepletion()
    {
        isDepleting = false;
    }

    private void Update()
    {
        if (isDepleted || !isDepleting)
            return;

        current -= decayRate * Time.deltaTime;
        current = Mathf.Clamp(current, 0f, maxOxygen);

        if (enableDebugLogging && Time.unscaledTime >= nextDebugLogTime)
        {
            Debug.Log("현재 산소량: " + current);
            nextDebugLogTime = Time.unscaledTime + debugLogInterval;
        }

        onOxygenChanged?.Invoke(current / maxOxygen);

        if (current <= 0f)
        {
            isDepleted = true;
            onDepleted?.Invoke();
        }
    }

    public void AddPenalty(float amount)
    {
        // 줄어드는 중일 때만 깎습니다(탈출 뒤 켜 둔 라이터가 산소를 바닥내 '실패'로 바뀌는 일 방지).
        if (!isDepleted && isDepleting)
            current = Mathf.Clamp(current - amount, 0f, maxOxygen);
    }
}
