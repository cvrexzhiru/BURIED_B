using UnityEngine;
using UnityEngine.InputSystem;

public class LighterController : MonoBehaviour
{
    [Header("점화 설정")]
    [SerializeField] private Light lighterFlame;
    [SerializeField, Min(0f)] private float litIntensity = 1.5f;

    [Header("연료 소모")]
    [SerializeField] private OxygenManager oxygenManager;
    [SerializeField, Min(0f)] private float oxygenDrainWhileLit = 1.5f;

    [Header("점화 입력")]
    [SerializeField] private InputActionReference toggleAction;

    private bool isLit;

    private void OnEnable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.performed += Toggle;

        ApplyFlameState();
    }

    private void OnDisable()
    {
        if (toggleAction != null && toggleAction.action != null)
            toggleAction.action.performed -= Toggle;
    }

    private void Toggle(InputAction.CallbackContext context)
    {
        SetLit(!isLit);
    }

    public void SetLit(bool lit)
    {
        isLit = lit;
        ApplyFlameState();
    }

    private void ApplyFlameState()
    {
        if (lighterFlame != null)
            lighterFlame.intensity = isLit ? litIntensity : 0f;
    }

    private void Update()
    {
        if (isLit && oxygenManager != null)
            oxygenManager.AddPenalty(oxygenDrainWhileLit * Time.deltaTime);
    }
}