using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// 양철통 번호 자물쇠 퍼즐입니다. 양철통(Hanging_RectTinCan) 루트에 붙입니다.
/// 1) 손을 자물쇠에 대면 안내 문구가 나옵니다(VR: A/X 버튼, PC: B 키).
/// 2) 버튼을 누르면 숫자 3자리 번호판이 나옵니다. 숫자마다 위·아래 화살표가 있습니다.
///    VR: 번호판은 가슴 앞(관 발쪽)에 뜹니다. 썸스틱 좌우로 자리를 고르고 A/X 버튼 ▲, B/Y 버튼 ▼로 숫자를 바꿉니다
///        (누르고 있으면 반복, 썸스틱 위아래도 됨). 썸스틱을 눌러 닫습니다. 손가락 누르기는 vrFingerPoke로 켤 수 있습니다(기본 끔).
///    PC: 번호판이 열리면 커서가 풀려 마우스로 화살표를 클릭합니다. B 키로 닫습니다.
/// 3) 숫자가 비밀번호와 같아지면 자물쇠가 풀리고 바닥 뚜껑이 열린 뒤 안에 든 망치가 떨어집니다.
/// 비밀번호는 codeSource(ShapeCodeClues)가 있으면 판마다 새로 만든 번호를 씁니다.
/// 세 자리를 모두 한 번 이상 바꾼 뒤 잠시(wrongCheckDelay) 그대로 두었는데 번호가 틀리면,
/// 번호판이 빨갛게 깜박이며 흔들리고 '덜컹' 소리와 짧은 진동 두 번으로 틀렸다고 알려 줍니다.
/// 판정은 손 보정(ControllerHandPoseBridge 32000)·쥐기(34000) 뒤에 하도록 LateUpdate에서 합니다.
/// </summary>
[DefaultExecutionOrder(34500)]
public sealed class CombinationLockPuzzle : MonoBehaviour
{
    private enum PuzzleState { Locked, PanelOpen, Unlocking, Unlocked }

    [Header("연결")]
    [Tooltip("양철통 열림 동작(팀원 스크립트). 비어 있으면 같은 오브젝트에서 찾습니다.")]
    [SerializeField] private HangingTinCanController tinCan;
    [Tooltip("손을 대는 판정에 쓰는 자물쇠 Collider(Combination_Padlock).")]
    [SerializeField] private Collider padlockCollider;
    [Tooltip("뚜껑이 열릴 때 꺼서 망치가 걸리지 않게 할 Collider(Bottom_Lid).")]
    [SerializeField] private Collider[] lidColliders = Array.Empty<Collider>();
    [Tooltip("통 안에 넣어 둔 망치. 뚜껑이 다 열리면 Reveal()로 나타나 떨어집니다.")]
    [SerializeField] private HammerObjective hammer;
    [SerializeField] private GameFlowManager gameFlow;
    [SerializeField] private HintPresenter hint;
    [SerializeField] private UiTextSettings textSettings;
    [Tooltip("손목 위치를 읽을 곳(VR·PC 공용). InputManager의 PcSimulatorHandControls.")]
    [SerializeField] private PcSimulatorHandControls handSource;
    [Tooltip("시점 카메라. 비어 있으면 MainCamera를 씁니다.")]
    [SerializeField] private ScreenFader screenFader;

    [Header("비밀번호")]
    [Tooltip("판마다 무작위 번호를 만드는 관 안 단서. 있으면 아래 code 대신 이 번호를 씁니다.")]
    [SerializeField] private ShapeCodeClues codeSource;
    [Tooltip("단서가 없을 때 쓰는 세 자리 숫자.")]
    [SerializeField] private string code = "119";
    [Tooltip("번호판을 처음 열었을 때 숫자")]
    [SerializeField] private string startDigits = "000";

    [Header("손 대기")]
    [Tooltip("손(손목·손가락 끝)이 자물쇠에서 이 거리(m) 안이면 안내 문구가 나오고 버튼으로 번호판을 열 수 있습니다.")]
    [SerializeField, Range(0.03f, 0.3f)] private float approachDistance = 0.1f;

    [Header("번호판")]
    [Tooltip("VR: 머리에서 관 발쪽으로 번호판을 띄우는 거리(m). 누운 자세에서 가슴 앞입니다.")]
    [SerializeField, Range(0.15f, 0.6f)] private float vrPanelForward = 0.32f;
    [Tooltip("VR: 눈높이에서 관 바닥 쪽으로 내리는 거리(m)")]
    [SerializeField, Range(-0.1f, 0.2f)] private float vrPanelDown = 0.07f;
    [Tooltip("VR: 번호판이 관 벽·뚜껑에서 떨어져 있어야 하는 여유(m)")]
    [SerializeField, Range(0f, 0.1f)] private float vrPanelWallMargin = 0.04f;
    [Tooltip("PC: 번호판을 시선 정면 이 거리(m)에 띄웁니다.")]
    [SerializeField, Range(0.2f, 1f)] private float pcPanelDistance = 0.42f;
    [Tooltip("VR: 손가락으로 화살표를 누르는 방식도 함께 씁니다(기본 끔, 버튼으로만 바꿈).")]
    [SerializeField] private bool vrFingerPoke;
    [Tooltip("손가락이 판 앞 이 거리(m)보다 멀리 있다가 들어와야 누를 준비가 됩니다.")]
    [SerializeField, Range(0.01f, 0.06f)] private float pokeArmDistance = 0.025f;
    [Tooltip("손가락 끝이 판 앞 이 거리(m) 안으로 들어오면 눌린 것으로 봅니다.")]
    [SerializeField, Range(0f, 0.03f)] private float pokeTouchDistance = 0.012f;
    [Tooltip("판을 뚫고 이 깊이(m)까지 들어가도 누른 것으로 봅니다(빠르게 찔러도 놓치지 않게).")]
    [SerializeField, Range(0.02f, 0.15f)] private float pokeThroughDepth = 0.08f;
    [Tooltip("화살표 둘레로 이만큼(m) 더 넓게 눌린 것으로 봅니다.")]
    [SerializeField, Range(0f, 0.03f)] private float pokeMargin = 0.015f;
    [Tooltip("같은 손으로 다시 누를 수 있기까지의 시간(초)")]
    [SerializeField, Range(0.05f, 1f)] private float pokeCooldown = 0.25f;
    [Tooltip("번호가 맞은 뒤 번호판이 닫히고 통이 열리기까지 기다리는 시간(초)")]
    [SerializeField, Range(0f, 2f)] private float unlockDelay = 0.6f;
    [Tooltip("VR 썸스틱: 이 값보다 기울이면 입력으로 봅니다.")]
    [SerializeField, Range(0.3f, 0.9f)] private float stickThreshold = 0.6f;
    [Tooltip("VR 버튼·썸스틱: 누르고(기울이고) 있을 때 처음 반복까지(초)")]
    [SerializeField, Range(0.1f, 1f)] private float stickRepeatDelay = 0.35f;
    [Tooltip("VR 썸스틱: 그 뒤 반복 간격(초)")]
    [SerializeField, Range(0.05f, 0.5f)] private float stickRepeatInterval = 0.15f;
    [Tooltip("누를 때 컨트롤러 진동 세기(0이면 끔)")]
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.5f;

