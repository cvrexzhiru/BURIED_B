using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 사용자가 고른 소리 파일을 상황별로 잘라 둔 조각(Assets/Resources/BuriedSfx/Cut)을 불러옵니다(step10 3차).
/// 파일 이름이 "종류_번호"(예: breath_calm_03)면 번호를 뺀 "종류"(breath_calm)로 묶고 번호 순서대로 돌려줍니다.
/// 조각이 없으면 빈 배열·null을 돌려주므로, 쓰는 쪽은 예전처럼 코드로 만든 소리를 씁니다.
/// 원본: 숨소리.mp3, 불 타는 소리.mp3, 점화 소리.mp3, 나무 타격.mp3 (같은 폴더, 자르는 기준은 docs/DEVLOG.md)
/// </summary>
public static class BuriedSfx
{
    public const string Folder = "BuriedSfx/Cut";

    private static Dictionary<string, AudioClip[]> groups;

    /// <summary>"breath_calm" 같은 종류의 조각들(번호 순). 없으면 빈 배열</summary>
    public static AudioClip[] Group(string kind)
    {
        EnsureLoaded();
        return groups.TryGetValue(kind, out AudioClip[] clips) ? clips : Array.Empty<AudioClip>();
    }

    /// <summary>한 개짜리 소리(예: "hammer_hit", "fire_loop_strong"). 없으면 null</summary>
    public static AudioClip Get(string kind)
    {
        AudioClip[] clips = Group(kind);
        return clips.Length > 0 ? clips[0] : null;
    }

    public static bool Has(string kind) => Group(kind).Length > 0;

    /// <summary>불러온 조각 수(자동 점검용)</summary>
    public static int Count
    {
        get
        {
            EnsureLoaded();
            int n = 0;
            foreach (AudioClip[] clips in groups.Values)
                n += clips.Length;
            return n;
        }
    }

    private static void EnsureLoaded()
    {
        if (groups != null && IsValid())
            return;

        groups = new Dictionary<string, AudioClip[]>();
        var temp = new Dictionary<string, List<AudioClip>>();
        foreach (AudioClip clip in Resources.LoadAll<AudioClip>(Folder))
        {
            if (clip == null)
                continue;
            string kind = KindOf(clip.name);
            if (!temp.TryGetValue(kind, out List<AudioClip> list))
                temp[kind] = list = new List<AudioClip>();
            list.Add(clip);
        }

        foreach (KeyValuePair<string, List<AudioClip>> pair in temp)
        {
            pair.Value.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            groups[pair.Key] = pair.Value.ToArray();
        }
    }

    // Play를 여러 번 해도(도메인 다시 불러오기를 끈 경우 포함) 사라진 소리를 들고 있지 않게 확인합니다.
    private static bool IsValid()
    {
        foreach (AudioClip[] clips in groups.Values)
        {
            if (clips.Length > 0 && clips[0] == null)
                return false;
        }

        return true;
    }

    /// <summary>"breath_calm_03" → "breath_calm", "hammer_hit" → "hammer_hit"</summary>
    public static string KindOf(string clipName)
    {
        int underscore = clipName.LastIndexOf('_');
        if (underscore <= 0 || underscore == clipName.Length - 1)
            return clipName;
        for (int i = underscore + 1; i < clipName.Length; i++)
        {
            if (!char.IsDigit(clipName[i]))
                return clipName;
        }

        return clipName.Substring(0, underscore);
    }
}
