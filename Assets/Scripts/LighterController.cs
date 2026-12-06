using UnityEngine;
using UnityEngine.InputSystem;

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
        SetLit(!isLit);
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
