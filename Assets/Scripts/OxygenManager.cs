using UnityEngine;
using UnityEngine.Events;

public class OxygenManager : MonoBehaviour
{
    [Header("산소 설정")]
    public float maxOxygen = 100f;
    public float decayRate = 1.2f;
    [Tooltip("켜면 Play 시작과 동시에 줄어듭니다. 끄면 StartDepletion()이 호출될 때부터 줄어듭니다(GameFlowManager가 눈 뜨기 연출 후 호출).")]
    [SerializeField] private bool depleteOnStart = true;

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

    private void Awake()
    {
        // 다른 스크립트의 Start에서 StartDepletion()을 먼저 불러도 덮어쓰지 않도록 Awake에서 정합니다.
        isDepleting = depleteOnStart;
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
        if (!isDepleted)
            current = Mathf.Clamp(current - amount, 0f, maxOxygen);
    }
}
