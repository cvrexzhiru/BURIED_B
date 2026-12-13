using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// VR 망치 휘두르기·타격감(HammerSwingVr)을 망치에 붙입니다.
/// 씬 YAML을 직접 고치지 않고 Unity API로 연결하며, 씬 저장은 사용자가 직접 합니다(Ctrl+S).
/// </summary>
public static class BuriedHammerVrSetup
{
    private const string DevScenePath = "Assets/Scenes/SampleScene_WorldFramePrototype.unity";

    [MenuItem("BURIED/개발 씬/11. 망치 VR 휘두르기·타격감 설정")]
    private static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("BURIED", "Play 모드를 종료한 뒤 실행하세요.", "확인");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != DevScenePath)
        {
            EditorUtility.DisplayDialog("BURIED", $"먼저 {DevScenePath}를 열어 주세요.", "확인");
            return;
        }

        HammerStrike strike = Object
            .FindObjectsByType<HammerStrike>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene);
        LighterInteractionController grab = strike != null ? strike.GetComponent<LighterInteractionController>() : null;
        if (strike == null || grab == null)
        {
            EditorUtility.DisplayDialog("BURIED", "망치(HammerStrike와 잡기 컴포넌트)를 찾지 못했습니다. 메뉴 4·6번을 먼저 실행하세요.", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 망치 VR 휘두르기·타격감",
                "VR에서만 동작합니다(PC 휘두르기는 그대로).\n\n" +
                "1) 망치를 손에 맞춰 쥡니다: 손잡이가 주먹을 관통하고 머리는 검지 쪽, 때리는 면은 주먹 앞쪽.\n" +
                "2) 머리가 뚜껑에 닿으면 망치를 통째로 옮기지 않고 쥔 곳을 축으로 머리가 뚜껑에 멈춥니다.\n" +
                "3) 타격이 인정되면 머리가 튕기고, 나무를 치는 소리와 두 번 이어지는 진동이 납니다. 약하게 닿으면 '톡' 소리.\n" +
                "4) VR 타격 영역을 뚜껑 아래 5cm로 줄여, 실제로 닿을 때 인정합니다(PC는 12cm 그대로).\n\n" +
                "씬은 저장하지 않습니다. 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();
        HammerSwingVr swing = strike.GetComponent<HammerSwingVr>();
        if (swing == null)
        {
            swing = Undo.AddComponent<HammerSwingVr>(strike.gameObject);
            report.AppendLine("- 망치에 HammerSwingVr 추가");
        }
        else
        {
            report.AppendLine("- 기존 HammerSwingVr 사용");
        }

        var swingSerialized = new SerializedObject(swing);
        swingSerialized.FindProperty("grab").objectReferenceValue = grab;
        swingSerialized.FindProperty("strike").objectReferenceValue = strike;
        swingSerialized.ApplyModifiedProperties();

        var strikeSerialized = new SerializedObject(strike);
        SerializedProperty zone = strikeSerialized.FindProperty("vrHitZoneDepth");
        if (zone != null)
        {
            zone.floatValue = 0.05f;
            strikeSerialized.ApplyModifiedProperties();
            report.AppendLine("- VR 타격 영역: 뚜껑 아래 5cm (PC는 그대로)");
        }

        report.AppendLine("- 쥐는 자세·막힘·반동·소리·진동 값은 망치의 HammerSwingVr Inspector에서 조절합니다.");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = strike.gameObject;
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. 확인 후 Ctrl+S로 저장하세요.");
        string text = report.ToString();
        Debug.Log("[BURIED 망치 VR]\n" + text);
        EditorUtility.DisplayDialog("BURIED 망치 VR 휘두르기·타격감", text, "확인");
    }
}
