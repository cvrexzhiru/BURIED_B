using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// SampleScene_WorldFramePrototype을 개발 기준 씬으로 쓰기 위한 설정 도구입니다.
/// 씬 YAML을 직접 고치지 않고 Unity API로 값을 넣으며, 씬 저장은 사용자가 직접 합니다(Ctrl+S).
/// </summary>
public static class BuriedDevSceneSetup
{
    private const string DevScenePath = "Assets/Scenes/SampleScene_WorldFramePrototype.unity";
    private const string OldScenePath = "Assets/Scenes/SampleScene.unity";
    private const string InputAssetPath = "Assets/Resources/VG_XRI_Actions.inputactions";
    private const string LeftGrabActionName = "GrabLeft";
    private const string RightGrabActionName = "GrabRight";
    private const string LeftHandMeshName = "GleechiHandMesh_LeftHand";
    private const string RightHandMeshName = "GleechiHandMesh_RightHand";

    [MenuItem("BURIED/개발 씬/1. Prototype 씬을 개발 씬으로 설정")]
    private static void SetupDevScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("BURIED", "Play 모드를 종료한 뒤 실행하세요.", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 개발 씬 설정",
                "다음 작업을 합니다.\n\n" +
                "1) 빌드 씬 목록: Prototype 씬을 첫 번째로 켜고 SampleScene은 목록에 남긴 채 끕니다.\n" +
                "2) Prototype 씬을 엽니다.\n" +
                "3) 라이터의 VR 잡기 입력(GrabLeft/GrabRight)을 연결합니다.\n" +
                "4) 라이터를 잡을 때 숨길 손 메시(좌/우)를 연결합니다. 이미 값이 있으면 건드리지 않습니다.\n\n" +
                "씬은 저장하지 않습니다. 결과를 확인한 뒤 Ctrl+S로 직접 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        // 1) 빌드 씬 목록
        UpdateBuildScenes(report);

        // 2) 씬 열기
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != DevScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                report.AppendLine("- 씬 전환 취소: 열린 씬의 저장 여부를 선택하지 않았습니다.");
                Finish(report);
                return;
            }

