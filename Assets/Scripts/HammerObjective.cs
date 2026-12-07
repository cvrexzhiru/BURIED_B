using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 망치를 언제 쓸 수 있는지와 안내 문구를 언제 띄울지 정합니다. 망치 오브젝트에 붙입니다.
/// 지금(퍼즐 없음): 망치가 처음부터 관 안에 있고, 플레이가 시작되면 안내 문구가 나옵니다.
/// 나중(퍼즐 추가): startAvailable을 끄고 양철통 자물쇠가 풀릴 때 Reveal()을 부르면 망치가 나타나고,
/// hintTiming을 OnHammerGrabbed로 바꾸면 망치를 쥔 순간 안내 문구가 나옵니다.
/// </summary>
public sealed class HammerObjective : MonoBehaviour
{
    /// <summary>안내 문구를 띄우는 시점입니다.</summary>
    public enum HintTiming
    {
        /// <summary>눈 뜨기가 끝나 플레이가 시작될 때 (퍼즐 없는 지금).</summary>
        OnPlayingStart,
        /// <summary>Reveal()로 망치가 나타날 때 (자물쇠가 풀려 망치가 떨어질 때).</summary>
        OnHammerRevealed,
        /// <summary>망치를 처음 손에 쥘 때 (망치를 얻었을 때).</summary>
        OnHammerGrabbed,
        /// <summary>띄우지 않음.</summary>
        Never
    }

    [Header("연결")]
    [SerializeField] private GameFlowManager gameFlow;
    [SerializeField] private LighterInteractionController grab;
    [SerializeField] private HintPresenter hint;
    [SerializeField] private BreakableCoffin coffin;

    [Header("망치 등장")]
    [Tooltip("켜면 처음부터 관 안에 망치가 있습니다. 퍼즐을 넣으면 끄고 자물쇠가 풀릴 때 Reveal()을 부릅니다.")]
    [SerializeField] private bool startAvailable = true;

    [Header("안내 문구")]
    [SerializeField] private HintTiming hintTiming = HintTiming.OnPlayingStart;
    [Tooltip("시점이 된 뒤 문구가 나오기까지 기다리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float hintDelay = 1.5f;
    [Tooltip("문구를 보여 주는 시간(초). 0이면 처음 칠 때까지 계속 보입니다.")]
    [SerializeField, Min(0f)] private float hintDuration = 0f;
    [SerializeField, TextArea] private string hintKorean = "망치를 쥐고 위로 휘둘러\n관 뚜껑을 내리치세요";
    [SerializeField, TextArea] private string hintEnglish = "Grab the hammer and swing it up\nto strike the coffin lid";

    private bool available;
    private bool hintShown;
    private bool hintFinished;
    private Rigidbody body;
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<Collider> colliders = new List<Collider>();
    // 처음 켜져 있던 상태를 기억해, 나타날 때 꺼 둔 부분(임시 도형 겉모양 등)이 다시 켜지지 않게 합니다.
    private readonly List<bool> rendererStartStates = new List<bool>();
    private readonly List<bool> colliderStartStates = new List<bool>();

    public bool IsAvailable => available;

    private void Awake()
    {
        if (grab == null)
            grab = GetComponent<LighterInteractionController>();
        body = GetComponent<Rigidbody>();
        GetComponentsInChildren(true, renderers);
        GetComponentsInChildren(true, colliders);
        foreach (Renderer r in renderers)
            rendererStartStates.Add(r != null && r.enabled);
        foreach (Collider c in colliders)
            colliderStartStates.Add(c != null && c.enabled);

        // 게임 흐름이 플레이 상태가 될 때까지는 잡을 수 없게 잠가 둡니다.
        if (grab != null)
            grab.GrabLocked = true;

        available = startAvailable;
        ApplyAvailability();
    }

    private void OnEnable()
    {
        if (grab != null)
            grab.Grabbed += OnGrabbed;
        if (coffin != null)
            coffin.Hit += OnCoffinHit;
        if (gameFlow != null)
            gameFlow.StateChanged += OnStateChanged;
    }

    private void OnDisable()
    {
        if (grab != null)
            grab.Grabbed -= OnGrabbed;
        if (coffin != null)
            coffin.Hit -= OnCoffinHit;
        if (gameFlow != null)
            gameFlow.StateChanged -= OnStateChanged;
    }

    private void Start()
    {
        // GameFlowManager.Start가 먼저 돌아 상태 알림을 놓쳤을 수 있으므로 현재 상태로 한 번 맞춥니다.
        OnStateChanged(CurrentState);
    }

    /// <summary>
    /// 숨겨 둔 망치를 나타나게 합니다(퍼즐 단계에서 자물쇠가 풀릴 때 호출).
    /// position을 주면 그 자리에 놓고 떨어뜨립니다.
    /// </summary>
    public void Reveal(Vector3? position = null)
    {
        if (position.HasValue)
        {
            transform.position = position.Value;
            if (body != null)
                body.position = position.Value;
        }

        if (available)
            return;

        available = true;
        ApplyAvailability();
        UpdateGrabLock();
        Debug.Log("[망치] 망치가 나타났습니다.", this);

        if (hintTiming == HintTiming.OnHammerRevealed)
            ShowHint();
    }

    private GameFlowManager.GameState CurrentState =>
        gameFlow != null ? gameFlow.State : GameFlowManager.GameState.Playing;

    private void OnStateChanged(GameFlowManager.GameState state)
    {
        UpdateGrabLock();

        if (state == GameFlowManager.GameState.Playing)
        {
            if (hintTiming == HintTiming.OnPlayingStart && available)
                ShowHint();
        }
        else if (hint != null && hintShown)
        {
            hint.Hide();
        }
    }

    private void OnGrabbed()
    {
        if (hintTiming == HintTiming.OnHammerGrabbed)
            ShowHint(0.2f);
    }

    private void OnCoffinHit(int hitCount, int hitsToBreak)
    {
        // 처음 친 순간 안내는 할 일을 다 했으므로 숨깁니다.
        hintFinished = true;
        if (hint != null && hintShown)
            hint.Hide();
    }

    private void ShowHint(float? delayOverride = null)
    {
        if (hint == null || hintShown || hintFinished || hintTiming == HintTiming.Never)
            return;
        if (CurrentState != GameFlowManager.GameState.Playing)
            return;

        hintShown = true;
        hint.Show(hintKorean, hintEnglish, hintDuration, delayOverride ?? hintDelay);
    }

    private void UpdateGrabLock()
    {
        if (grab != null)
            grab.GrabLocked = !(available && CurrentState == GameFlowManager.GameState.Playing);
    }

    private void ApplyAvailability()
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = available && rendererStartStates[i];
        }

        for (int i = 0; i < colliders.Count; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = available && colliderStartStates[i];
        }

        if (body != null)
        {
            // 숨긴 동안에는 물리에서 빼 두고, 나타날 때 떨어지게 합니다.
            body.isKinematic = !available;
            body.detectCollisions = available;
            if (available)
                body.WakeUp();
        }
    }
}
