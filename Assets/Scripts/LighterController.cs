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

    private bool isLit;
    private Vector3 fullFlameLocalScale;

    /// <summary>불이 켜져 있는지(단서 숫자 드러내기 등에서 씀).</summary>
    public bool IsLit => isLit;

    /// <summary>불꽃 위치. 불빛 Light가 없으면 라이터 위치.</summary>
    public Vector3 FlamePosition => lighterFlame != null ? lighterFlame.transform.position : transform.position;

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

        SetLit(!isLit);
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
        isLit = lit && isActiveAndEnabled && CanIgnite();
        ApplyFlameState();
    }

    private bool CanIgnite()
    {
        return lighterInteraction != null && lighterInteraction.IsHeld &&
               oxygenManager != null && oxygenManager.HasOxygenRemaining;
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

        oxygenManager.AddPenalty(oxygenDrainWhileLit * Time.deltaTime);
        if (!oxygenManager.HasOxygenRemaining)
            Extinguish();
        else
            ApplyFuelAttenuation();
    }
}
