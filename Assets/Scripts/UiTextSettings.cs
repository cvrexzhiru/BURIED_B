using UnityEngine;

/// <summary>게임 안 문구의 언어 선택입니다.</summary>
public enum TextLanguage
{
    /// <summary>한글 폰트가 연결돼 있으면 한국어, 없으면 영어.</summary>
    Auto,
    Korean,
    English
}

/// <summary>
/// 게임 안 문구(시작·안내·엔딩)의 언어와 폰트를 한 곳에서 정합니다. GameFlow 오브젝트에 붙입니다.
/// Unity 기본 폰트(LegacyRuntime)는 Quest에서 한글이 깨질 수 있으므로,
/// 한국어를 쓰려면 Noto Sans KR 같은 한글 TTF를 프로젝트에 넣고 koreanFont에 연결합니다.
/// </summary>
public sealed class UiTextSettings : MonoBehaviour
{
    [Tooltip("한글 TTF 폰트(예: Noto Sans KR). 비어 있으면 Auto 언어는 영어로 표시합니다.")]
    [SerializeField] private Font koreanFont;
    [Tooltip("Auto: 한글 폰트가 있으면 한국어, 없으면 영어. Korean으로 강제하면 폰트가 없어도 한국어를 씁니다(에디터에서는 대개 보이지만 Quest에서는 깨질 수 있음).")]
    [SerializeField] private TextLanguage language = TextLanguage.Auto;

    private static Font builtinFont;

    public bool UseKorean => language == TextLanguage.Korean || (language == TextLanguage.Auto && koreanFont != null);

    /// <summary>현재 언어에 맞는 폰트입니다. 한국어인데 한글 폰트가 없으면 기본 폰트를 씁니다.</summary>
    public Font Font => UseKorean && koreanFont != null ? koreanFont : BuiltinFont;

    public string Pick(string korean, string english)
    {
        return UseKorean ? korean : english;
    }

    public static Font BuiltinFont
    {
        get
        {
            if (builtinFont == null)
                builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return builtinFont;
        }
    }

    /// <summary>설정 컴포넌트가 없을 때도 쓸 수 있도록 null을 허용하는 도우미입니다.</summary>
    public static string Pick(UiTextSettings settings, string korean, string english)
    {
        return settings != null ? settings.Pick(korean, english) : english;
    }

    public static Font FontOf(UiTextSettings settings)
    {
        return settings != null ? settings.Font : BuiltinFont;
    }
}
