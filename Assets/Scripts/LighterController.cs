using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

public class LighterController : MonoBehaviour
{
    [Header("점화 설정")]
    [SerializeField] private Light lighterFlame;
    [SerializeField] private ParticleSystem flameParticles;
    [SerializeField] private Renderer flameVisual;
    [SerializeField] private Transform flameVisualPivot;
    [SerializeField, Min(0f)] private float litIntensity = 1.5f;
    [SerializeField, Range(0.01f, 1f)] private float minimumFlameScale = 0.35f;
    [SerializeField, Range(0f, 1f)] private float minimumLightFraction = 0.15f;

    [Header("파지 상태")]
    [SerializeField] private LighterInteractionController lighterInteraction;

    [Header("연료 소모")]
    [SerializeField] private OxygenManager oxygenManager;
    [SerializeField, Min(0f)] private float oxygenDrainWhileLit = 1.5f;

    [Header("점화 입력")]
    [SerializeField] private InputActionReference toggleAction;

    [Header("점화 연출 (step10)")]
    [Tooltip("켜면 버튼을 눌렀을 때 부싯돌을 몇 번 돌린(칙) 뒤 불이 붙습니다. 끄면 예전처럼 바로 붙습니다.")]
    [SerializeField] private bool strikeBeforeIgnite = true;
    [Tooltip("불이 붙기 전 부싯돌을 돌리는 횟수(칙 소리·스파크 횟수)")]
    [SerializeField, Range(1, 4)] private int strikeCount = 2;
    [Tooltip("칙(딸깍)과 칙 사이 간격(초). 점화 소리 파일의 두 번째 딸깍을 이 시간에 냅니다.")]
    [SerializeField, Range(0.05f, 0.6f)] private float strikeSpacing = 0.33f;
    [Tooltip("마지막 칙 뒤 불이 붙기까지(초). 기본값이면 버튼을 누르고 약 0.4초 뒤 불이 붙습니다.")]
    [SerializeField, Range(0f, 0.5f)] private float igniteAfterLastStrike = 0.07f;

    /// <summary>부싯돌을 돌린 순간(0부터 센 번호). 소리·스파크(LighterIgnitionFx)가 받습니다.</summary>
    public event Action<int> Struck;
    /// <summary>꺼져 있다가 불이 붙은 순간</summary>
    public event Action Ignited;
    /// <summary>켜져 있다가 꺼진 순간</summary>
    public event Action Extinguished;

    /// <summary>부싯돌을 돌리는 중(아직 불은 안 붙음)</summary>
    public bool IsIgniting => ignitionRoutine != null;
    /// <summary>버튼을 눌러 불이 붙기까지 걸리는 시간(초)</summary>
    public float IgnitionDuration => strikeBeforeIgnite ? (strikeCount - 1) * strikeSpacing + igniteAfterLastStrike : 0f;
    /// <summary>라이터를 쥔 손(진동용). 쥐지 않았으면 null</summary>
    public bool? HeldByLeftHand => lighterInteraction == null || !lighterInteraction.IsHeld
        ? (bool?)null
        : lighterInteraction.IsHeldByLeftHand;

    private Coroutine ignitionRoutine;
    private bool isLit;
    private Vector3 fullFlameLocalScale;

    /// <summary>불이 켜져 있는지(단서 숫자 드러내기 등에서 씀).</summary>
    public bool IsLit => isLit;

    /// <summary>불꽃 위치. 불빛 Light가 없으면 라이터 위치.</summary>
    public Vector3 FlamePosition => lighterFlame != null ? lighterFlame.transform.position : transform.position;

    /// <summary>불빛(점광원). step11 LighterFlameFx가 일렁임·그림자에 씁니다.</summary>
    public Light FlameLight => lighterFlame;
    /// <summary>보이는 불꽃 판(셰이더 BURIED/Lighter Flame)</summary>
    public Renderer FlameRenderer => flameVisual;
    /// <summary>불꽃 판의 기준점(연료에 따라 크기가 바뀜)</summary>
    public Transform FlamePivot => flameVisualPivot;

    /// <summary>현재 불빛 세기(0~1). 꺼져 있으면 0, 연료가 줄면 함께 약해집니다.</summary>
    public float LightStrength =>
        !isLit ? 0f : (lighterFlame != null && litIntensity > 0f ? Mathf.Clamp01(lighterFlame.intensity / litIntensity) : 1f);
    private Transform flameScaleTarget;

    private void OnEnable()
    {
        flameScaleTarget = flameVisual != null && flameVisualPivot != null
            ? flameVisualPivot
            : (flameParticles != null ? flameParticles.transform : null);
        if (flameScaleTarget != null)
            fullFlameLocalScale = flameScaleTarget.localScale;

        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.performed += Toggle;

        if (lighterInteraction != null)
            lighterInteraction.Released += Extinguish;

        if (oxygenManager != null)
            oxygenManager.onDepleted?.AddListener(Extinguish);

        Extinguish();
    }

    private void OnDisable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.performed -= Toggle;

        if (lighterInteraction != null)
            lighterInteraction.Released -= Extinguish;

        if (oxygenManager != null)
            oxygenManager.onDepleted?.RemoveListener(Extinguish);

