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
        /// <summary>관을 부수고 탈출. 연료 감소 멈춤, 흰 빛과 엔딩 문구.</summary>
        Escaped
    }

    [Header("연결")]
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private EyeOpeningEffect eyeOpening;
    [SerializeField] private OxygenManager oxygenManager;
    [SerializeField] private LighterInteractionController lighterInteraction;
    [Tooltip("시작(및 실패·탈출 후 다시 시작) 입력. VG_XRI_Actions의 StartGame (Enter / 좌우 트리거).")]
    [SerializeField] private InputActionReference startAction;
    [Tooltip("문구 언어와 폰트. 비어 있으면 영어와 기본 폰트를 씁니다.")]
    [SerializeField] private UiTextSettings textSettings;

    [Header("시작 문구")]
    [SerializeField] private string titleText = "BURIED";
    [SerializeField] private string promptText = "Pull the trigger to start\n(PC: Enter)";
    [SerializeField] private string promptTextKorean = "트리거를 당겨 시작\n(PC: Enter)";
    [Tooltip("시작 문구가 눈앞에 떠 있는 거리(m)입니다.")]
    [SerializeField, Range(0.5f, 3f)] private float promptDistance = 1.5f;
    [SerializeField] private Color textColor = new Color(0.85f, 0.82f, 0.75f, 1f);

    [Header("타이틀 메뉴")]
    [Tooltip("켜면 시작 화면이 '게임 시작 / 설정 / 종료' 메뉴가 되고, 끝난 뒤 타이틀 메뉴로 돌아갑니다. 끄면 예전처럼 트리거로 바로 시작합니다.")]
    [SerializeField] private bool useTitleMenu = true;
    [Tooltip("타이틀 메뉴. 비어 있으면 같은 오브젝트에서 찾고, 없으면 실행할 때 붙입니다.")]
    [SerializeField] private TitleMenu titleMenu;
    [Tooltip("산소가 다 떨어져 암전된 뒤 이 시간(초)이 지나면 저절로 타이틀로 돌아갑니다. 0이면 트리거를 눌러야 돌아갑니다.")]
    [SerializeField, Min(0f)] private float failAutoReturnDelay = 8f;
    [Tooltip("탈출 문구가 나온 뒤 이 시간(초)이 지나면 저절로 타이틀로 돌아갑니다. 0이면 트리거를 눌러야 돌아갑니다.")]
    [SerializeField, Min(0f)] private float escapeAutoReturnDelay = 20f;
    [SerializeField] private string returnPrompt = "Pull the trigger to return to title\n(PC: Enter)";
    [SerializeField] private string returnPromptKorean = "트리거를 당겨 타이틀로\n(PC: Enter)";

    [Header("실패 후")]
    [Tooltip("암전이 시작된 뒤(또는 탈출 문구가 나온 뒤) 다시 시작 입력을 받기까지 기다리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float restartDelay = 4f;

    [Header("탈출 엔딩")]
    [Tooltip("관이 부서진 뒤 화면을 덮는 빛의 색입니다.")]
    [SerializeField] private Color escapeFlashColor = new Color(1f, 0.97f, 0.9f, 1f);
    [Tooltip("빛이 화면을 다 덮을 때까지 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float escapeFlashDuration = 1.5f;
    [Tooltip("빛이 걷히며 엔딩 문구가 드러나는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float escapeRevealDuration = 1f;
    [SerializeField] private Color escapeBackgroundColor = new Color(0.95f, 0.94f, 0.9f, 1f);
    [SerializeField] private Color escapeTextColor = new Color(0.18f, 0.15f, 0.12f, 1f);
    [SerializeField] private string escapeTitle = "ESCAPED";
    [SerializeField] private string escapeTitleKorean = "탈출 성공";
    [SerializeField] private string escapePrompt = "Pull the trigger to play again\n(PC: Enter)";
    [SerializeField] private string escapePromptKorean = "트리거를 당겨 다시 시작\n(PC: Enter)";

    [Header("개발용 (에디터에서만 적용)")]
    [Tooltip("켜면 에디터 Play 시 시작 화면과 눈 뜨기를 건너뛰고 바로 플레이합니다. 빌드에는 영향이 없습니다.")]
    [SerializeField] private bool devSkipIntroInEditor;

    public GameState State { get; private set; } = GameState.Title;
    public event Action<GameState> StateChanged;

    private WorldTextPanel promptPanel;
    private Text titleLabel;
    private Text promptLabel;
    private float failedTime;
    private float restartAllowedTime = float.PositiveInfinity;

    private void Awake()
    {
        if (!useTitleMenu)
            return;

        if (titleMenu == null)
            titleMenu = GetComponent<TitleMenu>();
        if (titleMenu == null)
            titleMenu = gameObject.AddComponent<TitleMenu>(); // 씬을 바꾸지 않도록 실행할 때 붙입니다.
        titleMenu.Initialize(textSettings, GetViewCamera, titleText);
        titleMenu.StartRequested += OnMenuStartRequested;
    }

    private void OnDestroy()
    {
        if (titleMenu != null)
            titleMenu.StartRequested -= OnMenuStartRequested;
    }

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
        if (promptPanel != null && promptPanel.IsVisible)
            promptPanel.Follow(GetViewCamera(), promptDistance, 0f, snap: false);
    }

    /// <summary>관이 부서졌을 때 BreakableCoffin이 호출합니다. 플레이 중일 때만 탈출로 넘어갑니다.</summary>
    public void TriggerEscape()
    {
        if (State != GameState.Playing)
            return;

        SetLighterLocked(true);
        if (oxygenManager != null)
            oxygenManager.StopDepletion();
        SetState(GameState.Escaped);
        StartCoroutine(EscapeRoutine());
    }

    private IEnumerator EscapeRoutine()
    {
        if (screenFader != null)
            yield return screenFader.FadeFlash(escapeFlashColor, 1f, escapeFlashDuration);

        // 빛이 화면을 다 덮은 뒤 세상을 숨기고 밝은 배경 위에 엔딩 문구를 띄웁니다.
        if (screenFader != null)
            screenFader.SetWorldHidden(true, escapeBackgroundColor);

        ShowPrompt(true,
            UiTextSettings.Pick(textSettings, escapeTitleKorean, escapeTitle),
            string.Empty,
            escapeTextColor);

        if (screenFader != null)
            yield return screenFader.FadeFlash(escapeFlashColor, 0f, escapeRevealDuration);

        restartAllowedTime = Time.time + restartDelay;
        yield return new WaitForSeconds(restartDelay);

        if (State == GameState.Escaped && promptLabel != null)
        {
            promptLabel.text = UseMenu
                ? UiTextSettings.Pick(textSettings, returnPromptKorean, returnPrompt)
                : UiTextSettings.Pick(textSettings, escapePromptKorean, escapePrompt);
        }

        if (UseMenu && escapeAutoReturnDelay > 0f)
        {
            yield return new WaitForSeconds(escapeAutoReturnDelay);
            if (State == GameState.Escaped)
                Restart();
        }
    }

    private bool UseMenu => useTitleMenu && titleMenu != null;

    private void EnterTitle()
    {
        SetLighterLocked(true);
        if (screenFader != null)
        {
            screenFader.SetOpenness(1f);      // 검은 판은 치우고
            screenFader.SetWorldHidden(true); // 세상은 숨겨서 문구만 보이게 합니다.
        }

        if (UseMenu)
        {
            ShowPrompt(false);
            titleMenu.Show();
        }
        else
        {
            ShowPrompt(true, titleText, UiTextSettings.Pick(textSettings, promptTextKorean, promptText), textColor);
        }

        SetState(GameState.Title);
    }

    private void OnMenuStartRequested()
    {
        if (State == GameState.Title)
            StartCoroutine(WakeUpRoutine());
    }

    private void OnStartPressed(InputAction.CallbackContext context)
    {
        if (State == GameState.Title)
        {
            // 타이틀 메뉴가 있으면 메뉴의 "게임 시작"으로만 시작합니다(트리거는 메뉴 선택으로 씀).
            if (!UseMenu)
                StartCoroutine(WakeUpRoutine());
        }
        else if (State == GameState.Failed && Time.time - failedTime >= restartDelay)
        {
            Restart();
        }
        else if (State == GameState.Escaped && Time.time >= restartAllowedTime)
        {
            Restart();
        }
    }

    /// <summary>씬을 다시 불러옵니다. 다시 불러오면 Title 상태(타이틀 메뉴)부터 시작합니다.</summary>
    private void Restart()
    {
        Debug.Log(UseMenu ? "[게임 흐름] 타이틀로 돌아갑니다." : "[게임 흐름] 다시 시작합니다.", this);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private IEnumerator FailAutoReturnRoutine()
    {
        yield return new WaitForSeconds(failAutoReturnDelay);
        if (State == GameState.Failed)
            Restart();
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
        if (UseMenu && failAutoReturnDelay > 0f)
            StartCoroutine(FailAutoReturnRoutine());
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

    private Camera GetViewCamera()
    {
        return screenFader != null && screenFader.TargetCamera != null ? screenFader.TargetCamera : Camera.main;
    }

    private void ShowPrompt(bool visible, string title = null, string prompt = null, Color? color = null)
    {
        if (visible && promptPanel == null)
            BuildPrompt();
        if (promptPanel == null)
            return;

        if (visible)
        {
            Color c = color ?? textColor;
            if (titleLabel != null)
            {
                titleLabel.text = title ?? string.Empty;
                titleLabel.color = c;
            }

            if (promptLabel != null)
            {
                promptLabel.text = prompt ?? string.Empty;
                promptLabel.color = c;
            }
        }

        promptPanel.SetVisible(visible);
        if (visible)
            promptPanel.Follow(GetViewCamera(), promptDistance, 0f, snap: true);
    }

    private void BuildPrompt()
    {
        // 1000px = 약 1m. promptDistance 1.5m에서 시야 중앙에 들어오는 크기입니다.
        promptPanel = new WorldTextPanel("StartPrompt", UiTextSettings.FontOf(textSettings), new Vector2(1000f, 500f));
        titleLabel = promptPanel.AddText("Title", titleText, 140, new Vector2(0f, 0.45f), new Vector2(1f, 1f), textColor);
        promptLabel = promptPanel.AddText("Prompt", promptText, 48, new Vector2(0f, 0f), new Vector2(1f, 0.45f), textColor);
    }
}
