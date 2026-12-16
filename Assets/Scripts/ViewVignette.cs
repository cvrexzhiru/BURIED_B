using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// step14: 평소에도 화면 가장자리를 아주 약하게 어둡게 해 좁은 관 안의 답답한 느낌을 냅니다.
/// - 후처리(Post Processing)를 쓰지 않고, 카메라 바로 앞의 반투명 그림 한 장으로 그립니다(Quest에서 화면 전체 후처리를 켜지 않기 위해).
///   ScreenFader와 같은 "Screen Space - Camera" 캔버스라 PC와 VR 양쪽 눈에 똑같이 보입니다.
/// - 깨어날 때·플레이 중에만 보이고, 타이틀·탈출·실패 화면에서는 천천히 사라집니다.
/// - 산소가 줄 때의 어두워짐(OxygenDeprivationEffect)은 그대로 위에 더해집니다.
/// 씬을 불러올 때 BuriedFx가 게임 흐름 오브젝트에 붙입니다(씬 변경 없음).
/// </summary>
[DisallowMultipleComponent]
public sealed class ViewVignette : MonoBehaviour
{
    [Tooltip("화면 모서리의 가장 어두운 정도(0~1). 아주 약하게.")]
    [SerializeField, Range(0f, 1f)] private float cornerDarkness = 0.42f;
    [Tooltip("가운데에서 이 비율(0~1.4, 1 = 화면 가장자리 가운데)부터 어두워지기 시작합니다.")]
    [SerializeField, Range(0f, 1.4f)] private float innerRadius = 0.55f;
    [SerializeField, Range(0.2f, 2f)] private float outerRadius = 1.25f;
    [Tooltip("나타나고 사라지는 시간(초)")]
    [SerializeField, Range(0.05f, 3f)] private float fadeTime = 1f;
    [Tooltip("캔버스 그리는 순서. ScreenFader(500)보다 작아야 눈꺼풀·검은 화면이 위에 그려집니다.")]
    [SerializeField] private int sortingOrder = 450;

    private GameFlowManager flow;
    private ScreenFader fader;
    private Canvas canvas;
    private Image image;
    private Texture2D texture;
    private float current;

    /// <summary>지금 보이는 세기(0~1, 자동 점검용)</summary>
    public float Visibility => current;
    public float CornerDarkness => cornerDarkness;

    private void Start()
    {
        flow = GetComponent<GameFlowManager>();
        if (flow == null)
            flow = FindAnyObjectByType<GameFlowManager>();
        fader = FindAnyObjectByType<ScreenFader>();
        Build();
    }

    private void OnDestroy()
    {
        if (canvas != null)
            Destroy(canvas.gameObject);
        if (texture != null)
            Destroy(texture);
    }

    private void LateUpdate()
    {
        if (image == null)
            return;

        Camera cam = fader != null && fader.TargetCamera != null ? fader.TargetCamera : Camera.main;
        if (cam != null && canvas.worldCamera != cam)
            canvas.worldCamera = cam;
        if (cam != null)
            canvas.planeDistance = cam.nearClipPlane + 0.008f;

        bool show = flow == null ||
                    flow.State == GameFlowManager.GameState.WakingUp ||
                    flow.State == GameFlowManager.GameState.Playing;
        current = Mathf.MoveTowards(current, show ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, fadeTime));
        image.color = new Color(1f, 1f, 1f, current);
        image.enabled = current > 0.001f;
    }

    private void Build()
    {
        texture = MakeTexture();
        var go = new GameObject("화면 가장자리 어둡게 (실행 중)", typeof(Canvas));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.sortingOrder = sortingOrder;
        Camera cam = fader != null && fader.TargetCamera != null ? fader.TargetCamera : Camera.main;
        canvas.worldCamera = cam;
        canvas.planeDistance = cam != null ? cam.nearClipPlane + 0.008f : 0.1f;

        var imageObject = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(go.transform, false);
        var rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        image = imageObject.GetComponent<Image>();
        image.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        image.raycastTarget = false;
        image.color = new Color(1f, 1f, 1f, 0f);
        image.enabled = false;
    }

    private Texture2D MakeTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ViewVignette",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01((r - innerRadius) / Mathf.Max(0.01f, outerRadius - innerRadius));
                t = t * t * (3f - 2f * t);
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(t * cornerDarkness) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
