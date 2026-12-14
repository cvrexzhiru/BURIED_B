using UnityEditor;

/// <summary>
/// 자동 점검 메뉴. Play 중에 실행하면 결과가 Console(Editor.log)에 "[자동 점검]" 줄로 남습니다.
/// 결과는 AI가 Editor.log에서 읽어 판정합니다.
/// </summary>
public static class BuriedSelfTestMenu
{
    [MenuItem("BURIED/자동 점검/1. 양철통 막기 (Play 중)")]
    private static void RunTinCanBlock()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunTinCanBlockTests();
    }

    [MenuItem("BURIED/자동 점검/2. 양철통 흔들림 (Play 중)")]
    private static void RunTinCanSway()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunTinCanSwayTests();
    }

    [MenuItem("BURIED/자동 점검/3. 소리·효과 (Play 중)")]
    private static void RunSoundFx()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunSoundFxTests();
    }
}
