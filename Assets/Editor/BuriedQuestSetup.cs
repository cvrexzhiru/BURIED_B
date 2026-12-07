using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

/// <summary>
/// Meta Quest 3S 빌드에 필요한 설정을 한 번에 적용하고 점검하는 도구입니다.
/// 설정 파일 YAML을 직접 고치지 않고 Unity API로 값을 넣습니다. 씬 저장은 사용자가 직접 합니다(Ctrl+S).
/// </summary>
public static class BuriedQuestSetup
{
    // 패키지 이름·회사명: 바꾸고 싶으면 이 두 줄만 고친 뒤 메뉴를 다시 실행하세요.
    private const string AndroidPackageName = "com.mokwon.buried";
    private const string CompanyName = "Mokwon";

    private const int RecommendedMinAndroidApi = 29;
    private const string QuestRenderPipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
    private const int RecommendedMsaa = 4;
    private const float RecommendedRenderScale = 1f;

    // Android(Quest 단독 실행)에서 켤 OpenXR 기능
    private static readonly string[] AndroidFeatures =
    {
        "MetaQuestFeature",                    // Meta Quest Support: Quest 앱으로 인식되게 함 (필수)
        "OculusTouchControllerProfile",        // Quest 기본 컨트롤러 프로필
        "MetaQuestTouchPlusControllerProfile", // Quest 3/3S 컨트롤러 프로필
    };

    // PC(Quest Link)에서 켤 OpenXR 기능
    private static readonly string[] StandaloneFeatures =
    {
        "OculusTouchControllerProfile",        // Link 런타임이 기본 프로필로 보고할 때를 대비
        "MetaQuestTouchPlusControllerProfile",
    };

