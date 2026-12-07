using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 실행 중에 만드는 World Space 문구 판입니다. PC와 VR 양쪽 눈에 같은 거리로 보이며 고개를 따라 천천히 움직입니다.
/// 시작 화면, 안내 문구, 엔딩 문구가 함께 씁니다(MonoBehaviour가 아닌 도우미 클래스).
/// </summary>
public sealed class WorldTextPanel
{
    /// <summary>캔버스 1000px이 약 1m가 되도록 맞춘 배율입니다.</summary>
    private const float PixelsToMeters = 0.001f;

    private readonly GameObject root;
    private readonly int uiLayer;
    private readonly Font font;
    private readonly Material textMaterial;
    private static Material alwaysOnTopMaterial;

    public GameObject Root => root;
    public bool IsVisible => root != null && root.activeSelf;

    /// <param name="alwaysOnTop">true면 관 벽·뚜껑에 가리지 않고 항상 맨 앞에 그립니다(플레이 중 안내 문구용).</param>
    public WorldTextPanel(string name, Font font, Vector2 sizePixels, bool alwaysOnTop = false)
    {
        textMaterial = alwaysOnTop ? AlwaysOnTopMaterial : null;
        this.font = font != null ? font : UiTextSettings.BuiltinFont;
        uiLayer = LayerMask.NameToLayer("UI");
        root = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        root.layer = uiLayer;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = sizePixels;
        root.transform.localScale = Vector3.one * PixelsToMeters;
    }

    /// <summary>판 안에 문구 한 줄(또는 한 덩어리)을 추가합니다. 앵커는 판 기준 0~1 비율입니다.</summary>
    public Text AddText(string name, string content, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.layer = uiLayer;
        go.transform.SetParent(root.transform, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        if (textMaterial != null)
            text.material = textMaterial;
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var r = text.rectTransform;
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return text;
    }

    public void SetVisible(bool visible)
    {
        if (root != null)
            root.SetActive(visible);
    }

    /// <summary>
    /// 카메라 정면 distance(m) 앞, verticalOffset(m)만큼 아래/위에 판을 둡니다.
    /// snap이 false면 sharpness 속도로 부드럽게 따라갑니다.
    /// </summary>
    public void Follow(Camera cam, float distance, float verticalOffset, bool snap, float sharpness = 6f)
    {
        if (root == null || cam == null)
            return;

        Transform view = cam.transform;
        Vector3 forward = view.forward;
        Vector3 targetPosition = view.position + forward * distance + view.up * verticalOffset;
        Quaternion targetRotation = Quaternion.LookRotation(targetPosition - view.position, view.up);
        float t = snap ? 1f : 1f - Mathf.Exp(-sharpness * Time.deltaTime);
        root.transform.SetPositionAndRotation(
            Vector3.Lerp(root.transform.position, targetPosition, t),
            Quaternion.Slerp(root.transform.rotation, targetRotation, t));
    }

    /// <summary>깊이 검사를 끈 UI 재질입니다. 관 안처럼 좁은 곳에서도 문구가 벽에 묻히지 않습니다.</summary>
    private static Material AlwaysOnTopMaterial
    {
        get
        {
            if (alwaysOnTopMaterial == null)
            {
                alwaysOnTopMaterial = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "WorldText_AlwaysOnTop" };
                alwaysOnTopMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            return alwaysOnTopMaterial;
        }
    }

    public void Destroy()
    {
        if (root != null)
            Object.Destroy(root);
    }
}
