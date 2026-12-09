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
/// 2) 버튼을 누르면 자물쇠 앞에 숫자 3자리 번호판이 나옵니다. 숫자마다 위·아래 화살표가 있습니다.
///    VR은 검지 끝으로 화살표를 누르고, PC는 번호판이 열리면 커서가 풀려 마우스로 화살표를 클릭합니다.
/// 3) 숫자가 비밀번호와 같아지면 자물쇠가 풀리고 바닥 뚜껑이 열린 뒤 안에 든 망치가 떨어집니다.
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
    [Tooltip("세 자리 숫자. 기본 119(위급할 때 거는 번호 — 산 채로 묻힌 사람이 가장 먼저 떠올릴 숫자).")]
    [SerializeField] private string code = "119";
    [Tooltip("번호판을 처음 열었을 때 숫자")]
    [SerializeField] private string startDigits = "000";

    [Header("손 대기")]
    [Tooltip("손(손목·손가락 끝)이 자물쇠에서 이 거리(m) 안이면 안내 문구가 나오고 버튼으로 번호판을 열 수 있습니다.")]
    [SerializeField, Range(0.03f, 0.3f)] private float approachDistance = 0.1f;

    [Header("번호판")]
    [Tooltip("자물쇠에서 플레이어 쪽으로 번호판을 띄우는 거리(m)")]
    [SerializeField, Range(0f, 0.3f)] private float panelTowardViewer = 0.08f;
    [Tooltip("시선 기준 위(+)로 번호판을 올리는 거리(m)")]
    [SerializeField, Range(-0.2f, 0.2f)] private float panelUpOffset = 0.02f;
    [Tooltip("PC: 번호판을 시선 정면 이 거리(m)에 띄웁니다.")]
    [SerializeField, Range(0.2f, 1f)] private float pcPanelDistance = 0.42f;
    [Tooltip("손가락 끝이 번호판 면에서 이 거리(m) 안으로 들어오면 눌린 것으로 봅니다.")]
    [SerializeField, Range(0.005f, 0.05f)] private float pokeDepth = 0.02f;
    [Tooltip("같은 손으로 다시 누를 수 있기까지의 시간(초)")]
    [SerializeField, Range(0.05f, 1f)] private float pokeCooldown = 0.25f;
    [Tooltip("번호가 맞은 뒤 번호판이 닫히고 통이 열리기까지 기다리는 시간(초)")]
    [SerializeField, Range(0f, 2f)] private float unlockDelay = 0.6f;
    [Tooltip("VR: 두 손이 번호판에서 이 거리(m)보다 1초 넘게 멀어지면 번호판을 닫습니다.")]
    [SerializeField, Range(0.15f, 1f)] private float closeDistance = 0.4f;
    [Tooltip("누를 때 컨트롤러 진동 세기(0이면 끔)")]
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.3f;

    [Header("문구 ({0}은 버튼 이름)")]
    [SerializeField, TextArea] private string approachVrKorean = "{0} 버튼을 눌러 자물쇠를 확인하세요";
    [SerializeField, TextArea] private string approachVrEnglish = "Press {0} to check the lock";
    [SerializeField, TextArea] private string approachPcKorean = "B 키를 눌러 자물쇠를 확인하세요";
    [SerializeField, TextArea] private string approachPcEnglish = "Press B to check the lock";
    [SerializeField, TextArea] private string panelVrKorean = "손가락으로 화살표를 눌러 번호를 맞추세요\n손을 멀리 떼면 닫힙니다";
    [SerializeField, TextArea] private string panelVrEnglish = "Tap the arrows to set the code\nMove your hand away to close";
    [SerializeField, TextArea] private string panelPcKorean = "마우스로 화살표를 클릭하세요\nB 키: 닫기";
    [SerializeField, TextArea] private string panelPcEnglish = "Click the arrows with the mouse\nB: close";
    [SerializeField] private string titleKorean = "비밀번호";
    [SerializeField] private string titleEnglish = "CODE";
    [SerializeField] private string openedKorean = "열렸다!";
    [SerializeField] private string openedEnglish = "OPEN";

    /// <summary>PC 번호판이 열려 있어 마우스 클릭을 번호판이 쓰는 중입니다(쥐기 클릭을 막는 데 씀).</summary>
    public static bool CapturesPcPointer { get; private set; }

    /// <summary>손이 자물쇠 근처거나 번호판이 열려 있어, 시뮬레이터 손 조작이 A/X 버튼을 쓰면 안 되는 상태입니다.</summary>
    public static bool SuppressSimulatorPrimaryButton { get; private set; }

    public event Action Unlocked;
    public bool IsUnlocked => state == PuzzleState.Unlocked || state == PuzzleState.Unlocking;

    // 번호판 배치(px, 1000px ≈ 1m)
    private static readonly Vector2 PanelSize = new Vector2(250f, 250f);
    private static readonly float[] ColumnX = { -72f, 0f, 72f };
    private static readonly Vector2 ArrowSize = new Vector2(56f, 38f);
    private static readonly Vector2 DigitSize = new Vector2(56f, 58f);
    private const float TitleY = 104f;
    private const float ArrowUpY = 62f;
    private const float DigitY = 10f;
    private const float ArrowDownY = -42f;
    private const float HelpY = -94f;
    private const float FingerCursorSize = 12f;

    private static readonly Color PanelColor = new Color(0.06f, 0.06f, 0.07f, 0.88f);
    private static readonly Color ArrowColor = new Color(0.32f, 0.33f, 0.36f, 1f);
    private static readonly Color ArrowHoverColor = new Color(0.55f, 0.56f, 0.6f, 1f);
    private static readonly Color ArrowPressColor = new Color(0.95f, 0.8f, 0.4f, 1f);
    private static readonly Color DigitBackColor = new Color(0.14f, 0.15f, 0.17f, 1f);
    private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.84f, 1f);
    private static readonly Color OpenedColor = new Color(0.45f, 0.95f, 0.55f, 1f);

    private sealed class ArrowButton
    {
        internal int column;
        internal int delta;
        internal Vector2 center;
        internal Image image;
        internal float flashUntil;
    }

    private sealed class HandProbe
    {
        internal XRNode node;
        internal Transform wrist;
        internal readonly List<Transform> points = new List<Transform>();
        internal Transform indexTip;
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
    private readonly List<ArrowButton> arrows = new List<ArrowButton>();
    private GameObject reticle;

    private InputAction leftPrimary;
    private InputAction rightPrimary;
    private InputAction keyboardKey;

    private bool fingerCursorPlaced;
    private bool pcCursorReleased;
    private float handsAwayTime;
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

    private void OnEnable()
    {
        leftPrimary = new InputAction("LockLeftPrimary", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
        rightPrimary = new InputAction("LockRightPrimary", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
        keyboardKey = new InputAction("LockKeyboard", InputActionType.Button, "<Keyboard>/b");
        leftPrimary.Enable();
        rightPrimary.Enable();
        keyboardKey.Enable();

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
        leftPrimary = rightPrimary = keyboardKey = null;

        if (tinCan != null)
            tinCan.onUnlockedAndOpened.RemoveListener(OnCanOpened);
        if (gameFlow != null)
            gameFlow.StateChanged -= OnGameStateChanged;

        CapturesPcPointer = false;
        SuppressSimulatorPrimaryButton = false;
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

        // 번호판을 여는 순간에만 A/X를 자물쇠가 씁니다. 번호판이 열린 뒤에는 시뮬레이터 손 내리기에 써도 됩니다.
        SuppressSimulatorPrimaryButton = state == PuzzleState.Locked && (leftNear || rightNear);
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
                // PC는 B 키로 닫고, VR은 손을 번호판에서 멀리 떼면 닫힙니다(A/X는 손가락 누르기와 헷갈리지 않게 쓰지 않음).
                if (!xr && (leftPressed || rightPressed || keyPressed))
                {
                    ClosePanel("B 키로 닫음");
                    break;
                }

                if (xr && UpdateHandsAway())
                {
                    ClosePanel("손을 뗌");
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
        Vector3 lockPosition = padlockCollider != null ? padlockCollider.bounds.center : transform.position;
        Vector3 up = cam != null ? cam.transform.up : Vector3.up;
        Vector3 toViewer = cam != null ? (cam.transform.position - lockPosition).normalized : -transform.forward;
        Vector3 position = lockPosition + toViewer * panelTowardViewer + up * panelUpOffset;
        Vector3 facing = cam != null ? position - cam.transform.position : -toViewer;
        if (!xr && cam != null)
        {
            // PC: 시점은 마우스를 풀면 돌릴 수 없으므로 작은 창처럼 시선 정면에 띄웁니다.
            position = cam.transform.position + cam.transform.forward * pcPanelDistance;
            facing = cam.transform.forward;
        }

        panel.Root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing, up));
        panel.SetVisible(true);
        state = PuzzleState.PanelOpen;
        leftProbe.armed = rightProbe.armed = false; // 손가락이 판 앞쪽에서 들어와야 눌립니다.
        handsAwayTime = 0f;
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

    private void ClosePanel(string reason)
    {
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
            hovered = UpdatePoke(leftProbe) ?? hovered;
            hovered = UpdatePoke(rightProbe) ?? hovered;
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
            Color color = arrow.flashUntil > now ? ArrowPressColor : arrow == hovered ? ArrowHoverColor : ArrowColor;
            arrow.image.color = color;
        }
    }

    /// <summary>검지 끝이 화살표 위에서 번호판 면에 닿으면 누릅니다. 손가락이 위에 떠 있으면 강조만 합니다.</summary>
    private ArrowButton UpdatePoke(HandProbe probe)
    {
        if (probe.indexTip == null || panel == null)
            return null;

        Vector3 local = panel.Root.transform.InverseTransformPoint(probe.indexTip.position); // px, z는 판 앞(-)/뒤(+)
        ArrowButton target = HitArrow(new Vector2(local.x, local.y), 8f);
        float depthPx = pokeDepth * 1000f;
        bool touching = target != null && local.z >= -depthPx && local.z < depthPx * 2.5f;

        // 손가락이 판 앞쪽(누름 깊이 밖)에 있으면 누를 준비가 됩니다. 판 뒤에서 빠져나올 때는 눌리지 않습니다.
        if (local.z < -depthPx)
            probe.armed = true;

        if (touching && probe.armed && Time.unscaledTime >= probe.nextPokeTime)
        {
            Press(target);
            probe.armed = false; // 한 번 누르면 손가락을 앞으로 뺐다가 다시 눌러야 합니다.
            probe.nextPokeTime = Time.unscaledTime + pokeCooldown;
            Haptic(probe.node);
        }

        // 손가락이 판 앞 12cm 안에 있으면 판 위에 손가락이 닿을 자리를 점으로 보여 줍니다.
        bool near = local.z > -depthPx * 6f && local.z < depthPx * 2.5f &&
                    Mathf.Abs(local.x) <= PanelSize.x * 0.5f && Mathf.Abs(local.y) <= PanelSize.y * 0.5f;
        if (near && fingerCursor != null && !fingerCursorPlaced)
        {
            fingerCursor.rectTransform.anchoredPosition = new Vector2(local.x, local.y);
            fingerCursor.color = touching ? ArrowPressColor : new Color(1f, 1f, 1f, 0.85f);
            fingerCursorPlaced = true;
        }

#if UNITY_EDITOR
        if (Time.unscaledTime >= nextPokeDiagnosticTime)
        {
            nextPokeDiagnosticTime = Time.unscaledTime + 1f;
            Debug.Log($"[자물쇠 진단] {probe.node} 검지 끝: 번호판 기준 좌우 {local.x * 0.1f:F1}cm, 위아래 {local.y * 0.1f:F1}cm, " +
                      $"앞(-)/뒤(+) {local.z * 0.1f:F1}cm, 화살표={(target != null ? $"{target.column + 1}번 {(target.delta > 0 ? "▲" : "▼")}" : "없음")}", this);
        }
#endif

        return near && target != null ? target : null;
    }

    /// <summary>VR: 두 손 검지 끝이 모두 번호판에서 closeDistance보다 멀리 1초 이상 있으면 true.</summary>
    private bool UpdateHandsAway()
    {
        if (panel == null)
            return false;

        Vector3 center = panel.Root.transform.position;
        bool leftFar = leftProbe.indexTip == null || Vector3.Distance(leftProbe.indexTip.position, center) > closeDistance;
        bool rightFar = rightProbe.indexTip == null || Vector3.Distance(rightProbe.indexTip.position, center) > closeDistance;
        handsAwayTime = leftFar && rightFar ? handsAwayTime + Time.unscaledDeltaTime : 0f;
        return handsAwayTime >= 1f;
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
        arrow.flashUntil = Time.unscaledTime + 0.15f;
        RefreshDigits();
        Debug.Log($"[자물쇠] {arrow.column + 1}번째 숫자 {(arrow.delta > 0 ? "▲" : "▼")} → {DigitsString()}", this);

        if (digits[0] == answer[0] && digits[1] == answer[1] && digits[2] == answer[2])
            StartCoroutine(UnlockRoutine());
    }

    private IEnumerator UnlockRoutine()
    {
        state = PuzzleState.Unlocking;
        CapturesPcPointer = false;
        SuppressSimulatorPrimaryButton = false;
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
        titleText = AddLabel("Title", new Vector2(0f, TitleY), new Vector2(PanelSize.x, 30f), 22, font);

        for (int column = 0; column < 3; column++)
        {
            float x = ColumnX[column];
            AddImage($"DigitBack{column}", new Vector2(x, DigitY), DigitSize, DigitBackColor);
            digitTexts[column] = AddLabel($"Digit{column}", new Vector2(x, DigitY), DigitSize, 40, font);
            arrows.Add(CreateArrow(column, +1, new Vector2(x, ArrowUpY), font));
            arrows.Add(CreateArrow(column, -1, new Vector2(x, ArrowDownY), font));
        }

        helpText = AddLabel("Help", new Vector2(0f, HelpY), new Vector2(PanelSize.x - 10f, 44f), 14, font);
        helpText.lineSpacing = 1.05f;
        fingerCursor = AddImage("FingerCursor", Vector2.zero, new Vector2(FingerCursorSize, FingerCursorSize), Color.white);
        fingerCursor.gameObject.SetActive(false);
        panel.SetVisible(false);
    }

    private ArrowButton CreateArrow(int column, int delta, Vector2 center, Font font)
    {
        Image image = AddImage($"Arrow{column}{(delta > 0 ? "Up" : "Down")}", center, ArrowSize, ArrowColor);
        Text label = AddLabel($"ArrowLabel{column}", center, ArrowSize, 22, font);
        label.text = delta > 0 ? "▲" : "▼";
        return new ArrowButton { column = column, delta = delta, center = center, image = image };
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

    private void Haptic(XRNode node)
    {
        if (hapticAmplitude <= 0f)
            return;
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
            device.SendHapticImpulse(0u, hapticAmplitude, 0.05f);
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
