using System.Collections;
using UnityEngine;

/// <summary>
/// 연료(산소) 고갈 시 화면을 서서히 어둡게 만들고 그대로 유지합니다.
/// FadeCanvas가 "Screen Space - Camera"인데 카메라가 비어 있으면 Overlay처럼 그려져
/// VR 헤드셋에 보이지 않으므로, 실행 시 활성 카메라에 연결합니다.
/// </summary>
public class EndHandler : MonoBehaviour
{
    [Header("암전 설정")]
    public CanvasGroup fadeCanvas; // 화면을 덮는 검은 패널의 Canvas Group
    public float fadeDuration = 3f; // 완전히 어두워질 때까지 걸리는 시간(초)

    [Header("VR 표시 보정")]
    [Tooltip("FadeCanvas의 카메라가 비어 있으면 실행 시 Camera.main에 연결합니다.")]
    [SerializeField] private bool bindFadeCanvasToCamera = true;
    [Tooltip("카메라 근거리 클립면에서 FadeCanvas 평면까지 띄울 거리(m)입니다.")]
    [SerializeField, Min(0.001f)] private float planeOffsetFromNearClip = 0.005f;
    [Tooltip("암전이 끝나면 카메라가 FadeCanvas 레이어만 그리게 해서 가까운 손이나 라이터가 비치지 않게 합니다.")]
    [SerializeField] private bool hideWorldAfterFade = true;

    private bool isEnding;
    private Coroutine fadeRoutine;

    /// <summary>완전히 어두워질 때까지 걸리는 시간(초)</summary>
    public float FadeDuration => fadeDuration;

    /// <summary>
    /// 암전 판을 치웁니다. GameFlowManager가 세상을 숨긴(검은 배경) 뒤 "탈출 실패" 문구를 보이게 할 때 부릅니다.
    /// 이 판이 카메라 바로 앞에서 화면을 덮고 있어 그대로 두면 문구가 가려집니다.
    /// </summary>
    public void ClearOverlay()
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (fadeCanvas != null)
            fadeCanvas.alpha = 0f;
    }

    private void Start()
    {
        BindFadeCanvasToCamera();
    }

    public void TriggerEnd()
    {
        // 산소 고갈 이벤트가 여러 번 호출돼도 암전은 한 번만 진행합니다.
        if (isEnding)
            return;

        if (fadeCanvas == null)
        {
            Debug.LogWarning("[암전] FadeCanvas가 연결되지 않아 암전을 진행할 수 없습니다.", this);
            return;
        }

        isEnding = true;
        BindFadeCanvasToCamera();
        fadeRoutine = StartCoroutine(FadeOutAndStop());
    }

    private IEnumerator FadeOutAndStop()
    {
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            fadeCanvas.alpha = fadeDuration > 0f ? Mathf.Clamp01(t / fadeDuration) : 1f;
            yield return null;
        }

        fadeCanvas.alpha = 1f;

        if (hideWorldAfterFade)
        {
            Canvas canvas = fadeCanvas.GetComponentInParent<Canvas>();
            Camera cam = canvas != null ? canvas.worldCamera : null;
            if (cam != null && canvas.renderMode == RenderMode.ScreenSpaceCamera)
                cam.cullingMask = 1 << canvas.gameObject.layer;
        }
        fadeRoutine = null;
        // 완전히 어두워진 뒤 그대로 유지합니다. 이어서 GameFlowManager가 "탈출 실패" 문구를 띄웁니다.
    }

    private void BindFadeCanvasToCamera()
    {
        if (!bindFadeCanvasToCamera || fadeCanvas == null)
            return;

        Canvas canvas = fadeCanvas.GetComponentInParent<Canvas>();
        // "Screen Space - Camera"인데 카메라가 비어 있으면 Unity는 renderMode를 ScreenSpaceOverlay로 보고합니다.
        // Overlay는 VR 헤드셋에 그려지지 않으므로 World Space가 아니면 Camera 모드로 맞춥니다.
        if (canvas == null || canvas.renderMode == RenderMode.WorldSpace)
            return;

        Camera cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[암전] 활성 MainCamera를 찾지 못해 FadeCanvas를 카메라에 연결하지 못했습니다.", this);
            return;
        }

        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        // 근거리 클립면 바로 앞에 두어 관 내부의 가까운 물체보다 앞에서 화면을 덮습니다.
        canvas.planeDistance = cam.nearClipPlane + planeOffsetFromNearClip;
    }
}
