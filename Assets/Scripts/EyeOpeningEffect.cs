using System.Collections;
using UnityEngine;

/// <summary>
/// 정신을 잃었던 사람이 천천히 눈을 뜨는 연출입니다.
/// 시간(0~1)에 따른 "눈 뜬 정도"(0 = 감김, 1 = 뜸)를 곡선으로 정하며 Inspector에서 직접 다듬을 수 있습니다.
/// </summary>
public sealed class EyeOpeningEffect : MonoBehaviour
{
    [Tooltip("연출 전체 길이(초)입니다. 곡선의 가로축 0~1이 이 시간에 맞춰 늘어납니다.")]
    [SerializeField, Min(0.5f)] private float duration = 7f;

    [Tooltip("가로축: 진행(0~1), 세로축: 눈 뜬 정도(0 = 감김, 1 = 완전히 뜸).")]
    [SerializeField] private AnimationCurve openness = DefaultCurve();

    [Tooltip("연출 시작 전 완전히 감긴 상태로 머무는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float initialBlackHold = 0.8f;

    public float TotalDuration => initialBlackHold + duration;

    /// <summary>눈 뜨기 연출을 재생합니다. 끝나면 완전히 뜬 상태가 됩니다.</summary>
    public IEnumerator Play(ScreenFader fader)
    {
        if (fader == null)
            yield break;

        fader.SetOpenness(0f);
        if (initialBlackHold > 0f)
            yield return new WaitForSeconds(initialBlackHold);

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            fader.SetOpenness(openness.Evaluate(Mathf.Clamp01(t / duration)));
            yield return null;
        }

        fader.SetOpenness(1f);
    }

    // 살짝 떴다가 다시 감기고, 조금 더 떴다가 감기고, 천천히 완전히 뜨는 기본 곡선입니다.
    private static AnimationCurve DefaultCurve()
    {
        var curve = new AnimationCurve(
            new Keyframe(0.00f, 0.00f),
            new Keyframe(0.12f, 0.35f),
            new Keyframe(0.22f, 0.02f),
            new Keyframe(0.38f, 0.55f),
            new Keyframe(0.50f, 0.10f),
            new Keyframe(0.62f, 0.12f),
            new Keyframe(0.85f, 0.85f),
            new Keyframe(1.00f, 1.00f));
        for (int i = 0; i < curve.length; i++)
            curve.SmoothTangents(i, 0f);
        return curve;
    }
}