    [Header("틀린 번호 알림")]
    [Tooltip("세 자리를 모두 바꾼 뒤 번호가 틀리면 알려 줍니다.")]
    [SerializeField] private bool wrongFeedback = true;
    [Tooltip("마지막으로 숫자를 바꾼 뒤 이 시간(초) 동안 그대로면 번호를 맞춰 봅니다.")]
    [SerializeField, Range(0.3f, 4f)] private float wrongCheckDelay = 1.5f;
    [Tooltip("빨갛게 깜박이며 흔들리는 시간(초)")]
    [SerializeField, Range(0.2f, 2f)] private float wrongFlashTime = 0.6f;
    [Tooltip("번호판이 좌우로 흔들리는 폭(m)")]
    [SerializeField, Range(0f, 0.03f)] private float wrongShakeDistance = 0.006f;
    [Tooltip("틀렸을 때 진동 세기(0이면 끔, VR만)")]
    [SerializeField, Range(0f, 1f)] private float wrongHaptic = 0.35f;
    [Tooltip("틀렸을 때 '덜컹' 소리 크기(0이면 끔)")]
    [SerializeField, Range(0f, 1f)] private float wrongSoundVolume = 0.6f;
    [Tooltip("비워 두면 실행할 때 자물쇠가 덜컹거리는 소리를 만들어 씁니다.")]
    [SerializeField] private AudioClip wrongClip;

    [Header("문구 ({0}은 버튼 이름)")]
    [SerializeField, TextArea] private string approachVrKorean = "{0} 버튼을 눌러 자물쇠를 확인하세요";
    [SerializeField, TextArea] private string approachVrEnglish = "Press {0} to check the lock";
    [SerializeField, TextArea] private string approachPcKorean = "B 키를 눌러 자물쇠를 확인하세요";
    [SerializeField, TextArea] private string approachPcEnglish = "Press B to check the lock";
    [SerializeField, TextArea] private string panelVrKorean = "썸스틱 좌우: 자리 고르기\nA/X: ▲   B/Y: ▼\n썸스틱 누르기: 닫기";
    [SerializeField, TextArea] private string panelVrEnglish = "Stick left/right: pick digit\nA/X: ▲   B/Y: ▼\nStick click: close";
    [SerializeField, TextArea] private string panelPcKorean = "마우스로 화살표를 클릭하세요\nB 키: 닫기";
    [SerializeField, TextArea] private string panelPcEnglish = "Click the arrows with the mouse\nB: close";
    [SerializeField] private string titleKorean = "비밀번호";
    [SerializeField] private string titleEnglish = "CODE";
    [SerializeField] private string openedKorean = "열렸다!";
    [SerializeField] private string openedEnglish = "OPEN";
    [SerializeField] private string wrongKorean = "틀렸다";
    [SerializeField] private string wrongEnglish = "WRONG";

    /// <summary>PC 번호판이 열려 있어 마우스 클릭을 번호판이 쓰는 중입니다(쥐기 클릭을 막는 데 씀).</summary>
    public static bool CapturesPcPointer { get; private set; }

    /// <summary>손이 자물쇠 근처거나 번호판이 열려 있어, 시뮬레이터 손 조작이 A/X 버튼을 쓰면 안 되는 상태입니다.</summary>
    public static bool SuppressSimulatorPrimaryButton { get; private set; }

    /// <summary>VR 번호판이 열려 썸스틱·B/Y 버튼을 번호 바꾸기에 쓰는 중입니다(시뮬레이터 손 조작이 쓰면 안 됨).</summary>
    public static bool SuppressSimulatorThumbstick { get; private set; }

    public event Action Unlocked;
    public bool IsUnlocked => state == PuzzleState.Unlocked || state == PuzzleState.Unlocking;
    /// <summary>번호판이 열려 있는 동안 true(통 흔들림이 멈춤)</summary>
    public bool IsPanelOpen => state == PuzzleState.PanelOpen;

    // 번호판 배치(px, 1000px ≈ 1m)
    private static readonly Vector2 PanelSize = new Vector2(290f, 300f);
    private static readonly float[] ColumnX = { -85f, 0f, 85f };
    private static readonly Vector2 ArrowSize = new Vector2(72f, 50f);
    private static readonly Vector2 DigitSize = new Vector2(72f, 64f);
    private const float TitleY = 126f;
    private const float ArrowUpY = 72f;
    private const float DigitY = 10f;
    private const float ArrowDownY = -52f;
    private const float HelpY = -114f;
    private const float FingerCursorSize = 12f;

    private static readonly Color PanelColor = new Color(0.06f, 0.06f, 0.07f, 0.88f);
    private static readonly Color ArrowColor = new Color(0.32f, 0.33f, 0.36f, 1f);
    private static readonly Color ArrowHoverColor = new Color(0.55f, 0.56f, 0.6f, 1f);
    private static readonly Color ArrowPressColor = new Color(0.95f, 0.8f, 0.4f, 1f);
    private static readonly Color DigitBackColor = new Color(0.14f, 0.15f, 0.17f, 1f);
    private static readonly Color DigitSelectedColor = new Color(0.36f, 0.3f, 0.16f, 1f);
    private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.84f, 1f);
    private static readonly Color OpenedColor = new Color(0.45f, 0.95f, 0.55f, 1f);
    private static readonly Color WrongColor = new Color(1f, 0.32f, 0.28f, 1f);

    private sealed class ArrowButton
    {
        internal int column;
        internal int delta;
        internal Vector2 center;
        internal Image image;
        internal Text label;
        internal float flashUntil;
    }

    private sealed class HandProbe
    {
        internal XRNode node;
        internal Transform wrist;
        internal readonly List<Transform> points = new List<Transform>();
        internal Transform indexTip;
        internal readonly List<Transform> pokePoints = new List<Transform>();
        internal bool armed;
        internal float nextPokeTime;
        internal bool resolved;
    }

    private PuzzleState state = PuzzleState.Locked;
    private readonly int[] digits = new int[3];
    private int[] answer = { 1, 1, 9 };

    private WorldTextPanel panel;
    private Text titleText;
    private Text helpText;
    private Image fingerCursor;
