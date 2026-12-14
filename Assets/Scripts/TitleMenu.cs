using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 타이틀 메뉴(게임 시작 / 설정 / 종료)를 실행 중에 만들어 보여 줍니다. GameFlowManager가 Title 상태에서 켭니다.
/// 설정에서는 전체 음량만 조절하고, 종료는 한 번 더 확인합니다.
/// VR: 썸스틱 위아래 = 고르기, 좌우 = 음량, 트리거 또는 A/X = 선택, B/Y = 뒤로.
/// PC: ↑↓ = 고르기, ←→ = 음량, Enter = 선택, Backspace = 뒤로.
/// 씬에 붙이지 않아도 GameFlowManager가 실행할 때 붙입니다. 값을 바꾸고 싶으면 GameFlow 오브젝트에 직접 붙여 조절합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class TitleMenu : MonoBehaviour
{
    private enum View
    {
        Main,
        Settings,
        QuitConfirm
    }

    private const int RowCount = 3;
    private const float VolumeStep = 0.1f;

    /// <summary>메뉴가 떠 있는 동안 true입니다. PC·Meta XR Simulator 손 조작이 메뉴 키(방향키·썸스틱·버튼)로 손을 옮기지 않게 합니다.</summary>
    public static bool BlocksHandInput { get; private set; }

    /// <summary>"게임 시작"을 눌렀을 때 GameFlowManager에 알립니다.</summary>
    public event Action StartRequested;

    [Header("표시")]
    [Tooltip("메뉴 판이 눈앞에 떠 있는 거리(m)입니다.")]
    [SerializeField, Range(0.5f, 3f)] private float distance = 1.5f;
    [Tooltip("메뉴 판이 고개를 따라오는 빠르기입니다. 클수록 빨리 따라옵니다.")]
    [SerializeField, Range(1f, 20f)] private float followSharpness = 6f;
    [SerializeField] private Color textColor = new Color(0.85f, 0.82f, 0.75f, 1f);
    [SerializeField] private Color selectedTextColor = new Color(0.1f, 0.08f, 0.05f, 1f);
    [SerializeField] private Color buttonColor = new Color(1f, 1f, 1f, 0.08f);
    [SerializeField] private Color selectedButtonColor = new Color(0.85f, 0.7f, 0.3f, 0.95f);

    [Header("입력")]
    [Tooltip("썸스틱을 이만큼 넘게 기울이면 한 칸 움직입니다(0~1).")]
    [SerializeField, Range(0.2f, 0.95f)] private float stickThreshold = 0.6f;
    [Tooltip("메뉴가 뜬 뒤 이 시간(초) 동안은 입력을 받지 않습니다. 이전 화면에서 누른 트리거가 그대로 선택되지 않게 합니다.")]
    [SerializeField, Min(0f)] private float inputDelay = 0.5f;
    [Tooltip("고르기·선택 때 컨트롤러 진동 세기입니다. 0이면 진동하지 않습니다.")]
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.25f;

    [Header("소리")]
    [Tooltip("고르기·선택·음량 바꿀 때 나는 '톡' 소리 크기입니다(전체 음량이 함께 곱해짐).")]
    [SerializeField, Range(0f, 1f)] private float clickVolume = 0.5f;

    [Header("문구")]
    [SerializeField] private string startKorean = "게임 시작";
    [SerializeField] private string startEnglish = "Start Game";
    [SerializeField] private string settingsKorean = "설정";
    [SerializeField] private string settingsEnglish = "Settings";
    [SerializeField] private string quitKorean = "종료";
    [SerializeField] private string quitEnglish = "Quit";
    [SerializeField] private string volumeKorean = "음량";
    [SerializeField] private string volumeEnglish = "Volume";
    [SerializeField] private string backKorean = "뒤로";
    [SerializeField] private string backEnglish = "Back";
    [SerializeField] private string quitQuestionKorean = "게임을 종료할까요?";
    [SerializeField] private string quitQuestionEnglish = "Quit the game?";
    [SerializeField] private string yesKorean = "예";
    [SerializeField] private string yesEnglish = "Yes";
    [SerializeField] private string noKorean = "아니오";
    [SerializeField] private string noEnglish = "No";
    [SerializeField] private string vrHintKorean = "썸스틱: 고르기 · 트리거/A: 선택 · B: 뒤로";
    [SerializeField] private string vrHintEnglish = "Stick: move · Trigger/A: select · B: back";
    [SerializeField] private string pcHintKorean = "↑↓: 고르기 · ←→: 음량 · Enter: 선택 · Backspace: 뒤로";
    [SerializeField] private string pcHintEnglish = "↑↓: move · ←→: volume · Enter: select · Backspace: back";

    private UiTextSettings textSettings;
    private Func<Camera> cameraGetter;
    private string titleText = "BURIED";

    private WorldTextPanel panel;
    private Text headerLabel;
    private Text hintLabel;
    private readonly Image[] rowImages = new Image[RowCount];
    private readonly Text[] rowLabels = new Text[RowCount];

    private View view = View.Main;
    private int selected;
    private int rowsInView;
    private float inputReadyTime;
    private bool verticalHeld;
    private bool horizontalHeld;
    private UnityEngine.XR.XRNode lastNode = UnityEngine.XR.XRNode.RightHand;

    private InputAction leftStick;
    private InputAction rightStick;
    private InputAction confirmAction;
    private InputAction backAction;

    private AudioSource clickSource;
    private static AudioClip clickClip;
    private static readonly System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem> XrDisplays =
        new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();

    public bool IsVisible => panel != null && panel.IsVisible;

    /// <summary>GameFlowManager가 Awake에서 부릅니다. 문구 설정, 시점 카메라, 제목을 넘겨받습니다.</summary>
    public void Initialize(UiTextSettings settings, Func<Camera> viewCamera, string title)
    {
        textSettings = settings;
        cameraGetter = viewCamera;
        if (!string.IsNullOrEmpty(title))
            titleText = title;
    }

    public void Show()
    {
        if (panel == null)
            BuildPanel();

        SetView(View.Main, 0);
        panel.SetVisible(true);
        Camera cam = GetCamera();
        if (cam != null)
            panel.Follow(cam, distance, 0f, snap: true);

        inputReadyTime = Time.unscaledTime + inputDelay;
        verticalHeld = true;   // 이전 화면에서 기울인 썸스틱이 바로 움직이지 않도록, 한 번 놓은 뒤부터 받습니다.
        horizontalHeld = true;
        BlocksHandInput = true;
        Debug.Log("[타이틀] 메뉴를 표시합니다.", this);
    }

    public void Hide()
    {
        if (panel != null)
            panel.SetVisible(false);
        BlocksHandInput = false;
    }

    private void OnEnable()
    {
        leftStick = new InputAction("TitleLeftStick", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
        leftStick.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        rightStick = new InputAction("TitleRightStick", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
        rightStick.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");

        confirmAction = new InputAction("TitleConfirm", InputActionType.Button);
        confirmAction.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        confirmAction.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        confirmAction.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        confirmAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        confirmAction.AddBinding("<Keyboard>/enter");
        confirmAction.AddBinding("<Keyboard>/numpadEnter");

        backAction = new InputAction("TitleBack", InputActionType.Button);
        backAction.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
        backAction.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        backAction.AddBinding("<Keyboard>/backspace");

        leftStick.Enable();
        rightStick.Enable();
        confirmAction.Enable();
        backAction.Enable();
    }

    private void OnDisable()
    {
        leftStick?.Dispose();
        rightStick?.Dispose();
        confirmAction?.Dispose();
        backAction?.Dispose();
        leftStick = rightStick = confirmAction = backAction = null;
        BlocksHandInput = false;
    }

    private void OnDestroy()
    {
        panel?.Destroy();
        BlocksHandInput = false;
    }

    private void LateUpdate()
    {
        if (!IsVisible)
            return;

        Camera cam = GetCamera();
        if (cam != null)
            panel.Follow(cam, distance, 0f, snap: false, sharpness: followSharpness);

        // VR 컨트롤러(Meta XR Simulator 포함)는 Unity 창에 포커스가 없어도 받습니다. 키보드만 포커스를 확인합니다.
        if (Time.unscaledTime < inputReadyTime)
            return;

        HandleInput();
    }

    private void HandleInput()
    {
        Keyboard keyboard = Application.isFocused ? Keyboard.current : null;

        // 썸스틱: 두 손 중 더 많이 기울인 쪽을 씁니다.
        Vector2 left = leftStick != null ? leftStick.ReadValue<Vector2>() : Vector2.zero;
        Vector2 right = rightStick != null ? rightStick.ReadValue<Vector2>() : Vector2.zero;
        bool useLeft = left.sqrMagnitude >= right.sqrMagnitude;
        Vector2 stick = useLeft ? left : right;
        UnityEngine.XR.XRNode stickNode = useLeft ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;

        int vertical = 0;
        int horizontal = 0;

        bool stickVertical = Mathf.Abs(stick.y) > stickThreshold && Mathf.Abs(stick.y) >= Mathf.Abs(stick.x);
        bool stickHorizontal = Mathf.Abs(stick.x) > stickThreshold && Mathf.Abs(stick.x) > Mathf.Abs(stick.y);
        if (stickVertical)
        {
            if (!verticalHeld)
            {
                vertical = stick.y > 0f ? -1 : 1; // 위로 기울이면 위 칸
                lastNode = stickNode;
            }
            verticalHeld = true;
        }
        else if (Mathf.Abs(stick.y) < stickThreshold * 0.6f)
        {
            verticalHeld = false;
        }

        if (stickHorizontal)
        {
            if (!horizontalHeld)
            {
                horizontal = stick.x > 0f ? 1 : -1;
                lastNode = stickNode;
            }
            horizontalHeld = true;
        }
        else if (Mathf.Abs(stick.x) < stickThreshold * 0.6f)
        {
            horizontalHeld = false;
        }

        if (keyboard != null)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame)
                vertical = -1;
            else if (keyboard.downArrowKey.wasPressedThisFrame)
                vertical = 1;
            if (keyboard.leftArrowKey.wasPressedThisFrame)
                horizontal = -1;
            else if (keyboard.rightArrowKey.wasPressedThisFrame)
                horizontal = 1;
        }

        if (vertical != 0)
            MoveSelection(vertical);

        if (horizontal != 0)
        {
            if (view == View.Settings && selected == 0)
                ChangeVolume(horizontal * VolumeStep);
            else if (view == View.QuitConfirm)
                MoveSelection(horizontal);
        }

        if (confirmAction != null && confirmAction.WasPressedThisFrame())
        {
            Confirm();
            return;
        }

        if (backAction != null && backAction.WasPressedThisFrame())
            Back();
    }

    private void MoveSelection(int delta)
    {
        int next = Mathf.Clamp(selected + delta, 0, rowsInView - 1);
        if (next == selected)
            return;

        selected = next;
        RefreshRows();
        Feedback(0.6f);
    }

    private void Confirm()
    {
        Feedback(1f);
        switch (view)
        {
            case View.Main:
                if (selected == 0)
                {
                    Debug.Log("[타이틀] 게임 시작", this);
                    Hide();
                    StartRequested?.Invoke();
                }
                else if (selected == 1)
                {
                    SetView(View.Settings, 0);
                }
                else
                {
                    SetView(View.QuitConfirm, 0); // 기본 선택은 "아니오"
                }
                break;

            case View.Settings:
                if (selected == 1)
                    SetView(View.Main, 1);
                break;

            case View.QuitConfirm:
                if (selected == 1)
                    QuitGame();
                else
                    SetView(View.Main, 2);
                break;
        }
    }

    private void Back()
    {
        if (view == View.Settings)
        {
            Feedback(0.6f);
            SetView(View.Main, 1);
        }
        else if (view == View.QuitConfirm)
        {
            Feedback(0.6f);
            SetView(View.Main, 2);
        }
    }

    private void ChangeVolume(float delta)
    {
        float before = GameAudioSettings.MasterVolume;
        GameAudioSettings.SetMasterVolume(before + delta);
        if (Mathf.Approximately(before, GameAudioSettings.MasterVolume))
            return;

        RefreshRows();
        Feedback(0.6f); // 바뀐 음량으로 '톡' 소리가 나서 크기를 바로 들어 볼 수 있습니다.
        Debug.Log($"[타이틀] 음량 {VolumePercent()}%", this);
    }

    private void QuitGame()
    {
        Debug.Log("[타이틀] 종료", this);
        BlocksHandInput = false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetView(View next, int selectIndex)
    {
        view = next;
        rowsInView = next == View.Main ? 3 : 2;
        selected = Mathf.Clamp(selectIndex, 0, rowsInView - 1);
        if (panel == null)
            return;

        if (headerLabel != null)
        {
            headerLabel.text = next switch
            {
                View.Settings => Pick(settingsKorean, settingsEnglish),
                View.QuitConfirm => Pick(quitQuestionKorean, quitQuestionEnglish),
                _ => string.Empty
            };
        }

        if (hintLabel != null)
            hintLabel.text = IsXrActive() ? Pick(vrHintKorean, vrHintEnglish) : Pick(pcHintKorean, pcHintEnglish);

        RefreshRows();
    }

    private void RefreshRows()
    {
        for (int i = 0; i < RowCount; i++)
        {
            bool used = i < rowsInView;
            if (rowImages[i] != null)
                rowImages[i].gameObject.SetActive(used);
            if (!used || rowLabels[i] == null)
                continue;

            rowLabels[i].text = RowText(i);
            bool isSelected = i == selected;
            rowLabels[i].color = isSelected ? selectedTextColor : textColor;
            rowImages[i].color = isSelected ? selectedButtonColor : buttonColor;
        }
    }

    private string RowText(int index)
    {
        switch (view)
        {
            case View.Main:
                return index == 0 ? Pick(startKorean, startEnglish)
                    : index == 1 ? Pick(settingsKorean, settingsEnglish)
                    : Pick(quitKorean, quitEnglish);
            case View.Settings:
                return index == 0
                    ? $"{Pick(volumeKorean, volumeEnglish)}    ◀  {VolumePercent()}%  ▶"
                    : Pick(backKorean, backEnglish);
            default:
                return index == 0 ? Pick(noKorean, noEnglish) : Pick(yesKorean, yesEnglish);
        }
    }

    private static int VolumePercent() => Mathf.RoundToInt(GameAudioSettings.MasterVolume * 100f);

    private string Pick(string korean, string english) => UiTextSettings.Pick(textSettings, korean, english);

    private Camera GetCamera()
    {
        Camera cam = cameraGetter != null ? cameraGetter() : null;
        return cam != null ? cam : Camera.main;
    }

    private void BuildPanel()
    {
        // 1000px = 약 1m. 1.5m 앞에서 시야 가운데에 들어오는 크기입니다.
        panel = new WorldTextPanel("TitleMenu", UiTextSettings.FontOf(textSettings), new Vector2(900f, 820f));
        panel.AddText("Title", titleText, 140, new Vector2(0f, 0.78f), new Vector2(1f, 1f), textColor);
        headerLabel = panel.AddText("Header", string.Empty, 52, new Vector2(0f, 0.65f), new Vector2(1f, 0.77f), textColor);

        // 버튼 3칸(위에서부터). 화면에 따라 2칸만 씁니다.
        float[] rowTop = { 0.62f, 0.46f, 0.30f };
        const float rowHeight = 0.13f;
        for (int i = 0; i < RowCount; i++)
        {
            Vector2 min = new Vector2(0.18f, rowTop[i] - rowHeight);
            Vector2 max = new Vector2(0.82f, rowTop[i]);
            rowImages[i] = CreateButtonImage($"Button{i}", min, max);
            rowLabels[i] = CreateButtonLabel(rowImages[i].transform, 58);
        }

        hintLabel = panel.AddText("Hint", string.Empty, 30, new Vector2(0f, 0.02f), new Vector2(1f, 0.12f), textColor * new Color(1f, 1f, 1f, 0.7f));
        panel.SetVisible(false);
    }

    private Image CreateButtonImage(string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = panel.Root.layer;
        go.transform.SetParent(panel.Root.transform, false);
        var image = go.GetComponent<Image>();
        image.color = buttonColor;
        image.raycastTarget = false;
        var r = image.rectTransform;
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return image;
    }

    private Text CreateButtonLabel(Transform parent, int fontSize)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = UiTextSettings.FontOf(textSettings);
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = textColor;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var r = text.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return text;
    }

    private void Feedback(float strength)
    {
        PlayClick(strength);
        if (hapticAmplitude <= 0f)
            return;
        UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(lastNode);
        if (device.isValid)
            device.SendHapticImpulse(0u, hapticAmplitude * strength, 0.05f);
    }

    private void PlayClick(float strength)
    {
        if (clickVolume <= 0f)
            return;
        if (clickSource == null)
        {
            clickSource = gameObject.AddComponent<AudioSource>();
            clickSource.playOnAwake = false;
            clickSource.spatialBlend = 0f; // 메뉴 소리는 위치 없이 양쪽 귀에 똑같이
        }

        if (clickClip == null)
            clickClip = CreateClickClip();
        clickSource.PlayOneShot(clickClip, clickVolume * strength);
    }

    /// <summary>짧은 '톡' 소리를 실행할 때 만듭니다(소리 파일 없이).</summary>
    private static AudioClip CreateClickClip()
    {
        const int rate = 44100;
        int count = Mathf.CeilToInt(rate * 0.06f);
        var data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate;
            float envelope = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 70f);
            data[i] = 0.8f * envelope * (Mathf.Sin(2f * Mathf.PI * 1100f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 2300f * t)) / 1.4f;
        }

        AudioClip clip = AudioClip.Create("TitleClick_Generated", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static bool IsXrActive()
    {
        SubsystemManager.GetSubsystems(XrDisplays);
        foreach (UnityEngine.XR.XRDisplaySubsystem display in XrDisplays)
        {
            if (display.running)
                return true;
        }

        return false;
    }
}