    [MenuItem("BURIED/Quest 빌드 설정/1. 권장 설정 적용")]
    private static void ApplyRecommendedSettings()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("BURIED", "Play 모드를 종료한 뒤 실행하세요.", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED Quest 빌드 설정",
                "다음 설정을 적용합니다.\n\n" +
                "1) OpenXR Android: Meta Quest Support + Quest 컨트롤러 프로필 켜기\n" +
                "2) OpenXR PC(Link): Oculus Touch + Touch Plus 프로필 켜기\n" +
                "3) 열린 씬의 XR Device Simulator를 EditorOnly 태그로 (빌드에서 자동 제외, 에디터에서는 그대로 동작)\n" +
                $"4) Android 패키지 이름 {AndroidPackageName}, 회사명 {CompanyName}, 최소 API {RecommendedMinAndroidApi}\n" +
                $"5) Quest 화질 시작값: MSAA {RecommendedMsaa}x, HDR 끔, 렌더 스케일 {RecommendedRenderScale:0.0}\n\n" +
                "모두 Inspector나 이 메뉴로 다시 바꿀 수 있습니다. 씬은 저장하지 않습니다(결과 확인 후 Ctrl+S).",
                "적용", "취소"))
            return;

        var report = new StringBuilder();
        ApplyOpenXRFeatures(BuildTargetGroup.Android, "Android", AndroidFeatures, report);
        ApplyOpenXRFeatures(BuildTargetGroup.Standalone, "PC(Link)", StandaloneFeatures, report);
        ApplySimulatorEditorOnly(report);
        ApplyPlayerSettings(report);
        ApplyQuestRenderPipeline(report);

        AssetDatabase.SaveAssets();
        report.AppendLine("- 프로젝트 설정과 에셋을 저장했습니다. 씬 변경이 있으면 Ctrl+S로 저장하세요.");
        Finish("BURIED Quest 빌드 설정 적용", report);
    }

    [MenuItem("BURIED/Quest 빌드 설정/2. 점검 (읽기 전용)")]
    private static void CheckSettings()
    {
        var report = new StringBuilder();
        CheckOpenXRFeatures(BuildTargetGroup.Android, "Android", AndroidFeatures, report);
        CheckOpenXRFeatures(BuildTargetGroup.Standalone, "PC(Link)", StandaloneFeatures, report);

        XRDeviceSimulator simulator = FindSimulatorInActiveScene();
        if (simulator == null)
            report.AppendLine("- [참고] 열린 씬에 XR Device Simulator가 없습니다.");
        else
            report.AppendLine(simulator.CompareTag("EditorOnly")
                ? "- [정상] XR Device Simulator: EditorOnly (빌드에서 제외)"
                : $"- [확인 필요] XR Device Simulator 태그: {simulator.tag} (빌드에 포함됨)");

        string packageName = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        report.AppendLine(packageName == AndroidPackageName
            ? $"- [정상] Android 패키지 이름: {packageName}"
            : $"- [확인 필요] Android 패키지 이름: {packageName}");

        int minApi = (int)PlayerSettings.Android.minSdkVersion;
        report.AppendLine(minApi >= RecommendedMinAndroidApi
            ? $"- [정상] Android 최소 API: {minApi}"
            : $"- [확인 필요] Android 최소 API: {minApi} (권장 {RecommendedMinAndroidApi} 이상)");

        var questPipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(QuestRenderPipelinePath);
        if (questPipeline == null)
            report.AppendLine($"- [확인 필요] {QuestRenderPipelinePath}를 찾지 못했습니다.");
        else
            report.AppendLine($"- [참고] Quest 화질: MSAA {questPipeline.msaaSampleCount}x, " +
                              $"HDR {(questPipeline.supportsHDR ? "켬" : "끔")}, 렌더 스케일 {questPipeline.renderScale:0.00}");

        report.AppendLine($"- [참고] 현재 빌드 대상: {EditorUserBuildSettings.activeBuildTarget}");
        Finish("BURIED Quest 빌드 설정 점검", report);
    }

    private static void ApplyOpenXRFeatures(BuildTargetGroup group, string label, string[] featureNames,
        StringBuilder report)
    {
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if (settings == null)
        {
            report.AppendLine($"- [실패] {label} OpenXR 설정을 찾지 못했습니다. XR Plug-in Management에서 OpenXR을 켜 주세요.");
            return;
        }

        bool changed = false;
        foreach (string featureName in featureNames)
        {
            OpenXRFeature feature = FindFeature(settings, featureName);
            if (feature == null)
            {
                report.AppendLine($"- [확인 필요] {label}: {featureName} 기능을 찾지 못했습니다.");
                continue;
            }

            if (feature.enabled)
            {
                report.AppendLine($"- {label}: {featureName} 이미 켜짐");
                continue;
            }

            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            changed = true;
            report.AppendLine($"- {label}: {featureName} 켬");
        }

        if (changed)
            EditorUtility.SetDirty(settings);
    }

    private static void CheckOpenXRFeatures(BuildTargetGroup group, string label, string[] featureNames,
        StringBuilder report)
    {
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if (settings == null)
        {
            report.AppendLine($"- [확인 필요] {label} OpenXR 설정이 없습니다.");
            return;
        }

        foreach (string featureName in featureNames)
        {
            OpenXRFeature feature = FindFeature(settings, featureName);
            string state = feature == null ? "없음" : feature.enabled ? "켜짐" : "꺼짐";
            string tag = feature != null && feature.enabled ? "[정상]" : "[확인 필요]";
            report.AppendLine($"- {tag} {label}: {featureName} {state}");
        }
    }

    private static OpenXRFeature FindFeature(OpenXRSettings settings, string typeName)
    {
        return settings.GetFeatures().FirstOrDefault(f => f != null && f.GetType().Name == typeName);
    }

    private static XRDeviceSimulator FindSimulatorInActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        return Object
            .FindObjectsByType<XRDeviceSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(s => s.gameObject.scene == scene);
    }

    private static void ApplySimulatorEditorOnly(StringBuilder report)
    {
        XRDeviceSimulator simulator = FindSimulatorInActiveScene();
        if (simulator == null)
        {
            report.AppendLine("- [참고] 열린 씬에 XR Device Simulator가 없어 태그를 바꾸지 않았습니다.");
            return;
        }

        if (simulator.CompareTag("EditorOnly"))
        {
            report.AppendLine("- XR Device Simulator: 이미 EditorOnly");
            return;
        }

        Undo.RecordObject(simulator.gameObject, "XR Device Simulator EditorOnly");
        simulator.gameObject.tag = "EditorOnly";
        EditorSceneManager.MarkSceneDirty(simulator.gameObject.scene);
        report.AppendLine($"- XR Device Simulator: 태그를 EditorOnly로 변경 (씬: {simulator.gameObject.scene.name}, 저장 필요)");
    }

    private static void ApplyPlayerSettings(StringBuilder report)
    {
        string oldPackage = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        if (oldPackage != AndroidPackageName)
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackageName);
            report.AppendLine($"- Android 패키지 이름: {oldPackage} → {AndroidPackageName}");
        }
        else
        {
            report.AppendLine($"- Android 패키지 이름: 이미 {AndroidPackageName}");
        }

        if (PlayerSettings.companyName != CompanyName)
        {
            report.AppendLine($"- 회사명: {PlayerSettings.companyName} → {CompanyName}");
            PlayerSettings.companyName = CompanyName;
        }

        int oldApi = (int)PlayerSettings.Android.minSdkVersion;
        if (oldApi < RecommendedMinAndroidApi)
        {
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)RecommendedMinAndroidApi;
            report.AppendLine($"- Android 최소 API: {oldApi} → {RecommendedMinAndroidApi}");
        }
        else
        {
            report.AppendLine($"- Android 최소 API: 이미 {oldApi}");
        }
    }

    private static void ApplyQuestRenderPipeline(StringBuilder report)
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(QuestRenderPipelinePath);
        if (pipeline == null)
        {
            report.AppendLine($"- [확인 필요] {QuestRenderPipelinePath}를 찾지 못해 Quest 화질을 바꾸지 않았습니다.");
            return;
        }

        var changes = new List<string>();
        if (pipeline.msaaSampleCount != RecommendedMsaa)
        {
            changes.Add($"MSAA {pipeline.msaaSampleCount}x → {RecommendedMsaa}x");
            pipeline.msaaSampleCount = RecommendedMsaa;
        }

        if (pipeline.supportsHDR)
        {
            changes.Add("HDR 켬 → 끔");
            pipeline.supportsHDR = false;
        }

        if (!Mathf.Approximately(pipeline.renderScale, RecommendedRenderScale))
        {
            changes.Add($"렌더 스케일 {pipeline.renderScale:0.00} → {RecommendedRenderScale:0.00}");
            pipeline.renderScale = RecommendedRenderScale;
        }

        if (changes.Count == 0)
        {
            report.AppendLine("- Quest 화질: 이미 권장 시작값");
            return;
        }

        EditorUtility.SetDirty(pipeline);
        report.AppendLine("- Quest 화질(Mobile_RPAsset): " + string.Join(", ", changes));
    }

    private static void Finish(string title, StringBuilder report)
    {
        string text = report.ToString();
        Debug.Log($"[{title}]\n{text}");
        EditorUtility.DisplayDialog(title, text, "확인");
    }
}