        Extinguish();

        if (flameScaleTarget != null)
            flameScaleTarget.localScale = fullFlameLocalScale;
    }

    private void Toggle(InputAction.CallbackContext context)
    {
        // VR 컨트롤러 입력은 라이터를 든 손의 버튼일 때만 점화·소화합니다. 키보드(Space)는 그대로 둡니다.
        if (!IsFromHoldingHand(context.control))
            return;

        if (isLit)
        {
            SetLit(false);
        }
        else if (!strikeBeforeIgnite)
        {
            SetLit(true);
        }
        else if (ignitionRoutine == null && CanIgnite())
        {
            // 부싯돌을 돌리는 중에 다시 누르면 무시합니다(두 번 눌러 바로 꺼지는 일 방지).
            ignitionRoutine = StartCoroutine(IgnitionRoutine());
        }
    }

    private IEnumerator IgnitionRoutine()
    {
        for (int i = 0; i < strikeCount; i++)
        {
            Struck?.Invoke(i);
            yield return new WaitForSeconds(i < strikeCount - 1 ? strikeSpacing : igniteAfterLastStrike);
            if (!CanIgnite())
            {
                // 도중에 라이터를 놓았거나 산소가 다 떨어짐 → 불은 붙지 않음
                ignitionRoutine = null;
                yield break;
            }
        }

        ignitionRoutine = null;
        SetLit(true);
    }

    private void StopIgnition()
    {
        if (ignitionRoutine != null)
        {
            StopCoroutine(ignitionRoutine);
            ignitionRoutine = null;
        }
    }

    private bool IsFromHoldingHand(InputControl control)
    {
        InputDevice device = control?.device;
        if (device == null || lighterInteraction == null)
            return true;

        // PC 테스트에서는 Space만 점화에 쓰고, XR Device Simulator의 가상 트리거는 무시합니다.
        if (device is UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRSimulatedController)
            return false;

        bool isLeftDevice = device.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand);
        bool isRightDevice = device.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand);
        if (!isLeftDevice && !isRightDevice)
            return true;

        return (isLeftDevice && lighterInteraction.IsHeldByLeftHand) ||
               (isRightDevice && lighterInteraction.IsHeldByRightHand);
    }

    public void SetLit(bool lit)
    {
        bool wasLit = isLit;
        isLit = lit && isActiveAndEnabled && CanIgnite();
        if (!isLit)
            StopIgnition();
        ApplyFlameState();

        if (!wasLit && isLit)
            Ignited?.Invoke();
        else if (wasLit && !isLit)
            Extinguished?.Invoke();
    }

#if UNITY_EDITOR
    /// <summary>개발용(자동 점검 9b): 켜면 손에 들지 않아도 불을 켜 둘 수 있습니다. 에디터에서만.</summary>
    public static bool DevIgnoreHeld;

    // Play를 다시 시작하면 꺼 둡니다(도메인 다시 불러오기를 끈 설정에서도 남지 않게).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDevFlags() => DevIgnoreHeld = false;
#endif

    private bool CanIgnite()
    {
        bool held = lighterInteraction != null && lighterInteraction.IsHeld;
#if UNITY_EDITOR
        if (DevIgnoreHeld)
            held = true;
#endif
        return held && oxygenManager != null && oxygenManager.HasOxygenRemaining;
    }

    private void Extinguish()
    {
        SetLit(false);
    }

    private void ApplyFlameState()
    {
        if (lighterFlame != null)
        {
            if (!isLit)
                lighterFlame.intensity = 0f;

            lighterFlame.enabled = isLit;
        }

        if (isLit)
            ApplyFuelAttenuation();

        bool useFlameVisual = flameVisual != null && flameVisualPivot != null;
        if (flameVisual != null)
            flameVisual.enabled = isLit && useFlameVisual;

        if (flameParticles == null)
            return;

        if (isLit && !useFlameVisual)
        {
            if (!flameParticles.isPlaying)
                flameParticles.Play();
        }
        else
        {
            flameParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void ApplyFuelAttenuation()
    {
        float fuel = oxygenManager.RemainingFraction;

        // 불꽃 밑부분의 기준점을 기준으로 크기를 줄입니다.
        if (flameScaleTarget != null)
            flameScaleTarget.localScale = fullFlameLocalScale * Mathf.Lerp(minimumFlameScale, 1f, fuel);

        if (lighterFlame != null)
            lighterFlame.intensity = litIntensity * Mathf.Lerp(minimumLightFraction, 1f, fuel);
    }

    private void Update()
    {
        if (!isLit)
            return;

        if (!CanIgnite())
        {
            Extinguish();
            return;
        }

        // 제한 시간 방식이면 켜 둔 동안 산소가 litDrainMultiplier배로 줄도록 추가로 깎습니다(기본 2배).
        float extra = oxygenManager.LitExtraDrainPerSecond;
        oxygenManager.AddPenalty((extra >= 0f ? extra : oxygenDrainWhileLit) * Time.deltaTime);
        if (!oxygenManager.HasOxygenRemaining)
            Extinguish();
        else
            ApplyFuelAttenuation();
    }
}
