using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 게임 전체 흐름(시작 화면 → 깨어남 → 플레이 → 실패/탈출)을 관리합니다.
/// 단서·자물쇠·관 파괴 등 이후 단계는 <see cref="State"/>와 <see cref="StateChanged"/>를 기준으로 동작합니다.
/// </summary>
public sealed class GameFlowManager : MonoBehaviour
{
    public enum GameState
    {
        /// <summary>검은 화면에 시작 문구. 연료 멈춤, 라이터 잠금.</summary>
        Title,
        /// <summary>눈 뜨기 연출. 고개·손은 움직이고 라이터만 잠금.</summary>
        WakingUp,
        /// <summary>플레이. 연료 감소, 라이터 사용 가능.</summary>
        Playing,
        /// <summary>연료(=산소) 고갈로 암전.</summary>
        Failed,
        /// <summary>관을 부수고 탈출 (8단계에서 연결).</summary>
        Escaped
    }

    [Header("연결")]
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private EyeOpeningEffect eyeOpening;
    [SerializeField] private OxygenManager oxygenManager;
    [SerializeField] private LighterInteractionController lighterInteraction;
    [Tooltip("시작(및 실패 후 다시 시작) 입력. VG_XRI_Actions의 StartGame (Enter / 좌우 트리거).")]
    [SerializeField] private InputActionReference startAction;

    [Header("시작 문구")]
    [SerializeField] private string titleText = "BURIED";
    [SerializeField] private string promptText = "Pull the trigger to wake up\n(PC: Enter)";
    [Tooltip("시작 문구가 눈앞에 떠 있는 거리(m)입니다.")]
    [SerializeField, Range(0.5f, 3f)] private float promptDistance = 1.5f;
    [SerializeField] private Color textColor = new Color(0.85f, 0.82f, 0.75f, 1f);

