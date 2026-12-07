using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 카메라 바로 앞에 붙는 검은 화면과 위아래 눈꺼풀을 실행 중에 만들어 제어합니다.
/// "Screen Space - Camera" 캔버스라 PC와 VR 헤드셋 양쪽 눈에 똑같이 보입니다.
/// 씬에 따로 UI를 만들 필요가 없습니다.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class ScreenFader : MonoBehaviour
{
    [Header("표시")]
    [Tooltip("카메라 근거리 클립면에서 페이드 평면까지 띄울 거리(m)입니다.")]
    [SerializeField, Min(0.001f)] private float planeOffsetFromNearClip = 0.004f;
    [Tooltip("눈꺼풀 가장자리의 흐린 폭(화면 높이 비율)입니다.")]
    [SerializeField, Range(0.01f, 0.4f)] private float eyelidFeather = 0.18f;
    [Tooltip("눈이 완전히 감겼을 때 화면 전체가 어두워지는 정도입니다. 눈꺼풀 사이로 빛이 새지 않게 합니다.")]
    [SerializeField, Range(0f, 1f)] private float closedDarkness = 1f;
    [SerializeField] private int canvasSortingOrder = 500;

    private Canvas canvas;
    private Image dimPanel;
    private Image flashPanel;
    private float flashAlpha;
    private RectTransform topLid;
    private RectTransform bottomLid;
    private Camera targetCamera;

    private bool worldHidden;
    private int savedCullingMask;
    private CameraClearFlags savedClearFlags;
    private Color savedBackground;
    private float openness = 1f;

    /// <summary>0 = 완전히 감김(검은 화면), 1 = 완전히 뜸.</summary>
    public float Openness => openness;
    public Camera TargetCamera => targetCamera;

    private void Awake()
    {
        BuildCanvas();
        SetOpenness(1f);
    }

    private void LateUpdate()
    {
        BindCamera();
    }

    /// <summary>눈 뜬 정도를 바로 적용합니다. 0 = 감김, 1 = 뜸.</summary>
    public void SetOpenness(float value)
    {
        openness = Mathf.Clamp01(value);
        float closure = 1f - openness;

        if (dimPanel != null)
        {
            // 거의 감겼을 때 급격히 어두워지게 해서 눈꺼풀 사이 틈이 자연스럽게 보이도록 합니다.
            float dim = Mathf.Pow(closure, 1.5f) * closedDarkness;
            dimPanel.color = new Color(0f, 0f, 0f, dim);
        }

        if (topLid != null && bottomLid != null)
        {
            // closure 0: 눈꺼풀이 화면 밖, 1: 화면 중앙에서 맞닿음(흐린 가장자리만큼 겹침).
            float edge = Mathf.Lerp(1f, 0.5f - eyelidFeather * 0.5f, closure);
            topLid.anchorMin = new Vector2(0f, edge);
            topLid.anchorMax = new Vector2(1f, 1f + eyelidFeather);
            bottomLid.anchorMin = new Vector2(0f, -eyelidFeather);
            bottomLid.anchorMax = new Vector2(1f, 1f - edge);
        }

        RefreshCanvasEnabled();
    }

    /// <summary>
    /// 눈꺼풀과 별개로 화면 전체를 한 색으로 덮습니다(탈출 시 흰 빛 등). alpha 0이면 덮지 않습니다.
    /// </summary>
    public void SetFlash(Color color, float alpha)
    {
        flashAlpha = Mathf.Clamp01(alpha);
        if (flashPanel != null)
            flashPanel.color = new Color(color.r, color.g, color.b, flashAlpha);
        RefreshCanvasEnabled();
    }

    /// <summary>현재 덮개 투명도에서 목표 투명도까지 일정 시간 동안 바꿉니다.</summary>
    public IEnumerator FadeFlash(Color color, float targetAlpha, float duration)
    {
        float start = flashAlpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetFlash(color, Mathf.Lerp(start, targetAlpha, duration > 0f ? t / duration : 1f));
            yield return null;
        }

        SetFlash(color, targetAlpha);
    }

    private void RefreshCanvasEnabled()
    {
        if (canvas != null)
            canvas.enabled = openness < 0.999f || flashAlpha > 0.001f;
    }

    /// <summary>현재 상태에서 목표 눈 뜬 정도까지 일정 시간 동안 바꿉니다.</summary>
    public IEnumerator FadeOpenness(float target, float duration)
    {
        float start = openness;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetOpenness(Mathf.Lerp(start, target, duration > 0f ? t / duration : 1f));
            yield return null;
        }

        SetOpenness(target);
    }

    /// <summary>
    /// true면 카메라가 UI 레이어만 그리고 배경을 검게 지웁니다(시작 화면용). false면 원래대로 되돌립니다.
    /// </summary>
    public void SetWorldHidden(bool hidden)
    {
        SetWorldHidden(hidden, Color.black);
    }

    /// <summary>
    /// true면 카메라가 UI 레이어만 그리고 배경을 지정한 색으로 지웁니다(탈출 화면은 밝은 색). false면 원래대로 되돌립니다.
    /// </summary>
    public void SetWorldHidden(bool hidden, Color background)
    {
        BindCamera();
        if (targetCamera == null)
            return;

        if (hidden && worldHidden)
        {
            // 이미 숨긴 상태면 배경색만 바꿉니다.
            targetCamera.backgroundColor = background;
            return;
        }

        if (hidden == worldHidden)
            return;

        if (hidden)
        {
            savedCullingMask = targetCamera.cullingMask;
            savedClearFlags = targetCamera.clearFlags;
            savedBackground = targetCamera.backgroundColor;
            targetCamera.cullingMask = 1 << LayerMask.NameToLayer("UI");
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = background;
        }
        else
        {
            targetCamera.cullingMask = savedCullingMask;
            targetCamera.clearFlags = savedClearFlags;
            targetCamera.backgroundColor = savedBackground;
        }

        worldHidden = hidden;
    }

    private void OnDisable()
    {
        SetWorldHidden(false);
    }

    private void BindCamera()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (canvas == null || targetCamera == null)
            return;

        if (canvas.worldCamera != targetCamera)
            canvas.worldCamera = targetCamera;

        // PC와 VR에서 근거리 클립면이 바뀌므로 매 프레임 바로 앞에 맞춥니다.
        canvas.planeDistance = targetCamera.nearClipPlane + planeOffsetFromNearClip;
    }

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("ScreenFaderCanvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.layer = LayerMask.NameToLayer("UI");
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.sortingOrder = canvasSortingOrder;

        dimPanel = CreateImage(canvasObject.transform, "Dim", null);
        Stretch(dimPanel.rectTransform, 0f, 1f);

        // 눈꺼풀보다 위에 그려지도록 맨 마지막에 한 번 더 만듭니다(아래 SetAsLastSibling).
        flashPanel = CreateImage(canvasObject.transform, "Flash", null);
        Stretch(flashPanel.rectTransform, 0f, 1f);

        Sprite lidSprite = CreateLidSprite();
        Image top = CreateImage(canvasObject.transform, "TopLid", lidSprite);
        top.rectTransform.localScale = new Vector3(1f, -1f, 1f); // 흐린 가장자리가 아래를 향하도록 뒤집습니다.
        topLid = top.rectTransform;
        Image bottom = CreateImage(canvasObject.transform, "BottomLid", lidSprite);
        bottomLid = bottom.rectTransform;
        flashPanel.transform.SetAsLastSibling();

        BindCamera();
    }

    private static Image CreateImage(Transform parent, string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = sprite != null ? Color.black : new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return image;
    }

    private static void Stretch(RectTransform rect, float min, float max)
    {
        rect.anchorMin = new Vector2(0f, min);
        rect.anchorMax = new Vector2(1f, max);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 아래쪽(맞닿는 쪽)은 불투명하고 위쪽 가장자리는 투명해지는 세로 그라데이션 눈꺼풀 텍스처입니다.
    private Sprite CreateLidSprite()
    {
        const int height = 64;
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "EyelidGradient"
        };

        float featherRatio = Mathf.Clamp01(eyelidFeather / (0.5f + eyelidFeather));
        for (int y = 0; y < height; y++)
        {
            float v = y / (height - 1f);
            // v=0(화면 가장자리 쪽)은 불투명, v=1(맞닿는 쪽) 근처만 부드럽게 흐려집니다.
            float alpha = v < 1f - featherRatio ? 1f : Mathf.SmoothStep(1f, 0f, (v - (1f - featherRatio)) / featherRatio);
            texture.SetPixel(0, y, new Color(1f, 1f, 1f, alpha));
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
    }
}