            scene = EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
        }
        report.AppendLine($"- 열린 씬: {scene.path}");

        // 3) 4) 라이터 연결
        LighterInteractionController lighter = Object
            .FindObjectsByType<LighterInteractionController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene);
        if (lighter == null)
        {
            report.AppendLine("- [실패] 씬에서 LighterInteractionController를 찾지 못했습니다.");
            Finish(report);
            return;
        }

        var serialized = new SerializedObject(lighter);
        bool changed = false;
        changed |= AssignActionReference(serialized, "leftGrabAction", LeftGrabActionName, report);
        changed |= AssignActionReference(serialized, "rightGrabAction", RightGrabActionName, report);
        changed |= AssignHandRenderer(serialized, "leftHand.handRenderers", LeftHandMeshName, scene, report);
        changed |= AssignHandRenderer(serialized, "rightHand.handRenderers", RightHandMeshName, scene, report);

        if (changed)
        {
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. Hierarchy에서 확인 후 Ctrl+S로 저장하세요.");
        }
        else
        {
            report.AppendLine("- 씬에서 바꿀 값이 없었습니다.");
        }

        Selection.activeObject = lighter;
        Finish(report);
    }

    [MenuItem("BURIED/개발 씬/2. 개발 환경 점검 (읽기 전용)")]
    private static void CheckDevEnvironment()
    {
        var report = new StringBuilder();

        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        EditorBuildSettingsScene firstEnabled = buildScenes.FirstOrDefault(s => s.enabled);
        report.AppendLine(firstEnabled != null && firstEnabled.path == DevScenePath
            ? "- [정상] 빌드 첫 씬이 Prototype 씬입니다."
            : $"- [확인 필요] 빌드 첫 씬: {(firstEnabled != null ? firstEnabled.path : "없음")}");

        InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
        InputAction toggle = inputAsset != null ? inputAsset.FindAction("ToggleLighter") : null;
        if (toggle == null)
        {
            report.AppendLine("- [확인 필요] ToggleLighter 액션을 찾지 못했습니다.");
        }
        else
        {
            bool hasXrBinding = toggle.bindings.Any(b => b.path.StartsWith("<XRController>"));
            report.AppendLine(hasXrBinding
                ? "- [정상] 라이터 점화에 VR 컨트롤러 트리거가 연결돼 있습니다."
                : "- [확인 필요] 라이터 점화가 키보드에만 연결돼 있습니다.");
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != DevScenePath)
        {
            report.AppendLine($"- [참고] 현재 열린 씬이 Prototype 씬이 아니라 씬 항목은 건너뜁니다: {scene.path}");
            Finish(report);
            return;
        }

        LighterInteractionController lighter = Object
            .FindObjectsByType<LighterInteractionController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene);
        if (lighter == null)
        {
            report.AppendLine("- [확인 필요] LighterInteractionController가 없습니다.");
        }
        else
        {
            var serialized = new SerializedObject(lighter);
            ReportReference(serialized, "leftGrabAction", "왼손 VR 잡기 입력", report);
            ReportReference(serialized, "rightGrabAction", "오른손 VR 잡기 입력", report);
            ReportArray(serialized, "leftHand.handRenderers", "왼손 숨김 메시", report);
            ReportArray(serialized, "rightHand.handRenderers", "오른손 숨김 메시", report);
        }

        EndHandler endHandler = Object
            .FindObjectsByType<EndHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene);
        if (endHandler != null && endHandler.fadeCanvas != null)
        {
            Canvas canvas = endHandler.fadeCanvas.GetComponentInParent<Canvas>();
            // 카메라가 빈 Screen Space - Camera 캔버스는 Unity가 ScreenSpaceOverlay로 보고합니다.
            if (canvas != null && canvas.renderMode != RenderMode.WorldSpace && canvas.worldCamera == null)
                report.AppendLine("- [정상] FadeCanvas 카메라는 비어 있지만 실행 시 EndHandler가 Camera 모드로 바꿔 MainCamera에 연결합니다.");
            else if (canvas != null)
                report.AppendLine($"- [참고] FadeCanvas 모드: {canvas.renderMode}, 카메라: {(canvas.worldCamera != null ? canvas.worldCamera.name : "없음")}");
        }

        Finish(report);
    }

    private static void UpdateBuildScenes(StringBuilder report)
    {
        string devGuid = AssetDatabase.AssetPathToGUID(DevScenePath);
        if (string.IsNullOrEmpty(devGuid))
        {
            report.AppendLine($"- [실패] {DevScenePath}를 찾지 못해 빌드 목록을 바꾸지 않았습니다.");
            return;
        }

        var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(DevScenePath, true) };
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path == DevScenePath)
                continue;

            // 기존 SampleScene은 삭제하지 않고 끈 채로 남겨 둡니다.
            bool enabled = existing.path != OldScenePath && existing.enabled;
            scenes.Add(new EditorBuildSettingsScene(existing.path, enabled));
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        report.AppendLine("- 빌드 씬 목록: Prototype 씬(켜짐, 0번), SampleScene(목록 유지, 꺼짐)");
    }

    private static bool AssignActionReference(SerializedObject serialized, string propertyPath,
        string actionName, StringBuilder report)
    {
        SerializedProperty property = serialized.FindProperty(propertyPath);
        if (property == null)
        {
            report.AppendLine($"- [실패] {propertyPath} 필드를 찾지 못했습니다.");
            return false;
        }

        if (property.objectReferenceValue != null)
        {
            report.AppendLine($"- {propertyPath}: 이미 연결됨({property.objectReferenceValue.name}), 유지");
            return false;
        }

        InputActionReference reference = AssetDatabase.LoadAllAssetsAtPath(InputAssetPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == actionName);
        if (reference == null)
        {
            report.AppendLine($"- [실패] {InputAssetPath}에서 {actionName} 액션을 찾지 못했습니다.");
            return false;
        }

        property.objectReferenceValue = reference;
        report.AppendLine($"- {propertyPath} ← {reference.name}");
        return true;
    }

    private static bool AssignHandRenderer(SerializedObject serialized, string propertyPath,
        string objectName, Scene scene, StringBuilder report)
    {
        SerializedProperty property = serialized.FindProperty(propertyPath);
        if (property == null || !property.isArray)
        {
            report.AppendLine($"- [실패] {propertyPath} 필드를 찾지 못했습니다.");
            return false;
        }

        if (property.arraySize > 0)
        {
            report.AppendLine($"- {propertyPath}: 이미 {property.arraySize}개 연결됨, 유지");
            return false;
        }

        // 활성 손 프리팹(ReplayBaseLinePhysicalHand_Lighter)의 좌우 분리 메시만 찾습니다.
        Renderer[] candidates = Object
            .FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(r => r.gameObject.scene == scene && r.gameObject.activeInHierarchy && r.name == objectName)
            .Cast<Renderer>()
            .ToArray();
        if (candidates.Length != 1)
        {
            report.AppendLine($"- [확인 필요] {propertyPath}: 활성 '{objectName}' 메시가 {candidates.Length}개라 연결하지 않았습니다.");
            return false;
        }

        property.arraySize = 1;
        property.GetArrayElementAtIndex(0).objectReferenceValue = candidates[0];
        report.AppendLine($"- {propertyPath} ← {candidates[0].name}");
        return true;
    }

    private static void ReportReference(SerializedObject serialized, string path, string label, StringBuilder report)
    {
        SerializedProperty property = serialized.FindProperty(path);
        bool ok = property != null && property.objectReferenceValue != null;
        report.AppendLine(ok ? $"- [정상] {label}: {property.objectReferenceValue.name}" : $"- [확인 필요] {label}: 비어 있음");
    }

    private static void ReportArray(SerializedObject serialized, string path, string label, StringBuilder report)
    {
        SerializedProperty property = serialized.FindProperty(path);
        int count = property != null && property.isArray ? property.arraySize : 0;
        report.AppendLine(count > 0 ? $"- [정상] {label}: {count}개" : $"- [확인 필요] {label}: 비어 있음");
    }

    private static void Finish(StringBuilder report)
    {
        string text = report.ToString();
        Debug.Log("[BURIED 개발 씬]\n" + text);
        EditorUtility.DisplayDialog("BURIED 개발 씬", text, "확인");
    }
}