#if UNITY_EDITOR
    private float nextPokeDiagnosticTime;
#endif
    private readonly Text[] digitTexts = new Text[3];
    private readonly Image[] digitBacks = new Image[3];
    private int selectedColumn;
    private int stickDirection;
    private float nextStickRepeat;
    private bool stickHorizontalHeld;
    private bool buttonsWaitRelease;
    // 틀린 번호 알림
    private readonly bool[] touchedColumns = new bool[3];
    private bool wrongCheckPending;
    private float lastDigitChangeTime;
    private XRNode lastInputNode = XRNode.RightHand;
    private Coroutine wrongRoutine;
    private Vector3 wrongBasePosition;
    private AudioSource lockAudio;
    private readonly List<ArrowButton> arrows = new List<ArrowButton>();
    private GameObject reticle;

    private InputAction leftPrimary;
    private InputAction rightPrimary;
    private InputAction keyboardKey;
    private InputAction leftStick;
    private InputAction rightStick;
    private InputAction leftSecondary;
    private InputAction rightSecondary;
    private InputAction leftStickClick;
    private InputAction rightStickClick;

    private bool fingerCursorPlaced;
    private bool pcCursorReleased;
    private readonly HandProbe leftProbe = new HandProbe { node = XRNode.LeftHand };
    private readonly HandProbe rightProbe = new HandProbe { node = XRNode.RightHand };

    private string shownHintKey;
    private static readonly List<XRDisplaySubsystem> XrDisplays = new List<XRDisplaySubsystem>();

    private void Awake()
    {
        if (tinCan == null)
            tinCan = GetComponent<HangingTinCanController>();
        answer = ParseDigits(code, answer);
        int[] start = ParseDigits(startDigits, new[] { 0, 0, 0 });
        Array.Copy(start, digits, 3);
    }

    private void Start()
    {
        // 단서가 Awake에서 번호를 만들어 두므로 Start에서 받아 옵니다.
        if (codeSource != null)
            answer = ParseDigits(codeSource.Code, answer);
    }

    private void OnEnable()
    {
        leftPrimary = new InputAction("LockLeftPrimary", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
        rightPrimary = new InputAction("LockRightPrimary", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
        keyboardKey = new InputAction("LockKeyboard", InputActionType.Button, "<Keyboard>/b");
        leftStick = new InputAction("LockLeftStick", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
        rightStick = new InputAction("LockRightStick", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
        leftPrimary.Enable();
        rightPrimary.Enable();
        keyboardKey.Enable();
        leftStick.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        rightStick.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        leftSecondary = new InputAction("LockLeftSecondary", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
        rightSecondary = new InputAction("LockRightSecondary", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
        leftStickClick = new InputAction("LockLeftStickClick", InputActionType.Button, "<XRController>{LeftHand}/{Primary2DAxisClick}");
        rightStickClick = new InputAction("LockRightStickClick", InputActionType.Button, "<XRController>{RightHand}/{Primary2DAxisClick}");
        leftStickClick.AddBinding("<XRController>{LeftHand}/thumbstickClicked");
        rightStickClick.AddBinding("<XRController>{RightHand}/thumbstickClicked");
        leftStick.Enable();
        rightStick.Enable();
        leftSecondary.Enable();
        rightSecondary.Enable();
        leftStickClick.Enable();
        rightStickClick.Enable();

        if (tinCan != null)
            tinCan.onUnlockedAndOpened.AddListener(OnCanOpened);
        if (gameFlow != null)
            gameFlow.StateChanged += OnGameStateChanged;
    }

    private void OnDisable()
    {
        leftPrimary?.Dispose();
        rightPrimary?.Dispose();
        keyboardKey?.Dispose();
        leftStick?.Dispose();
        rightStick?.Dispose();
        leftSecondary?.Dispose();
        rightSecondary?.Dispose();
        leftStickClick?.Dispose();
        rightStickClick?.Dispose();
        leftPrimary = rightPrimary = keyboardKey = leftStick = rightStick = null;
        leftSecondary = rightSecondary = leftStickClick = rightStickClick = null;

        if (tinCan != null)
            tinCan.onUnlockedAndOpened.RemoveListener(OnCanOpened);
        if (gameFlow != null)
            gameFlow.StateChanged -= OnGameStateChanged;

        CapturesPcPointer = false;
        SuppressSimulatorPrimaryButton = false;
        SuppressSimulatorThumbstick = false;
    }

    private void OnDestroy()
    {
        panel?.Destroy();
        if (reticle != null)
            Destroy(reticle);
    }

    private bool IsPlaying => gameFlow == null || gameFlow.State == GameFlowManager.GameState.Playing;

    private void OnGameStateChanged(GameFlowManager.GameState newState)
    {
        if (newState != GameFlowManager.GameState.Playing && state == PuzzleState.PanelOpen)
            ClosePanel("게임 상태 변경");
        if (newState != GameFlowManager.GameState.Playing)
            SetHint(null);
    }

    private void LateUpdate()
    {
        bool xr = IsXrActive();
        ResolveProbe(leftProbe, handSource != null ? handSource.LeftHandPoseAnchor : null);
        ResolveProbe(rightProbe, handSource != null ? handSource.RightHandPoseAnchor : null);

        bool leftNear = IsHandNearLock(leftProbe);
        bool rightNear = IsHandNearLock(rightProbe);
        bool leftPressed = leftPrimary != null && leftPrimary.WasPressedThisFrame();
        bool rightPressed = rightPrimary != null && rightPrimary.WasPressedThisFrame();
        bool keyPressed = !xr && keyboardKey != null && keyboardKey.WasPressedThisFrame() && Application.isFocused;

        // A/X는 번호판을 열고 닫는 데 씁니다. 그동안 시뮬레이터 손 조작이 같은 버튼을 쓰지 않게 막습니다.
        SuppressSimulatorPrimaryButton = (state == PuzzleState.Locked && (leftNear || rightNear)) || state == PuzzleState.PanelOpen;
        SuppressSimulatorThumbstick = state == PuzzleState.PanelOpen && xr;
        CapturesPcPointer = state == PuzzleState.PanelOpen && !xr;

        switch (state)
        {
            case PuzzleState.Locked:
                if (!IsPlaying)
                    break;

                bool vrOpen = (leftPressed && leftNear) || (rightPressed && rightNear);
                bool pcOpen = (keyPressed || leftPressed || rightPressed) && (leftNear || rightNear) && !xr;
                if (vrOpen || pcOpen)
                {
                    OpenPanel(xr);
                    break;
                }

                if (leftNear || rightNear)
                    SetHint(xr ? "approachVr" : "approachPc", ButtonName(leftNear, rightNear));
                else
                    SetHint(null);
                break;

            case PuzzleState.PanelOpen:
                // PC는 B 키, VR은 썸스틱 누르기로 닫습니다(VR의 A/X·B/Y는 숫자 바꾸기).
                bool stickClicked = (leftStickClick != null && leftStickClick.WasPressedThisFrame()) ||
                                    (rightStickClick != null && rightStickClick.WasPressedThisFrame());
                if (xr ? stickClicked : (leftPressed || rightPressed || keyPressed))
                {
                    ClosePanel(xr ? "썸스틱 누르기로 닫음" : "B 키로 닫음");
                    break;
                }

                UpdatePanel(xr);
                break;
        }

        UpdateReticle(state == PuzzleState.PanelOpen && !xr && Cursor.lockState == CursorLockMode.Locked);
    }

    // ───────────── 손 위치 ─────────────

    private static void ResolveProbe(HandProbe probe, Transform wrist)
    {
        if (probe.resolved && probe.wrist == wrist)
            return;

        probe.resolved = true;
        probe.wrist = wrist;
        probe.points.Clear();
        probe.pokePoints.Clear();
        probe.indexTip = null;
        if (wrist == null)
            return;

        string side = wrist.name.EndsWith("_R", StringComparison.Ordinal) ? "_R" : "_L";
        probe.points.Add(wrist);
        foreach (string finger in new[] { "Index", "Middle", "Thumb", "Ring", "Pinky" })
        {
            Transform tip = FindDescendant(wrist, finger + "C" + side + "_end");
            Transform mid = FindDescendant(wrist, finger + "B" + side);
            if (tip != null)
                probe.points.Add(tip);
            if (mid != null)
                probe.points.Add(mid);
            if (finger == "Index")
                probe.indexTip = tip != null ? tip : mid;
            if (finger == "Index" || finger == "Middle")
            {
                // 검지가 방아쇠에 걸려 굽어 있어도 누를 수 있게 검지·중지 끝과 중간 마디를 모두 씁니다.
                if (tip != null)
                    probe.pokePoints.Add(tip);
                if (mid != null)
                    probe.pokePoints.Add(mid);
            }
        }
    }

    private bool IsHandNearLock(HandProbe probe)
    {
        if (padlockCollider == null || !padlockCollider.enabled || probe.wrist == null)
            return false;

        foreach (Transform point in probe.points)
        {
            if (point == null)
                continue;
            Vector3 p = point.position;
            if ((padlockCollider.ClosestPoint(p) - p).sqrMagnitude <= approachDistance * approachDistance)
                return true;
        }

        return false;
    }

    private static string ButtonName(bool leftNear, bool rightNear)
    {
        if (leftNear == rightNear)
            return "A/X";
        return rightNear ? "A" : "X";
    }

    // ───────────── 번호판 ─────────────

    private void OpenPanel(bool xr)
    {
        EnsurePanel();
        Camera cam = ViewCamera;
        Vector3 position;
        Quaternion rotation;
        if (!xr && cam != null)
        {
            // PC: 시점은 마우스를 풀면 돌릴 수 없으므로 작은 창처럼 시선 정면에 띄웁니다.
            position = cam.transform.position + cam.transform.forward * pcPanelDistance;
            rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
        }
        else
        {
            PlaceVrPanel(cam, out position, out rotation);
        }

        panel.Root.transform.SetPositionAndRotation(position, rotation);
        panel.SetVisible(true);
        state = PuzzleState.PanelOpen;
        leftProbe.armed = rightProbe.armed = false; // 손가락이 판 앞쪽에서 들어와야 눌립니다.
        selectedColumn = 0;
        stickDirection = 0;
        stickHorizontalHeld = true; // 여는 순간 기울어 있던 썸스틱은 한 번 놓은 뒤부터 씁니다.
        buttonsWaitRelease = true;  // 번호판을 연 A/X를 놓은 뒤부터 ▲로 씁니다.
        RefreshDigits();
        titleText.text = UiTextSettings.Pick(textSettings, titleKorean, titleEnglish);
        titleText.color = TextColor;
        // 안내는 번호판 아래에 적습니다(시야 아래 안내 문구와 겹치지 않게).
        string button = ButtonName(IsHandNearLock(leftProbe), IsHandNearLock(rightProbe));
        helpText.text = xr
            ? SafeFormat(UiTextSettings.Pick(textSettings, panelVrKorean, panelVrEnglish), button)
            : SafeFormat(UiTextSettings.Pick(textSettings, panelPcKorean, panelPcEnglish), button);
        helpText.gameObject.SetActive(true);
        SetHint(null);
        if (!xr)
        {
            // PC: 커서를 풀어 마우스로 화살표를 바로 누르게 합니다. 닫히면 다시 잠급니다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            pcCursorReleased = true;
        }
        Debug.Log($"[자물쇠] 번호판을 열었습니다({(xr ? "VR" : "PC")}). 현재 {DigitsString()}", this);
    }

    /// <summary>
    /// VR: 플레이어 가슴 앞(머리에서 관 발쪽)에 번호판을 띄웁니다. 관 안쪽에 들어오게 자르고,
    /// 판은 눈을 바라보며 위쪽은 시점의 위쪽에 맞춥니다.
    /// </summary>
    private void PlaceVrPanel(Camera cam, out Vector3 position, out Quaternion rotation)
    {
        BoxCollider area = handSource != null ? handSource.PlayArea : null;
        Transform areaTransform = area != null ? area.transform : null;
        Vector3 head = cam != null ? cam.transform.position : transform.position;
        Vector3 feet = areaTransform != null ? areaTransform.forward : Vector3.forward;
        Vector3 coffinUp = areaTransform != null ? areaTransform.up : Vector3.up;
        position = head + feet * vrPanelForward - coffinUp * vrPanelDown;

        if (area != null)
        {
            Vector3 local = areaTransform.InverseTransformPoint(position) - area.center;
            Vector3 scale = areaTransform.lossyScale;
            Vector3 half = area.size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
            {
                float margin = Mathf.Abs(scale[axis]) > 1e-4f ? vrPanelWallMargin / Mathf.Abs(scale[axis]) : 0f;
                float limit = Mathf.Max(0f, half[axis] - margin);
                local[axis] = Mathf.Clamp(local[axis], -limit, limit);
            }

            position = areaTransform.TransformPoint(local + area.center);
        }

        Vector3 facing = position - head;
        if (facing.sqrMagnitude < 1e-6f)
            facing = feet;
        // 판 위쪽은 시점의 위쪽에 맞춥니다(고개를 기울여도 똑바로 읽힘).
        Vector3 panelUp = Vector3.ProjectOnPlane(cam != null ? cam.transform.up : coffinUp, facing.normalized);
        if (panelUp.sqrMagnitude < 1e-6f)
            panelUp = Vector3.ProjectOnPlane(coffinUp, facing.normalized);
        rotation = Quaternion.LookRotation(facing.normalized, panelUp.normalized);
    }

    private void ClosePanel(string reason)
    {
        StopWrongFeedback();
        if (panel != null)
            panel.SetVisible(false);
        if (state == PuzzleState.PanelOpen)
            state = PuzzleState.Locked;
        SetHint(null);
        CapturesPcPointer = false;
        RestorePcCursor();
        Debug.Log($"[자물쇠] 번호판을 닫았습니다({reason}).", this);
    }

    private void UpdatePanel(bool xr)
    {
        if (!IsPlaying)
        {
            ClosePanel("플레이 중 아님");
            return;
        }

        ArrowButton hovered = null;
        fingerCursorPlaced = false;
        if (xr)
        {
            if (vrFingerPoke)
            {
                hovered = UpdatePoke(leftProbe) ?? hovered;
                hovered = UpdatePoke(rightProbe) ?? hovered;
            }

            UpdateThumbstick();
            if (state != PuzzleState.PanelOpen)
                return;
        }
        else
        {
            hovered = UpdatePcPointer();
        }

        if (fingerCursor != null)
            fingerCursor.gameObject.SetActive(fingerCursorPlaced);

        float now = Time.unscaledTime;
        foreach (ArrowButton arrow in arrows)
        {
            bool flashing = arrow.flashUntil > now;
            // VR은 고른 자리의 ▲▼를 밝게 보여 A/X·B/Y가 어느 숫자를 바꾸는지 알려 줍니다.
            bool highlighted = arrow == hovered || (xr && arrow.column == selectedColumn);
            Color color = flashing ? ArrowPressColor : highlighted ? ArrowHoverColor : ArrowColor;
            arrow.image.color = color;
            // 눌린 화살표는 잠깐 작아져 눌린 느낌을 줍니다.
            Vector3 scale = flashing ? Vector3.one * 0.88f : Vector3.one;
            arrow.image.rectTransform.localScale = scale;
            if (arrow.label != null)
                arrow.label.rectTransform.localScale = scale;
        }

        for (int i = 0; i < 3; i++)
        {
            if (digitBacks[i] != null)
                digitBacks[i].color = xr && i == selectedColumn ? DigitSelectedColor : DigitBackColor;
        }

        UpdateWrongCheck(xr);
    }

    /// <summary>
    /// 세 자리를 모두 한 번 이상 바꾼 뒤, 마지막 변경 후 wrongCheckDelay 동안 그대로인데 번호가 틀리면 알립니다.
    /// 한 번 알린 뒤에는 숫자를 다시 바꿔야 다음 확인을 합니다.
    /// </summary>
    private void UpdateWrongCheck(bool xr)
    {
        if (!wrongFeedback || !wrongCheckPending || state != PuzzleState.PanelOpen)
            return;
        if (!touchedColumns[0] || !touchedColumns[1] || !touchedColumns[2])
            return;
        if (Time.unscaledTime - lastDigitChangeTime < wrongCheckDelay)
            return;

        wrongCheckPending = false;
        if (IsAnswer())
            return;

        Debug.Log($"[자물쇠] 틀린 번호 {DigitsString()} — 번호판을 깜박입니다.", this);
        StopWrongFeedback();
        wrongRoutine = StartCoroutine(WrongRoutine(xr));
    }

    private IEnumerator WrongRoutine(bool xr)
    {
        Transform root = panel.Root.transform;
        wrongBasePosition = root.position;
        Vector3 basePosition = wrongBasePosition;
        Vector3 side = root.right;
        titleText.text = UiTextSettings.Pick(textSettings, wrongKorean, wrongEnglish);
        titleText.color = WrongColor;
        PlayWrongSound();
        if (xr && wrongHaptic > 0f)
            StartCoroutine(WrongHapticRoutine());

        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < wrongFlashTime && state == PuzzleState.PanelOpen)
        {
            float t = (Time.unscaledTime - start) / wrongFlashTime;
            // 0.15초 간격으로 빨강/원래 색을 오가며 깜박이고, 흔들림은 점점 잦아듭니다.
            bool red = Mathf.FloorToInt((Time.unscaledTime - start) / 0.15f) % 2 == 0;
            foreach (Text digitText in digitTexts)
            {
                if (digitText != null)
                    digitText.color = red ? WrongColor : TextColor;
            }

            root.position = basePosition + side * (Mathf.Sin(t * Mathf.PI * 10f) * wrongShakeDistance * (1f - t));
            yield return null;
        }

        root.position = basePosition;
        wrongRoutine = null;
        if (state == PuzzleState.PanelOpen)
            RestorePanelColors();
    }

    private IEnumerator WrongHapticRoutine()
    {
        Haptic(lastInputNode, wrongHaptic / Mathf.Max(0.01f, hapticAmplitude));
        yield return new WaitForSecondsRealtime(0.14f);
        Haptic(lastInputNode, wrongHaptic / Mathf.Max(0.01f, hapticAmplitude));
    }

    /// <summary>틀린 번호 알림을 멈추고 번호판 색을 되돌립니다(맞는 번호·닫기·숫자 변경 시).</summary>
    private void StopWrongFeedback()
    {
        if (wrongRoutine == null)
            return;
        StopCoroutine(wrongRoutine);
        wrongRoutine = null;
        if (panel != null)
            panel.Root.transform.position = wrongBasePosition; // 흔들리던 자리에서 원래 자리로
        if (state == PuzzleState.PanelOpen)
            RestorePanelColors();
    }

    private void RestorePanelColors()
    {
        if (titleText != null)
        {
            titleText.text = UiTextSettings.Pick(textSettings, titleKorean, titleEnglish);
            titleText.color = TextColor;
        }

        foreach (Text digitText in digitTexts)
        {
            if (digitText != null)
                digitText.color = TextColor;
        }
    }

    private bool IsAnswer() => digits[0] == answer[0] && digits[1] == answer[1] && digits[2] == answer[2];

    private void PlayWrongSound()
    {
        if (wrongSoundVolume <= 0f)
            return;
        if (wrongClip == null)
            wrongClip = MakeRattleClip();
        if (lockAudio == null)
        {
            lockAudio = gameObject.AddComponent<AudioSource>();
            lockAudio.playOnAwake = false;
            lockAudio.spatialBlend = 1f;
            lockAudio.minDistance = 0.3f;
            lockAudio.maxDistance = 4f;
            lockAudio.rolloffMode = AudioRolloffMode.Linear;
        }

        lockAudio.PlayOneShot(wrongClip, wrongSoundVolume);
    }

    /// <summary>쇠 자물쇠를 당겼을 때 걸리는 '덜컹' 두 번을 만듭니다(금속 울림 + 짧은 잡음).</summary>
    private static AudioClip MakeRattleClip()
    {
        const int rate = 44100;
        const float seconds = 0.38f;
        int count = Mathf.CeilToInt(seconds * rate);
        var data = new float[count];
        var random = new System.Random(37);
        float[] hitTimes = { 0f, 0.11f };
        float[] hitGains = { 1f, 0.7f };
        float[] freqs = { 190f, 520f, 1340f, 2410f };
        float[] amps = { 0.5f, 0.35f, 0.22f, 0.12f };
        float[] decays = { 28f, 40f, 60f, 80f };
        float low = 0f, max = 0f;
        for (int i = 0; i < count; i++)
        {
            float time = i / (float)rate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * 0.2f;
            float sample = 0f;
            for (int h = 0; h < hitTimes.Length; h++)
            {
                float t = time - hitTimes[h];
                if (t < 0f)
                    continue;
                float hit = low * 2.5f * Mathf.Exp(-t * 120f);
                for (int k = 0; k < freqs.Length; k++)
                    hit += amps[k] * Mathf.Sin(2f * Mathf.PI * freqs[k] * t + k) * Mathf.Exp(-t * decays[k]);
                sample += hit * hitGains[h] * Mathf.Clamp01(t / 0.002f);
            }

            data[i] = sample;
            max = Mathf.Max(max, Mathf.Abs(sample));
        }

        float gain = max > 0f ? 0.9f / max : 1f;
        for (int i = 0; i < count; i++)
            data[i] *= gain;

        AudioClip clip = AudioClip.Create("LockRattle_Generated", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>VR: 썸스틱 좌우로 자리를 고르고, A/X(▲)·B/Y(▼) 버튼이나 썸스틱 위아래로 숫자를 바꿉니다(누르고 있으면 반복).</summary>
    private void UpdateThumbstick()
    {
        Vector2 left = leftStick != null ? leftStick.ReadValue<Vector2>() : Vector2.zero;
        Vector2 right = rightStick != null ? rightStick.ReadValue<Vector2>() : Vector2.zero;
        Vector2 stick = left.sqrMagnitude >= right.sqrMagnitude ? left : right;
        XRNode node = left.sqrMagnitude >= right.sqrMagnitude ? XRNode.LeftHand : XRNode.RightHand;

        bool horizontal = Mathf.Abs(stick.x) > stickThreshold && Mathf.Abs(stick.x) > Mathf.Abs(stick.y);
        bool vertical = Mathf.Abs(stick.y) > stickThreshold && Mathf.Abs(stick.y) >= Mathf.Abs(stick.x);
        bool released = stick.magnitude < stickThreshold * 0.6f;

        if (horizontal)
        {
            if (!stickHorizontalHeld)
            {
                selectedColumn = Mathf.Clamp(selectedColumn + (stick.x > 0f ? 1 : -1), 0, 2);
                stickHorizontalHeld = true;
                Haptic(node, 0.25f);
            }
        }
        else if (released)
        {
            stickHorizontalHeld = false;
        }

        int direction = vertical && !stickHorizontalHeld ? (stick.y > 0f ? 1 : -1) : 0;

        bool upLeft = leftPrimary != null && leftPrimary.IsPressed();
        bool upRight = rightPrimary != null && rightPrimary.IsPressed();
        bool downLeft = leftSecondary != null && leftSecondary.IsPressed();
        bool downRight = rightSecondary != null && rightSecondary.IsPressed();
        if (buttonsWaitRelease)
        {
            if (!upLeft && !upRight && !downLeft && !downRight)
                buttonsWaitRelease = false;
        }
        else if (upLeft || upRight)
        {
            direction = 1;
            node = upLeft ? XRNode.LeftHand : XRNode.RightHand;
        }
        else if (downLeft || downRight)
        {
            direction = -1;
            node = downLeft ? XRNode.LeftHand : XRNode.RightHand;
        }

        float now = Time.unscaledTime;
        if (direction == 0)
        {
            stickDirection = 0;
            return;
        }

        if (direction != stickDirection)
        {
            stickDirection = direction;
            nextStickRepeat = now + stickRepeatDelay;
            PressColumn(selectedColumn, direction, node);
        }
        else if (now >= nextStickRepeat)
        {
            nextStickRepeat = now + stickRepeatInterval;
            PressColumn(selectedColumn, direction, node);
        }
    }

    private void PressColumn(int column, int delta, XRNode node)
    {
        foreach (ArrowButton arrow in arrows)
        {
            if (arrow.column == column && arrow.delta == delta)
            {
                lastInputNode = node;
                Press(arrow);
                Haptic(node);
                return;
            }
        }
    }

    /// <summary>
    /// 손가락(검지·중지 끝과 중간 마디) 가운데 화살표 위에서 판에 가장 깊이 들어간 점으로 누름을 판정합니다.
    /// 판 앞쪽 pokeArmDistance 밖에서 들어와 판 앞 pokeTouchDistance 안(판 뒤 pokeThroughDepth까지)에 닿으면 한 번 눌립니다.
    /// </summary>
    private ArrowButton UpdatePoke(HandProbe probe)
    {
        if (probe.pokePoints.Count == 0 || panel == null)
            return null;

        Transform root = panel.Root.transform;
        float armPx = pokeArmDistance * 1000f;
        float touchPx = pokeTouchDistance * 1000f;
        float throughPx = pokeThroughDepth * 1000f;
        float marginPx = pokeMargin * 1000f;

        ArrowButton target = null;
        Vector3 best = Vector3.zero;
        float bestDepth = float.NegativeInfinity;
        float frontMost = float.PositiveInfinity;
        Vector3 cursorPoint = Vector3.zero;
        bool cursorFound = false;
        foreach (Transform point in probe.pokePoints)
        {
            if (point == null)
                continue;
            Vector3 local = root.InverseTransformPoint(point.position); // px, z는 판 앞(-)/뒤(+)
            bool overPanel = Mathf.Abs(local.x) <= PanelSize.x * 0.5f && Mathf.Abs(local.y) <= PanelSize.y * 0.5f;
            if (overPanel)
                frontMost = Mathf.Min(frontMost, local.z);
            if (overPanel && local.z <= throughPx && (!cursorFound || local.z > cursorPoint.z))
            {
                cursorPoint = local;
                cursorFound = true;
            }

            if (local.z > throughPx)
                continue;
            ArrowButton hit = HitArrow(new Vector2(local.x, local.y), marginPx);
            if (hit != null && local.z > bestDepth)
            {
                bestDepth = local.z;
                best = local;
                target = hit;
            }
        }

        // 판 위에 있는 손가락 점이 모두 판 앞 armPx보다 멀리 있으면 누를 준비가 됩니다.
        // 판 위에 손가락이 없으면(옆으로 빠졌다 들어오면) 역시 준비 상태로 둡니다.
        if (frontMost < -armPx || float.IsPositiveInfinity(frontMost))
            probe.armed = true;

        bool touching = target != null && bestDepth >= -touchPx;
        if (touching && probe.armed && Time.unscaledTime >= probe.nextPokeTime)
        {
            Press(target);
            probe.armed = false; // 한 번 누르면 손가락을 앞으로 뺐다가 다시 눌러야 합니다.
            probe.nextPokeTime = Time.unscaledTime + pokeCooldown;
            lastInputNode = probe.node;
            Haptic(probe.node);
        }

        // 손가락이 판 앞 12cm 안에 있으면 판 위에 손가락이 닿을 자리를 점으로 보여 줍니다.
        bool near = cursorFound && cursorPoint.z > -120f;
        if (near && fingerCursor != null && !fingerCursorPlaced)
        {
            fingerCursor.rectTransform.anchoredPosition = new Vector2(cursorPoint.x, cursorPoint.y);
            fingerCursor.color = touching ? ArrowPressColor : new Color(1f, 1f, 1f, 0.85f);
            fingerCursorPlaced = true;
        }

#if UNITY_EDITOR
        if (Time.unscaledTime >= nextPokeDiagnosticTime && cursorFound)
        {
            nextPokeDiagnosticTime = Time.unscaledTime + 1f;
            Vector3 shown = target != null ? best : cursorPoint;
            Debug.Log($"[자물쇠 진단] {probe.node} 손가락: 번호판 기준 좌우 {shown.x * 0.1f:F1}cm, 위아래 {shown.y * 0.1f:F1}cm, " +
                      $"앞(-)/뒤(+) {shown.z * 0.1f:F1}cm, 준비={probe.armed}, " +
                      $"화살표={(target != null ? $"{target.column + 1}번 {(target.delta > 0 ? "▲" : "▼")}" : "없음")}", this);
        }
#endif

        return target != null && bestDepth > -120f ? target : null;
    }

    /// <summary>PC: 커서가 잠겨 있으면 화면 가운데, 아니면 마우스 위치로 번호판을 가리키고 왼쪽 클릭으로 누릅니다.</summary>
    private ArrowButton UpdatePcPointer()
    {
        Camera cam = ViewCamera;
        if (cam == null || panel == null)
            return null;

        Vector2 screen = Cursor.lockState == CursorLockMode.Locked || Mouse.current == null
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : Mouse.current.position.ReadValue();
        Ray ray = cam.ScreenPointToRay(screen);
        Transform root = panel.Root.transform;
        var plane = new Plane(root.forward, root.position);
        if (!plane.Raycast(ray, out float distance))
            return null;

        Vector3 local = root.InverseTransformPoint(ray.GetPoint(distance));
        ArrowButton target = HitArrow(new Vector2(local.x, local.y), 4f);
        if (target != null && Application.isFocused && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            Press(target);
        return target;
    }

    private ArrowButton HitArrow(Vector2 localPx, float marginPx)
    {
        foreach (ArrowButton arrow in arrows)
        {
            Vector2 d = localPx - arrow.center;
            if (Mathf.Abs(d.x) <= ArrowSize.x * 0.5f + marginPx && Mathf.Abs(d.y) <= ArrowSize.y * 0.5f + marginPx)
                return arrow;
        }

        return null;
    }

    private void Press(ArrowButton arrow)
    {
        if (state != PuzzleState.PanelOpen)
            return;

        digits[arrow.column] = (digits[arrow.column] + arrow.delta + 10) % 10;
        selectedColumn = arrow.column;
        touchedColumns[arrow.column] = true;
        wrongCheckPending = true;
        lastDigitChangeTime = Time.unscaledTime;
        StopWrongFeedback();
        arrow.flashUntil = Time.unscaledTime + 0.15f;
        RefreshDigits();
        Debug.Log($"[자물쇠] {arrow.column + 1}번째 숫자 {(arrow.delta > 0 ? "▲" : "▼")} → {DigitsString()}", this);

        if (IsAnswer())
            StartCoroutine(UnlockRoutine());
    }

    private IEnumerator UnlockRoutine()
    {
        StopWrongFeedback();
        wrongCheckPending = false;
        state = PuzzleState.Unlocking;
        CapturesPcPointer = false;
        SuppressSimulatorPrimaryButton = false;
        SuppressSimulatorThumbstick = false;
        foreach (Image back in digitBacks)
        {
            if (back != null)
                back.color = DigitBackColor;
        }
        titleText.text = UiTextSettings.Pick(textSettings, openedKorean, openedEnglish);
        titleText.color = OpenedColor;
        foreach (Text t in digitTexts)
            t.color = OpenedColor;
        helpText.gameObject.SetActive(false);
        if (fingerCursor != null)
            fingerCursor.gameObject.SetActive(false);
        SetHint(null);
        Haptic(XRNode.LeftHand);
        Haptic(XRNode.RightHand);
        Debug.Log($"[자물쇠] 비밀번호 {DigitsString()} 일치 — 자물쇠가 풀립니다.", this);

        yield return new WaitForSeconds(unlockDelay);

        panel.SetVisible(false);
        RestorePcCursor();
        foreach (Collider lid in lidColliders)
        {
            if (lid != null)
                lid.enabled = false;
        }

        if (padlockCollider != null)
            padlockCollider.enabled = true; // 떨어지는 자물쇠가 바닥에 걸리도록 그대로 둡니다.

        state = PuzzleState.Unlocked;
        Unlocked?.Invoke();

        if (tinCan != null)
            tinCan.UnlockAndOpen(); // 뚜껑이 다 열리면 OnCanOpened가 불립니다.
        else
            OnCanOpened();
    }

#if UNITY_EDITOR
    /// <summary>개발용(자동 점검 0 전체 한 판): 지금 정답 번호(관 안 단서에서 받은 번호)</summary>
    public string DevAnswer => $"{answer[0]}{answer[1]}{answer[2]}";
    /// <summary>개발용(자동 점검 0 전체 한 판): 단서 번호(ShapeCodeClues.Code). 연결이 없으면 빈 문자열</summary>
    public string DevClueCode => codeSource != null ? codeSource.Code : string.Empty;

    /// <summary>개발용(자동 점검 0 전체 한 판): 번호판에 정답을 넣은 것처럼 자물쇠를 풉니다(양철통 열림 → 망치 낙하).</summary>
    public void DevSolve()
    {
        if (IsUnlocked)
            return;
        EnsurePanel();
        Array.Copy(answer, digits, 3);
        RefreshDigits();
        StartCoroutine(UnlockRoutine());
    }
#endif

    private void OnCanOpened()
    {
        Debug.Log("[자물쇠] 양철통 뚜껑이 열렸습니다. 망치가 떨어집니다.", this);
        if (hammer != null)
            hammer.Reveal();
    }

    private void RefreshDigits()
    {
        for (int i = 0; i < 3; i++)
        {
            if (digitTexts[i] != null)
                digitTexts[i].text = digits[i].ToString();
        }
    }

    private void EnsurePanel()
    {
        if (panel != null)
            return;

        Font font = UiTextSettings.FontOf(textSettings);
        panel = new WorldTextPanel("CombinationLockPanel", font, PanelSize);
        AddImage("Background", Vector2.zero, PanelSize, PanelColor);
        titleText = AddLabel("Title", new Vector2(0f, TitleY), new Vector2(PanelSize.x, 30f), 24, font);

        for (int column = 0; column < 3; column++)
        {
            float x = ColumnX[column];
            digitBacks[column] = AddImage($"DigitBack{column}", new Vector2(x, DigitY), DigitSize, DigitBackColor);
            digitTexts[column] = AddLabel($"Digit{column}", new Vector2(x, DigitY), DigitSize, 46, font);
            arrows.Add(CreateArrow(column, +1, new Vector2(x, ArrowUpY), font));
            arrows.Add(CreateArrow(column, -1, new Vector2(x, ArrowDownY), font));
        }

        helpText = AddLabel("Help", new Vector2(0f, HelpY), new Vector2(PanelSize.x - 10f, 50f), 15, font);
        helpText.lineSpacing = 1.05f;
        fingerCursor = AddImage("FingerCursor", Vector2.zero, new Vector2(FingerCursorSize, FingerCursorSize), Color.white);
        fingerCursor.gameObject.SetActive(false);
        panel.SetVisible(false);
    }

    private ArrowButton CreateArrow(int column, int delta, Vector2 center, Font font)
    {
        Image image = AddImage($"Arrow{column}{(delta > 0 ? "Up" : "Down")}", center, ArrowSize, ArrowColor);
        Text label = AddLabel($"ArrowLabel{column}", center, ArrowSize, 28, font);
        label.text = delta > 0 ? "▲" : "▼";
        return new ArrowButton { column = column, delta = delta, center = center, image = image, label = label };
    }

    private Image AddImage(string objectName, Vector2 center, Vector2 size, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.layer = panel.Root.layer;
        go.transform.SetParent(panel.Root.transform, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        SetRect(image.rectTransform, center, size);
        return image;
    }

    private Text AddLabel(string objectName, Vector2 center, Vector2 size, int fontSize, Font font)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.layer = panel.Root.layer;
        go.transform.SetParent(panel.Root.transform, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = TextColor;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        SetRect(text.rectTransform, center, size);
        return text;
    }

    private static void SetRect(RectTransform rect, Vector2 center, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = center;
    }

    // ───────────── 안내 문구·PC 조준점 ─────────────

    private void SetHint(string key, string buttonName = "")
    {
        string fullKey = key == null ? null : key + buttonName;
        if (fullKey == shownHintKey)
            return;

        shownHintKey = fullKey;
        if (hint == null)
            return;

        if (key == null)
        {
            hint.Hide();
            return;
        }

        string korean, english;
        switch (key)
        {
            case "approachVr": korean = approachVrKorean; english = approachVrEnglish; break;
            case "approachPc": korean = approachPcKorean; english = approachPcEnglish; break;
            case "panelVr": korean = panelVrKorean; english = panelVrEnglish; break;
            default: korean = panelPcKorean; english = panelPcEnglish; break;
        }

        hint.Show(SafeFormat(korean, buttonName), SafeFormat(english, buttonName));
    }

    private static string SafeFormat(string template, string buttonName)
    {
        return string.IsNullOrEmpty(template) ? string.Empty : template.Replace("{0}", buttonName);
    }

    private void UpdateReticle(bool visible)
    {
        if (!visible)
        {
            if (reticle != null && reticle.activeSelf)
                reticle.SetActive(false);
            return;
        }

        if (reticle == null)
        {
            reticle = new GameObject("CombinationLockReticle", typeof(Canvas));
            var canvas = reticle.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
            dot.transform.SetParent(reticle.transform, false);
            var image = dot.GetComponent<Image>();
            image.color = new Color(1f, 0.92f, 0.6f, 0.9f);
            image.raycastTarget = false;
            SetRect(image.rectTransform, Vector2.zero, new Vector2(8f, 8f));
        }

        if (!reticle.activeSelf)
            reticle.SetActive(true);
    }

    private void RestorePcCursor()
    {
        if (!pcCursorReleased)
            return;
        pcCursorReleased = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ───────────── 도우미 ─────────────

    private Camera ViewCamera =>
        screenFader != null && screenFader.TargetCamera != null ? screenFader.TargetCamera : Camera.main;

    private string DigitsString() => $"{digits[0]}{digits[1]}{digits[2]}";

    private void Haptic(XRNode node, float amplitudeScale = 1f)
    {
        if (hapticAmplitude <= 0f)
            return;
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
            device.SendHapticImpulse(0u, hapticAmplitude * amplitudeScale, 0.08f);
    }

    private static bool IsXrActive()
    {
        SubsystemManager.GetSubsystems(XrDisplays);
        foreach (XRDisplaySubsystem display in XrDisplays)
        {
            if (display.running)
                return true;
        }

        return false;
    }

    private static int[] ParseDigits(string value, int[] fallback)
    {
        if (string.IsNullOrEmpty(value) || value.Length != 3)
            return fallback;
        var result = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (!char.IsDigit(value[i]))
                return fallback;
            result[i] = value[i] - '0';
        }

        return result;
    }

    private static Transform FindDescendant(Transform root, string childName)
    {
        foreach (Transform child in root)
        {
            if (child.name == childName)
                return child;
            Transform found = FindDescendant(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