    [Header("실패 후")]
    [Tooltip("암전이 시작된 뒤 다시 시작 입력을 받기까지 기다리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float restartDelay = 4f;

    [Header("개발용 (에디터에서만 적용)")]
    [Tooltip("켜면 에디터 Play 시 시작 화면과 눈 뜨기를 건너뛰고 바로 플레이합니다. 빌드에는 영향이 없습니다.")]
    [SerializeField] private bool devSkipIntroInEditor;

    public GameState State { get; private set; } = GameState.Title;
    public event Action<GameState> StateChanged;

    private GameObject promptRoot;
    private float failedTime;

    private void OnEnable()
    {
        if (startAction != null && startAction.action != null)
            startAction.action.performed += OnStartPressed;
        if (oxygenManager != null)
            oxygenManager.onDepleted.AddListener(OnOxygenDepleted);
    }

    private void OnDisable()
    {
        if (startAction != null && startAction.action != null)
            startAction.action.performed -= OnStartPressed;
        if (oxygenManager != null)
            oxygenManager.onDepleted.RemoveListener(OnOxygenDepleted);
    }

    private void Start()
    {
#if UNITY_EDITOR
        if (devSkipIntroInEditor)
        {
            Debug.Log("[게임 흐름] 개발용 옵션으로 시작 화면과 눈 뜨기를 건너뜁니다.", this);
            EnterPlaying();
            return;
        }
#endif
        EnterTitle();
    }

    private void LateUpdate()
    {
        if (promptRoot != null && promptRoot.activeSelf)
            FollowCamera();
    }

    /// <summary>8단계(관 파괴)에서 탈출 시 호출합니다.</summary>
    public void TriggerEscape()
    {
        if (State != GameState.Playing)
            return;

        SetLighterLocked(true);
        SetState(GameState.Escaped);
    }

    private void EnterTitle()
    {
        SetLighterLocked(true);
        if (screenFader != null)
        {
            screenFader.SetOpenness(1f);      // 검은 판은 치우고
            screenFader.SetWorldHidden(true); // 세상은 숨겨서 문구만 보이게 합니다.
        }

        ShowPrompt(true);
        SetState(GameState.Title);
    }

    private void OnStartPressed(InputAction.CallbackContext context)
    {
        if (State == GameState.Title)
        {
            StartCoroutine(WakeUpRoutine());
        }
        else if (State == GameState.Failed && Time.time - failedTime >= restartDelay)
        {
            Debug.Log("[게임 흐름] 다시 시작합니다.", this);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    private IEnumerator WakeUpRoutine()
    {
        SetState(GameState.WakingUp);
        ShowPrompt(false);

        if (screenFader != null)
        {
            screenFader.SetOpenness(0f);       // 먼저 완전히 감은 상태로 만든 뒤
            screenFader.SetWorldHidden(false); // 세상을 다시 그립니다.
        }

        if (eyeOpening != null && screenFader != null)
            yield return eyeOpening.Play(screenFader);
        else if (screenFader != null)
            yield return screenFader.FadeOpenness(1f, 2f);

        EnterPlaying();
    }

    private void EnterPlaying()
    {
        ShowPrompt(false);
        if (screenFader != null)
        {
            screenFader.SetWorldHidden(false);
            screenFader.SetOpenness(1f);
        }

        SetLighterLocked(false);
        if (oxygenManager != null)
            oxygenManager.StartDepletion();
        SetState(GameState.Playing);
    }

    private void OnOxygenDepleted()
    {
        if (State == GameState.Failed || State == GameState.Escaped)
            return;

        failedTime = Time.time;
        SetLighterLocked(true);
        SetState(GameState.Failed);
    }

    private void SetState(GameState next)
    {
        State = next;
        Debug.Log($"[게임 흐름] 상태: {next}", this);
        StateChanged?.Invoke(next);
    }

    private void SetLighterLocked(bool locked)
    {
        if (lighterInteraction != null)
            lighterInteraction.GrabLocked = locked;
    }

    private void ShowPrompt(bool visible)
    {
        if (visible && promptRoot == null)
            BuildPrompt();
        if (promptRoot != null)
        {
            promptRoot.SetActive(visible);
            if (visible)
                FollowCamera(snap: true);
        }
    }

    private void FollowCamera(bool snap = false)
    {
        Camera cam = screenFader != null && screenFader.TargetCamera != null ? screenFader.TargetCamera : Camera.main;
        if (cam == null)
            return;

        // 고개를 돌려도 문구가 시야 정면에 천천히 따라오게 합니다.
        Vector3 forward = cam.transform.forward;
        Vector3 targetPosition = cam.transform.position + forward * promptDistance;
        Quaternion targetRotation = Quaternion.LookRotation(forward, cam.transform.up);
        float t = snap ? 1f : 1f - Mathf.Exp(-6f * Time.deltaTime);
        promptRoot.transform.SetPositionAndRotation(
            Vector3.Lerp(promptRoot.transform.position, targetPosition, t),
            Quaternion.Slerp(promptRoot.transform.rotation, targetRotation, t));
    }

    private void BuildPrompt()
    {
        int uiLayer = LayerMask.NameToLayer("UI");
        promptRoot = new GameObject("StartPrompt", typeof(RectTransform), typeof(Canvas));
        promptRoot.layer = uiLayer;
        var canvas = promptRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = promptRoot.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1000f, 500f);
        // 1000px = 약 1m. promptDistance 1.5m에서 시야 중앙에 들어오는 크기입니다.
        promptRoot.transform.localScale = Vector3.one * 0.001f;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CreateText(promptRoot.transform, "Title", titleText, font, 140, new Vector2(0f, 0.45f), new Vector2(1f, 1f), uiLayer);
        CreateText(promptRoot.transform, "Prompt", promptText, font, 48, new Vector2(0f, 0f), new Vector2(1f, 0.45f), uiLayer);
    }

    private void CreateText(Transform parent, string name, string content, Font font, int size,
        Vector2 anchorMin, Vector2 anchorMax, int layer)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.layer = layer;
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = textColor;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var r = text.rectTransform;
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
