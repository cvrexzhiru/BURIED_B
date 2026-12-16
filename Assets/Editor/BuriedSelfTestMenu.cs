using UnityEditor;

/// <summary>
/// 자동 점검 메뉴. Play 중에 실행하면 결과가 Console(Editor.log)에 "[자동 점검]" 줄로 남습니다.
/// 결과는 AI가 Editor.log에서 읽어 판정합니다.
/// </summary>
public static class BuriedSelfTestMenu
{
    [MenuItem("BURIED/자동 점검/0. 전체 한 판 점검 (Play를 누르고 타이틀에서, 약 1분)")]
    private static void RunFullPlaythrough()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤 타이틀 화면에서 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunFullPlaythrough();
    }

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

    [MenuItem("BURIED/자동 점검/4. 소리 출력 진단 (Play 중, 삐 소리)")]
    private static void RunAudioProbe()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevAudioProbe.Run();
    }

    [MenuItem("BURIED/자동 점검/5. 제한 시간·탈출 실패 (Play 중)")]
    private static void RunTimeLimit()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunTimeLimitTests();
    }

    [MenuItem("BURIED/자동 점검/6. 탈출 실패 연출 바로 보기 (Play 중)")]
    private static void RunForceFail()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        GameFlowManager flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        if (flow == null)
        {
            UnityEngine.Debug.LogWarning("[자동 점검] 실패 연출 — GameFlowManager가 없습니다.");
            return;
        }

        flow.DevForceFail();
    }

    [MenuItem("BURIED/자동 점검/7. 소리 파일 조각 (Play 중)")]
    private static void RunSoundFiles()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunSoundFileTests();
    }

    [MenuItem("BURIED/자동 점검/8. 탈출 연출 바로 보기 (Play 중)")]
    private static void RunForceEscape()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        GameFlowManager flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        if (flow == null)
        {
            UnityEngine.Debug.LogWarning("[자동 점검] 탈출 연출 — GameFlowManager가 없습니다.");
            return;
        }

        flow.DevForceEscape();
    }

    [MenuItem("BURIED/자동 점검/9a. 관 재질·파괴 단계 (Play 중)")]
    private static void RunCoffinWood()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunCoffinWoodTests();
    }

    [MenuItem("BURIED/자동 점검/9c. 관 한 번 치기 (Play 중, 망치 없이)")]
    private static void HitCoffinOnce()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        GameFlowManager flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        if (flow == null)
        {
            UnityEngine.Debug.LogWarning("[자동 점검] 관 한 번 치기 — GameFlowManager가 없습니다.");
            return;
        }

        flow.DevHitCoffin();
    }

    [MenuItem("BURIED/자동 점검/9d. 누운 시점·불 소리 (Play 중)")]
    private static void RunLyingView()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunLyingViewTests();
    }

    [MenuItem("BURIED/자동 점검/9e. 금 가까이 보기 켜기·끄기 (Play 중, 시험 조명)")]
    private static void InspectCracks()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤 9c로 관을 친 다음 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.ToggleCrackInspectLight();
    }

    [MenuItem("BURIED/자동 점검/9f. 공기·성능 점검 (Play 중, 플레이 화면에서)")]
    private static void RunPerformance()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누르고 게임을 시작한 뒤 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunAtmosphereAndPerformanceTests();
    }

    [MenuItem("BURIED/자동 점검/9. 불빛·불꽃 (Play 중)")]
    private static void RunFlame()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        DevSelfTests.RunFlameTests();
    }

    [MenuItem("BURIED/자동 점검/9b. 라이터 시험 켜기·끄기 (Play 중, 손에 안 들어도)")]
    private static void ToggleTestLight()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("BURIED 자동 점검", "Play를 누른 뒤(타이틀 화면이어도 됨) 다시 실행하세요.", "확인");
            return;
        }

        GameFlowManager flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        if (flow == null)
        {
            UnityEngine.Debug.LogWarning("[자동 점검] 라이터 시험 켜기 — GameFlowManager가 없습니다.");
            return;
        }

        flow.DevStartAndLight(!LighterController.DevIgnoreHeld);
    }
}
