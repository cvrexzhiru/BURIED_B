using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 관 안의 산소(=연료)가 바닥에 가까워질수록 시야가 점점 흐려지고 어두워지며 색이 빠지는 효과입니다.
/// 산소는 라이터를 켜든 끄든 시간에 따라 줄어들므로, 남은 산소 비율만 보고 세기를 정합니다.
/// 실행 중에 URP Volume을 만들어 흐림(Depth of Field, Gaussian)·가장자리 어둡게(Vignette)·색 빠짐(Color Adjustments)을 조절하고,
/// 숨이 가쁜 것처럼 주기적으로 더 흐려졌다 돌아옵니다. 탈출하면 천천히 원래대로 돌아옵니다.
/// 카메라의 Post Processing이 꺼져 있으면 효과가 시작될 때 켜고, 그 때문에 새로 보이게 될 Bloom·Tonemapping은 끕니다.
/// </summary>
[DefaultExecutionOrder(200)]
public sealed class OxygenDeprivationEffect : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private OxygenManager oxygen;
    [SerializeField] private GameFlowManager gameFlow;
    [Tooltip("비워 두면 Camera.main을 씁니다.")]
    [SerializeField] private Camera targetCamera;

    [Header("언제")]
    [Tooltip("남은 산소가 이 비율 아래로 내려가면 흐려지기 시작합니다.")]
    [SerializeField, Range(0f, 1f)] private float startFraction = 0.35f;
    [Tooltip("켜면 startFraction 대신 '라이터를 켜 둔 채로 남은 시간 startSecondsRemaining초'부터 증상이 시작됩니다(step10).")]
    [SerializeField] private bool startBySeconds = true;
    [SerializeField, Min(1f)] private float startSecondsRemaining = 20f;
    [Tooltip("남은 산소가 이 비율이면 가장 심하게 흐려집니다.")]
    [SerializeField, Range(0f, 1f)] private float fullFraction = 0.03f;
    [Tooltip("세기가 바뀔 때 따라가는 시간(초). 갑자기 바뀌지 않게 합니다.")]
    [SerializeField, Min(0.01f)] private float responseTime = 1.5f;
    [Tooltip("탈출한 뒤 시야가 돌아오는 시간(초)")]
    [SerializeField, Min(0.01f)] private float recoverTime = 1.2f;

    [Header("흐림 (Depth of Field, Gaussian)")]
    [SerializeField] private bool useBlur = true;
    [Tooltip("흐림이 시작되는 거리(m): 처음(약할 때) / 가장 심할 때. 이 거리보다 먼 것부터 흐려집니다.")]
    [SerializeField] private Vector2 blurStart = new Vector2(3f, 0.05f);
    [Tooltip("흐림이 최대가 되기까지의 거리 폭(m): 처음 / 가장 심할 때")]
    [SerializeField] private Vector2 blurRange = new Vector2(2.5f, 0.35f);
    [Tooltip("가장 심할 때 흐림 반경(0.5~1.5)")]
    [SerializeField, Range(0.5f, 1.5f)] private float maxBlurRadius = 1.5f;

    [Header("어두워짐·색 빠짐")]
    [Tooltip("가장 심할 때 화면 가장자리 어둡기")]
    [SerializeField, Range(0f, 1f)] private float maxVignette = 0.55f;
    [Tooltip("가장 심할 때 채도(-100 = 흑백)")]
    [SerializeField, Range(-100f, 0f)] private float minSaturation = -70f;
    [Tooltip("가장 심할 때 밝기(EV, 음수 = 어둡게)")]
    [SerializeField, Range(-3f, 0f)] private float minExposure = -1.2f;

    [Header("숨 가쁨 (주기적으로 더 흐려졌다 돌아옴)")]
    [Tooltip("흐림·어두움이 숨 쉬듯 출렁이는 정도")]
    [SerializeField, Range(0f, 1f)] private float pulseAmount = 0.35f;
    [Tooltip("출렁이는 주기(초): 처음 / 가장 심할 때. 산소가 없을수록 빨라집니다.")]
    [SerializeField] private Vector2 pulsePeriod = new Vector2(4.5f, 2.2f);

    [Header("개발용 (에디터 PC 테스트)")]
    [Tooltip("누를 때마다 산소를 아래 비율만큼 줄여 효과를 빨리 확인합니다. 글자 키는 XR Device Simulator가 쓰므로 기능 키를 씁니다.")]
    [SerializeField] private Key drainKey = Key.F6;
    [SerializeField, Range(1f, 50f)] private float drainPercent = 10f;
    [SerializeField] private bool logChanges = true;

    private Volume volume;
    private VolumeProfile profile;
    private DepthOfField depthOfField;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;
    private UniversalAdditionalCameraData cameraData;
    private bool enabledPostProcessingHere;

    private float level;
    private float pulsePhase;
    private int lastLoggedStep = -1;

    /// <summary>현재 효과 세기(0 = 없음, 1 = 가장 심함). 출렁임은 빼고 계산합니다.</summary>
    public float Level => level;

    private void Awake()
    {
        if (oxygen == null)
            oxygen = FindAnyObjectByType<OxygenManager>();
        if (gameFlow == null)
            gameFlow = FindAnyObjectByType<GameFlowManager>();
    }

    private void Update()
    {
        HandleDebugDrain();

        // "탈출 실패" 문구를 보여 줄 때는 흐림·어둡게를 끄고 글자가 또렷하게 보이게 합니다.
        if (gameFlow != null && gameFlow.FailMessageShown)
        {
            level = 0f;
            Apply(0f);
            return;
        }

        float dt = Time.deltaTime;
        float target = TargetLevel();
        float smoothing = target < level && IsEscaped ? recoverTime : responseTime;
        level = Mathf.MoveTowards(level, target, dt / smoothing);
        if (level < 0.0005f && target <= 0f)
            level = 0f;

        float period = Mathf.Lerp(pulsePeriod.x, pulsePeriod.y, level);
        pulsePhase = Mathf.Repeat(pulsePhase + dt / Mathf.Max(0.2f, period), 1f);
        float pulse = 0.5f - 0.5f * Mathf.Cos(pulsePhase * Mathf.PI * 2f);
        float effective = level * Mathf.Lerp(1f - pulseAmount, 1f, pulse);

        Apply(effective);
        LogProgress();
    }

    private bool IsEscaped => gameFlow != null && gameFlow.State == GameFlowManager.GameState.Escaped;

    private float TargetLevel()
    {
        if (oxygen == null || IsEscaped)
            return 0f;
        if (gameFlow != null && gameFlow.State != GameFlowManager.GameState.Playing &&
            gameFlow.State != GameFlowManager.GameState.Failed)
            return 0f;

        float start = startBySeconds ? oxygen.FractionForLitSeconds(startSecondsRemaining) : startFraction;
        float raw = Mathf.InverseLerp(Mathf.Max(start, fullFraction + 0.001f), fullFraction, oxygen.RemainingFraction);
        return raw * raw * (3f - 2f * raw);
    }

    private void Apply(float strength)
    {
        if (strength <= 0.001f && level <= 0f)
        {
            if (volume != null && volume.enabled)
                volume.enabled = false;
            RestoreCameraPostProcessing();
            return;
        }

        EnsureVolume();
        EnsureCameraPostProcessing();
        volume.enabled = true;

        depthOfField.active = useBlur;
        float start = Mathf.Lerp(blurStart.x, blurStart.y, strength);
        depthOfField.gaussianStart.value = start;
        depthOfField.gaussianEnd.value = start + Mathf.Lerp(blurRange.x, blurRange.y, strength);
        depthOfField.gaussianMaxRadius.value = Mathf.Lerp(0.5f, maxBlurRadius, strength);

        vignette.intensity.value = maxVignette * strength;
        vignette.smoothness.value = Mathf.Lerp(0.35f, 0.8f, strength);

        colorAdjustments.saturation.value = minSaturation * level;
        colorAdjustments.postExposure.value = minExposure * strength;
    }

    private void EnsureVolume()
    {
        if (volume != null)
            return;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "산소 결핍 시야 (실행 중 생성)";
        profile.hideFlags = HideFlags.DontSave;

        depthOfField = profile.Add<DepthOfField>(true);
        depthOfField.mode.value = DepthOfFieldMode.Gaussian;
        depthOfField.highQualitySampling.value = false;

        vignette = profile.Add<Vignette>(true);
        vignette.color.value = Color.black;
        vignette.center.value = new Vector2(0.5f, 0.5f);
        vignette.rounded.value = false;

        colorAdjustments = profile.Add<ColorAdjustments>(true);

        var host = new GameObject("산소 결핍 시야 Volume");
        host.transform.SetParent(transform, false);
        volume = host.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
    }

    private void EnsureCameraPostProcessing()
    {
        if (cameraData != null)
            return;

        Camera view = targetCamera != null ? targetCamera : Camera.main;
        if (view == null)
            return;

        cameraData = view.GetUniversalAdditionalCameraData();
        if (cameraData == null || cameraData.renderPostProcessing)
            return;

        cameraData.renderPostProcessing = true;
        enabledPostProcessingHere = true;

        // 원래 Post Processing이 꺼져 있어 보이지 않던 씬 Volume의 효과가 갑자기 나타나지 않게 끕니다.
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.value = 0f;
        Tonemapping tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.value = TonemappingMode.None;
        if (logChanges)
            Debug.Log("[산소 결핍] 카메라 Post Processing을 켰습니다(효과가 끝나면 다시 끔).", this);
    }

    private void RestoreCameraPostProcessing()
    {
        if (cameraData == null)
            return;

        if (enabledPostProcessingHere)
        {
            cameraData.renderPostProcessing = false;
            if (profile != null)
            {
                profile.Remove<Bloom>();
                profile.Remove<Tonemapping>();
            }
        }

        enabledPostProcessingHere = false;
        cameraData = null;
    }

    private void HandleDebugDrain()
    {
#if UNITY_EDITOR
        if (oxygen == null || Keyboard.current == null || !Application.isFocused)
            return;
        if (gameFlow != null && gameFlow.State != GameFlowManager.GameState.Playing)
            return;
        if (!Keyboard.current[drainKey].wasPressedThisFrame)
            return;

        oxygen.AddPenalty(oxygen.maxOxygen * drainPercent / 100f);
        Debug.Log($"[산소 결핍] 개발용: 산소 {drainPercent:F0}% 감소 → 남은 산소 {oxygen.RemainingFraction * 100f:F0}%", this);
#endif
    }

    private void LogProgress()
    {
        if (!logChanges)
            return;

        int step = level <= 0f ? -1 : Mathf.Clamp(Mathf.FloorToInt(level * 4f), 0, 4);
        if (step == lastLoggedStep)
            return;

        if (step >= 0)
        {
            float remaining = oxygen != null ? oxygen.RemainingFraction * 100f : 0f;
            string text = step == 0 ? "시야가 흐려지기 시작" : $"시야 흐림 {step * 25}%";
            Debug.Log($"[산소 결핍] {text} (남은 산소 {remaining:F0}%)", this);
        }
        else if (lastLoggedStep >= 0)
        {
            Debug.Log("[산소 결핍] 시야가 원래대로 돌아옴", this);
        }

        lastLoggedStep = step;
    }

    private void OnDisable()
    {
        if (volume != null)
            volume.enabled = false;
        RestoreCameraPostProcessing();
    }

    private void OnDestroy()
    {
        if (volume != null)
            Destroy(volume.gameObject);
        if (profile != null)
            Destroy(profile);
    }
}
