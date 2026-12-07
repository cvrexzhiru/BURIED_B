using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이 중 시야 아래쪽에 짧은 안내 문구를 띄웁니다(예: 망치로 관 뚜껑을 내리치라는 안내).
/// 실행 중에 World Space 판을 만들어 고개를 천천히 따라오게 하므로 PC와 VR 양쪽에서 보입니다.
/// 단서·자물쇠 단계에서도 같은 컴포넌트로 문구를 띄울 수 있습니다.
/// </summary>
public sealed class HintPresenter : MonoBehaviour
{
    [Header("연결")]
    [Tooltip("문구 언어와 폰트. 비어 있으면 영어와 기본 폰트를 씁니다.")]
    [SerializeField] private UiTextSettings textSettings;
    [Tooltip("문구가 따라갈 카메라를 찾는 데 씁니다. 비어 있으면 MainCamera를 씁니다.")]
    [SerializeField] private ScreenFader screenFader;

    [Header("표시")]
    [Tooltip("눈에서 문구까지의 거리(m)입니다. 관 안이 좁아 멀리 두면 뚜껑 너머가 되므로, 문구는 항상 맨 앞에 그리고 거리는 가깝게 둡니다.")]
    [SerializeField, Range(0.3f, 3f)] private float viewDistance = 0.6f;
    [Tooltip("시선 중앙에서 위(+)/아래(-)로 떨어진 거리(m)입니다. 관 뚜껑을 보는 시야를 가리지 않도록 아래로 둡니다.")]
    [SerializeField, Range(-1f, 1f)] private float viewVerticalOffset = -0.14f;
    [Tooltip("글자 크기(px). 1000px이 약 1m입니다.")]
    [SerializeField, Range(10, 120)] private int textSize = 26;
    [SerializeField] private Color textColor = new Color(0.92f, 0.88f, 0.78f, 1f);
    [Tooltip("고개를 따라오는 빠르기입니다. 작을수록 천천히 따라옵니다.")]
    [SerializeField, Range(0.5f, 20f)] private float followSharpness = 3f;
    [Tooltip("나타나고 사라지는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float fadeTime = 0.4f;

    private WorldTextPanel panel;
    private Text label;
    private Coroutine running;
    private float alpha;

    public bool IsShowing => panel != null && panel.IsVisible && alpha > 0f;

    /// <summary>
    /// 문구를 띄웁니다. duration이 0 이하면 Hide()를 부를 때까지 계속 보입니다.
    /// delay(초)만큼 기다렸다가 나타납니다.
    /// </summary>
    public void Show(string korean, string english, float duration = 0f, float delay = 0f)
    {
        if (running != null)
            StopCoroutine(running);
        running = StartCoroutine(ShowRoutine(UiTextSettings.Pick(textSettings, korean, english), duration, delay));
    }

    /// <summary>문구를 서서히 숨깁니다. 이미 숨겨져 있으면 아무것도 하지 않습니다.</summary>
    public void Hide()
    {
        if (running != null)
        {
            StopCoroutine(running);
            running = null;
        }

        if (panel == null || !panel.IsVisible)
            return;

        running = StartCoroutine(FadeOutRoutine());
    }

    private IEnumerator ShowRoutine(string content, float duration, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        EnsurePanel();
        label.text = content;
        bool wasVisible = panel.IsVisible && alpha > 0f;
        panel.SetVisible(true);
        if (!wasVisible)
            panel.Follow(GetViewCamera(), viewDistance, viewVerticalOffset, snap: true);

        yield return FadeTo(1f);

        if (duration > 0f)
        {
            yield return new WaitForSeconds(duration);
            yield return FadeTo(0f);
            panel.SetVisible(false);
        }

        running = null;
    }

    private IEnumerator FadeOutRoutine()
    {
        yield return FadeTo(0f);
        panel.SetVisible(false);
        running = null;
    }

    private IEnumerator FadeTo(float target)
    {
        float start = alpha;
        float t = 0f;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            SetAlpha(Mathf.Lerp(start, target, t / fadeTime));
            yield return null;
        }

        SetAlpha(target);
    }

    private void SetAlpha(float value)
    {
        alpha = Mathf.Clamp01(value);
        if (label != null)
            label.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * alpha);
    }

    private void LateUpdate()
    {
        if (panel != null && panel.IsVisible)
            panel.Follow(GetViewCamera(), viewDistance, viewVerticalOffset, snap: false, sharpness: followSharpness);
    }

    private void EnsurePanel()
    {
        if (panel != null)
            return;

        panel = new WorldTextPanel("HintPanel", UiTextSettings.FontOf(textSettings), new Vector2(800f, 160f), alwaysOnTop: true);
        label = panel.AddText("Hint", string.Empty, textSize, Vector2.zero, Vector2.one, textColor);
        label.lineSpacing = 1.1f;
        // 밝은 관 안쪽이나 불빛 위에서도 읽히도록 얇은 그림자를 넣습니다.
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        SetAlpha(0f);
        panel.SetVisible(false);
    }

    private Camera GetViewCamera()
    {
        return screenFader != null && screenFader.TargetCamera != null ? screenFader.TargetCamera : Camera.main;
    }

    private void OnDestroy()
    {
        panel?.Destroy();
    }
}
