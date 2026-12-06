using UnityEngine;
using UnityEngine.Events;

public class OxygenManager : MonoBehaviour
{
    [Header("산소 설정")]
    public float maxOxygen = 100f;
    public float decayRate = 1.2f;

    [Header("개발 로그")]
    [SerializeField] private bool enableDebugLogging = false;
    [SerializeField, Min(0.1f)] private float debugLogInterval = 1f;

    [Header("이벤트 설정")]
    public UnityEvent<float> onOxygenChanged;
    public UnityEvent onDepleted;

    private float current;
    private bool isDepleted;
    private float nextDebugLogTime;

    public bool HasOxygenRemaining => !isDepleted && current > 0f;
    public float RemainingFraction => maxOxygen > 0f ? Mathf.Clamp01(current / maxOxygen) : 0f;

    private void Start()
    {
        current = maxOxygen;
        nextDebugLogTime = Time.unscaledTime;
    }

    private void Update()
    {
        if (isDepleted)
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
