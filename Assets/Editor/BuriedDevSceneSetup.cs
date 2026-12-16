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
        LighterInteractionController lighter = FindLighterInteraction(scene);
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

        LighterInteractionController lighter = FindLighterInteraction(scene);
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

        ReportGameFlow(scene, report);
        ReportHammerCycle(scene, report);
        Finish(report);
    }

    [MenuItem("BURIED/개발 씬/3. 게임 흐름 오브젝트 추가 (4단계)")]
    private static void SetupGameFlow()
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

        if (!EditorUtility.DisplayDialog("BURIED 게임 흐름 설정",
                "다음 작업을 합니다.\n\n" +
                "1) 씬에 'GameFlow' 오브젝트를 만들고 GameFlowManager, ScreenFader, EyeOpeningEffect를 붙입니다. 이미 있으면 그대로 씁니다.\n" +
                "2) OxygenManager, LighterInteractionController, StartGame 입력을 연결합니다.\n" +
                "3) OxygenManager의 '시작하자마자 감소'를 끕니다(눈 뜨기 연출이 끝난 뒤부터 연료가 줄어듭니다).\n\n" +
                "씬은 저장하지 않습니다. 결과 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        GameFlowManager flow = FindInScene<GameFlowManager>(scene);
        GameObject host;
        if (flow != null)
        {
            host = flow.gameObject;
            report.AppendLine($"- 기존 GameFlowManager 사용: {host.name}");
        }
        else
        {
            host = new GameObject("GameFlow");
            SceneManager.MoveGameObjectToScene(host, scene);
            Undo.RegisterCreatedObjectUndo(host, "Create GameFlow");
            report.AppendLine("- 'GameFlow' 오브젝트 생성");
        }

        ScreenFader fader = GetOrAdd<ScreenFader>(host, report);
        EyeOpeningEffect eyes = GetOrAdd<EyeOpeningEffect>(host, report);
        flow = GetOrAdd<GameFlowManager>(host, report);

        OxygenManager oxygen = FindInScene<OxygenManager>(scene);
        LighterInteractionController lighter = FindLighterInteraction(scene);
        InputActionReference startReference = AssetDatabase.LoadAllAssetsAtPath(InputAssetPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == "StartGame");

        var serialized = new SerializedObject(flow);
        SetReference(serialized, "screenFader", fader, "ScreenFader", report);
        SetReference(serialized, "eyeOpening", eyes, "EyeOpeningEffect", report);
        SetReference(serialized, "oxygenManager", oxygen, "OxygenManager", report);
        SetReference(serialized, "lighterInteraction", lighter, "LighterInteractionController", report);
        SetReference(serialized, "startAction", startReference, "StartGame 입력", report);
        serialized.ApplyModifiedProperties();

        if (oxygen != null)
        {
            var oxygenSerialized = new SerializedObject(oxygen);
            SerializedProperty depleteOnStart = oxygenSerialized.FindProperty("depleteOnStart");
            if (depleteOnStart != null && depleteOnStart.boolValue)
            {
                depleteOnStart.boolValue = false;
                oxygenSerialized.ApplyModifiedProperties();
                report.AppendLine("- OxygenManager: 시작하자마자 감소 → 끔 (눈 뜨기 후 시작)");
            }
            else
            {
                report.AppendLine("- OxygenManager: 이미 눈 뜨기 후 시작으로 설정됨");
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = host;
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. 확인 후 Ctrl+S로 저장하세요.");
        Finish(report);
    }

    private const string MaterialFolder = "Assets/ProjectOwned/Materials";
    private const string LidSurfaceName = "CoffinInteriorCover";

    [MenuItem("BURIED/개발 씬/4. 망치·관 파괴·탈출 오브젝트 추가 (5단계)")]
    private static void SetupHammerCycle()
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

        GameFlowManager flow = FindInScene<GameFlowManager>(scene);
        LighterInteractionController lighter = FindLighterInteraction(scene);
        if (flow == null || lighter == null)
        {
            EditorUtility.DisplayDialog("BURIED",
                "GameFlowManager 또는 라이터(LighterInteractionController)를 찾지 못했습니다.\n먼저 메뉴 1번과 3번을 실행하세요.", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 망치·관 파괴 설정",
                "다음 작업을 합니다.\n\n" +
                "1) Assets/ProjectOwned/Materials에 임시 재질 4개(망치 손잡이·머리, 금, 새는 빛)를 만듭니다. 이미 있으면 그대로 씁니다.\n" +
                "2) 관 안 오른손 옆에 임시 망치 'Hammer'(기본 도형)를 만들고 라이터와 같은 잡기 설정을 복사합니다.\n" +
                "3) 관(Box)에 BreakableCoffin과 부서질 때 켜지는 빛 'BreakLight'를 추가합니다.\n" +
                "4) GameFlow에 HintPresenter와 UiTextSettings를 추가하고 서로 연결합니다.\n\n" +
                "이미 있는 것은 새로 만들지 않고 연결만 확인합니다. 씬은 저장하지 않습니다. 결과 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        // 관 정보는 라이터 설정에서 가져옵니다.
        var lighterSerialized = new SerializedObject(lighter);
        BoxCollider interior = lighterSerialized.FindProperty("coffinInterior").objectReferenceValue as BoxCollider;
        if (interior == null)
        {
            report.AppendLine("- [실패] 라이터의 coffinInterior(관 안쪽 BoxCollider)가 비어 있어 진행할 수 없습니다.");
            Finish(report);
            return;
        }

        Transform coffinRoot = interior.transform;
        Transform lidSurface = FindChildRecursive(coffinRoot, LidSurfaceName);
        report.AppendLine(lidSurface != null
            ? $"- 관 뚜껑 면: {lidSurface.name}"
            : $"- [확인 필요] '{LidSurfaceName}'을(를) 찾지 못했습니다. BreakableCoffin의 Lid Surface를 직접 연결하세요.");

        // 1) 재질
        Material handleMaterial = GetOrCreateMaterial("M_HammerHandle", false, new Color(0.36f, 0.22f, 0.12f), 0f, 0.3f, report);
        Material headMaterial = GetOrCreateMaterial("M_HammerHead", false, new Color(0.38f, 0.38f, 0.4f), 0.8f, 0.55f, report);
        Material crackMaterial = GetOrCreateMaterial("M_LidCrack", false, new Color(0.03f, 0.025f, 0.02f), 0f, 0f, report);
        Material leakMaterial = GetOrCreateMaterial("M_LidLightLeak", true, new Color(1f, 0.92f, 0.75f), 0f, 0f, report);

        // 4) 문구 설정 (망치보다 먼저 만들어 연결에 씁니다)
        GameObject flowHost = flow.gameObject;
        UiTextSettings textSettings = GetOrAdd<UiTextSettings>(flowHost, report);
        HintPresenter hint = GetOrAdd<HintPresenter>(flowHost, report);
        ScreenFader fader = flowHost.GetComponent<ScreenFader>();
        var hintSerialized = new SerializedObject(hint);
        SetReference(hintSerialized, "textSettings", textSettings, "안내 문구: UiTextSettings", report);
        SetReference(hintSerialized, "screenFader", fader, "안내 문구: ScreenFader", report);
        hintSerialized.ApplyModifiedProperties();
        var flowSerialized = new SerializedObject(flow);
        SetReference(flowSerialized, "textSettings", textSettings, "게임 흐름: UiTextSettings", report);
        flowSerialized.ApplyModifiedProperties();

        // 3) 관 파괴
        BreakableCoffin coffin = coffinRoot.GetComponent<BreakableCoffin>();
        if (coffin == null)
        {
            coffin = Undo.AddComponent<BreakableCoffin>(coffinRoot.gameObject);
            report.AppendLine($"- {coffinRoot.name}에 BreakableCoffin 추가");
        }
        else
        {
            report.AppendLine($"- 기존 BreakableCoffin 사용 ({coffinRoot.name})");
        }

        Light breakLight = FindChildRecursive(coffinRoot, "BreakLight")?.GetComponent<Light>();
        if (breakLight == null)
        {
            var lightObject = new GameObject("BreakLight");
            Undo.RegisterCreatedObjectUndo(lightObject, "Create BreakLight");
            lightObject.transform.SetParent(coffinRoot, false);
            float lidHeight = interior.center.y + interior.size.y * 0.5f;
            lightObject.transform.localPosition = interior.center + Vector3.up * (lidHeight + 0.6f);
            lightObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // 관 안쪽(아래)을 향함
            breakLight = lightObject.AddComponent<Light>();
            breakLight.type = LightType.Spot;
            breakLight.spotAngle = 110f;
            breakLight.range = 3f;
            breakLight.color = new Color(1f, 0.95f, 0.85f);
            breakLight.intensity = 0f;
            breakLight.shadows = LightShadows.None; // Quest 성능을 위해 그림자 없음
            breakLight.enabled = false;
            report.AppendLine("- 'BreakLight'(스포트 조명, 꺼진 상태, 그림자 없음) 추가");
        }

        var coffinSerialized = new SerializedObject(coffin);
        SetReference(coffinSerialized, "gameFlow", flow, "관 파괴: GameFlowManager", report);
        SetReference(coffinSerialized, "coffinInterior", interior, "관 파괴: 관 안쪽", report);
        if (lidSurface != null)
        {
            SetReference(coffinSerialized, "lidSurface", lidSurface, "관 파괴: 뚜껑 면", report);
            SetArrayIfEmpty(coffinSerialized, "lidRenderers", lidSurface.GetComponents<Renderer>(), "관 파괴: 뚜껑 Renderer", report);
            SetArrayIfEmpty(coffinSerialized, "lidColliders", lidSurface.GetComponents<Collider>(), "관 파괴: 뚜껑 Collider", report);
        }

        MeshFilter coffinMesh = coffinRoot.GetComponent<MeshFilter>();
        if (coffinMesh != null)
            SetArrayIfEmpty(coffinSerialized, "openTopMeshes", new Object[] { coffinMesh }, "관 파괴: 위쪽을 열 관 메시", report);
        SetReference(coffinSerialized, "crackMaterial", crackMaterial, "관 파괴: 금 재질", report);
        SetReference(coffinSerialized, "lightLeakMaterial", leakMaterial, "관 파괴: 새는 빛 재질", report);
        SetReference(coffinSerialized, "breakLight", breakLight, "관 파괴: 부서질 때 빛", report);
        coffinSerialized.ApplyModifiedProperties();

        // 2) 망치
        HammerStrike strike = FindInScene<HammerStrike>(scene);
        GameObject hammer;
        Transform head;
        if (strike != null)
        {
            hammer = strike.gameObject;
            head = FindChildRecursive(hammer.transform, "Head");
            report.AppendLine($"- 기존 망치 사용: {hammer.name}");
        }
        else
        {
            hammer = CreatePlaceholderHammer(coffinRoot, interior, handleMaterial, headMaterial, out head);
            report.AppendLine("- 임시 망치 'Hammer' 생성 (손잡이 26cm, 관 안 오른손 옆 바닥 쪽)");
        }

        LighterInteractionController hammerGrab = hammer.GetComponent<LighterInteractionController>();
        if (hammerGrab == null)
        {
            hammerGrab = Undo.AddComponent<LighterInteractionController>(hammer);
            // 손 연결, 잡기 입력, 잡기 거리, 관 경계는 라이터와 같게 복사하고 물체 고유 값만 바꿉니다.
            EditorUtility.CopySerialized(lighter, hammerGrab);
            var grabSerialized = new SerializedObject(hammerGrab);
            grabSerialized.FindProperty("lighterBody").objectReferenceValue = hammer.GetComponent<Rigidbody>();
            SerializedProperty colliders = grabSerialized.FindProperty("lighterColliders");
            Collider[] hammerColliders = hammer.GetComponentsInChildren<Collider>(true);
            colliders.arraySize = hammerColliders.Length;
            for (int i = 0; i < hammerColliders.Length; i++)
                colliders.GetArrayElementAtIndex(i).objectReferenceValue = hammerColliders[i];
            // 수평으로 눕혀 쥐고 때리는 면이 뚜껑을 보게 합니다(손잡이 축 = 로컬 Y). 때리는 면 자동 감지·휘두르기·떨어짐은 메뉴 6번.
            grabSerialized.FindProperty("alignLongAxisToCoffinUp").boolValue = true;
            grabSerialized.FindProperty("lighterLongitudinalLocalAxis").vector3Value = Vector3.up;
            grabSerialized.FindProperty("alignFaceToView").boolValue = true;
            grabSerialized.FindProperty("faceLocalAxis").vector3Value = Vector3.right;
            grabSerialized.FindProperty("holdLevelFaceUp").boolValue = true;
            grabSerialized.FindProperty("logDiagnostics").boolValue = false;
            grabSerialized.FindProperty("leftHand.gripPose").objectReferenceValue = null;
            grabSerialized.FindProperty("rightHand.gripPose").objectReferenceValue = null;
            grabSerialized.ApplyModifiedPropertiesWithoutUndo();
            report.AppendLine("- 망치에 잡기 컴포넌트 추가 (라이터의 손·입력·거리 설정 복사, 진단 로그 끔, 머리가 위로 오게 세워 쥐기)");
        }

        if (strike == null)
            strike = Undo.AddComponent<HammerStrike>(hammer);
        var strikeSerialized = new SerializedObject(strike);
        SetReference(strikeSerialized, "grab", hammerGrab, "망치 타격: 잡기", report);
        SetReference(strikeSerialized, "headPoint", head, "망치 타격: 머리", report);
        SetReference(strikeSerialized, "coffinInterior", interior, "망치 타격: 관 안쪽", report);
        SetReference(strikeSerialized, "target", coffin, "망치 타격: 관", report);
        strikeSerialized.ApplyModifiedProperties();

        HammerObjective objective = hammer.GetComponent<HammerObjective>();
        if (objective == null)
            objective = Undo.AddComponent<HammerObjective>(hammer);
        var objectiveSerialized = new SerializedObject(objective);
        SetReference(objectiveSerialized, "gameFlow", flow, "망치 목표: GameFlowManager", report);
        SetReference(objectiveSerialized, "grab", hammerGrab, "망치 목표: 잡기", report);
        SetReference(objectiveSerialized, "hint", hint, "망치 목표: 안내 문구", report);
        SetReference(objectiveSerialized, "coffin", coffin, "망치 목표: 관", report);
        objectiveSerialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = hammer;
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. Scene 뷰에서 망치 위치를 확인한 뒤 Ctrl+S로 저장하세요.");
        Finish(report);
    }

    private static GameObject CreatePlaceholderHammer(Transform coffinRoot, BoxCollider interior,
        Material handleMaterial, Material headMaterial, out Transform head)
    {
        var hammer = new GameObject("Hammer");
        Undo.RegisterCreatedObjectUndo(hammer, "Create Hammer");
        SceneManager.MoveGameObjectToScene(hammer, coffinRoot.gameObject.scene);

        // 관 기준 오른쪽(+x), 허리 쪽, 바닥보다 조금 위. 시작하면 바닥으로 떨어집니다.
        Vector3 localPosition = interior.center + new Vector3(0.2f, -interior.size.y * 0.5f + 0.08f, -0.25f);
        hammer.transform.SetPositionAndRotation(
            coffinRoot.TransformPoint(localPosition),
            coffinRoot.rotation * Quaternion.Euler(90f, 0f, 0f)); // 손잡이(로컬 Y)를 관 길이 방향으로 눕힘

        var body = hammer.AddComponent<Rigidbody>();
        body.mass = 0.6f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        handle.name = "Handle";
        handle.transform.SetParent(hammer.transform, false);
        handle.transform.localPosition = Vector3.zero;
        handle.transform.localScale = new Vector3(0.03f, 0.26f, 0.03f);
        handle.GetComponent<MeshRenderer>().sharedMaterial = handleMaterial;

        GameObject headObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        headObject.name = "Head";
        headObject.transform.SetParent(hammer.transform, false);
        headObject.transform.localPosition = new Vector3(0f, 0.14f, 0f);
        headObject.transform.localScale = new Vector3(0.11f, 0.04f, 0.04f);
        headObject.GetComponent<MeshRenderer>().sharedMaterial = headMaterial;

        head = headObject.transform;
        return hammer;
    }

    private static Material GetOrCreateMaterial(string name, bool unlit, Color color, float metallic, float smoothness,
        StringBuilder report)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (shader == null)
        {
            report.AppendLine($"- [확인 필요] URP 셰이더를 찾지 못해 {name} 재질을 만들지 못했습니다.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/ProjectOwned", "Materials");

        var material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        if (!unlit)
        {
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
        }

        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        report.AppendLine($"- 재질 생성: {path}");
        return material;
    }

    private static void SetArrayIfEmpty(SerializedObject serialized, string path, Object[] values, string label,
        StringBuilder report)
    {
        SerializedProperty property = serialized.FindProperty(path);
        if (property == null || !property.isArray)
        {
            report.AppendLine($"- [실패] {path} 필드를 찾지 못했습니다.");
            return;
        }

        if (property.arraySize > 0)
        {
            report.AppendLine($"- {label}: 이미 {property.arraySize}개 연결됨, 유지");
            return;
        }

        Object[] valid = values.Where(v => v != null).ToArray();
        property.arraySize = valid.Length;
        for (int i = 0; i < valid.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = valid[i];
        report.AppendLine($"- {label}: {valid.Length}개 연결");
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        foreach (Transform child in root)
        {
            if (child.name == childName)
                return child;
            Transform found = FindChildRecursive(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void ReportHammerCycle(Scene scene, StringBuilder report)
    {
        HammerStrike strike = FindInScene<HammerStrike>(scene);
        if (strike == null)
        {
            report.AppendLine("- [확인 필요] 망치(HammerStrike)가 없습니다 (메뉴 4번으로 추가).");
            return;
        }

        var strikeSerialized = new SerializedObject(strike);
        ReportReference(strikeSerialized, "grab", "망치: 잡기", report);
        ReportReference(strikeSerialized, "headPoint", "망치: 머리", report);
        ReportReference(strikeSerialized, "coffinInterior", "망치: 관 안쪽", report);
        ReportReference(strikeSerialized, "target", "망치: 관(BreakableCoffin)", report);

        HammerObjective objective = strike.GetComponent<HammerObjective>();
        if (objective != null)
        {
            var objectiveSerialized = new SerializedObject(objective);
            ReportReference(objectiveSerialized, "gameFlow", "망치 목표: GameFlowManager", report);
            ReportReference(objectiveSerialized, "hint", "망치 목표: 안내 문구", report);
            SerializedProperty available = objectiveSerialized.FindProperty("startAvailable");
            SerializedProperty timing = objectiveSerialized.FindProperty("hintTiming");
            if (available != null && timing != null)
                report.AppendLine($"- [참고] 망치 처음부터 있음: {available.boolValue}, 안내 시점: {timing.enumDisplayNames[timing.enumValueIndex]}");
        }
        else
        {
            report.AppendLine("- [확인 필요] 망치에 HammerObjective가 없습니다.");
        }

        BreakableCoffin coffin = FindInScene<BreakableCoffin>(scene);
        if (coffin != null)
        {
            var coffinSerialized = new SerializedObject(coffin);
            ReportReference(coffinSerialized, "gameFlow", "관 파괴: GameFlowManager", report);
            ReportReference(coffinSerialized, "lidSurface", "관 파괴: 뚜껑 면", report);
            ReportArray(coffinSerialized, "lidRenderers", "관 파괴: 뚜껑 Renderer", report);
            ReportReference(coffinSerialized, "crackMaterial", "관 파괴: 금 재질", report);
            SerializedProperty hits = coffinSerialized.FindProperty("breakAfterHits");
            if (hits != null)
                report.AppendLine($"- [참고] 부수는 데 필요한 타격: {hits.intValue}회");
        }
        else
        {
            report.AppendLine("- [확인 필요] BreakableCoffin이 없습니다.");
        }

        UiTextSettings text = FindInScene<UiTextSettings>(scene);
        if (text != null)
        {
            Object font = new SerializedObject(text).FindProperty("koreanFont").objectReferenceValue;
            report.AppendLine(font != null
                ? $"- [정상] 한글 폰트: {font.name} (문구 한국어 표시)"
                : "- [참고] 한글 폰트가 비어 있어 문구는 영어로 표시됩니다 (UiTextSettings에 한글 TTF 연결 시 한국어).");
        }
    }

    /// <summary>라이터의 잡기 컴포넌트를 찾습니다(망치에도 같은 컴포넌트가 있으므로 LighterController가 있는 쪽).</summary>
    private static LighterInteractionController FindLighterInteraction(Scene scene)
    {
        LighterInteractionController[] all = Object
            .FindObjectsByType<LighterInteractionController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.gameObject.scene == scene)
            .ToArray();
        return all.FirstOrDefault(c => c.GetComponent<LighterController>() != null)
            ?? all.FirstOrDefault(c => c.GetComponent<HammerStrike>() == null);
    }

    private static void ReportGameFlow(Scene scene, StringBuilder report)
    {
        GameFlowManager flow = FindInScene<GameFlowManager>(scene);
        if (flow == null)
        {
            report.AppendLine("- [확인 필요] GameFlowManager가 없습니다 (메뉴 3번으로 추가).");
            return;
        }

        var serialized = new SerializedObject(flow);
        ReportReference(serialized, "screenFader", "게임 흐름: ScreenFader", report);
        ReportReference(serialized, "eyeOpening", "게임 흐름: EyeOpeningEffect", report);
        ReportReference(serialized, "oxygenManager", "게임 흐름: OxygenManager", report);
        ReportReference(serialized, "lighterInteraction", "게임 흐름: 라이터", report);
        ReportReference(serialized, "startAction", "게임 흐름: StartGame 입력", report);

        SerializedProperty skip = serialized.FindProperty("devSkipIntroInEditor");
        if (skip != null && skip.boolValue)
            report.AppendLine("- [참고] 개발용 '인트로 건너뛰기'가 켜져 있습니다 (에디터에서만 적용).");

        OxygenManager oxygen = FindInScene<OxygenManager>(scene);
        if (oxygen != null)
        {
            SerializedProperty depleteOnStart = new SerializedObject(oxygen).FindProperty("depleteOnStart");
            report.AppendLine(depleteOnStart != null && !depleteOnStart.boolValue
                ? "- [정상] 연료: 눈 뜨기 연출 후 감소 시작"
                : "- [확인 필요] 연료: Play 시작과 동시에 감소 (메뉴 3번으로 설정)");
        }
    }

    [MenuItem("BURIED/개발 씬/7. 시점 범위·산소 결핍 시야 효과 설정")]
    private static void SetupViewAndOxygenEffect()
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

        if (!EditorUtility.DisplayDialog("BURIED 시점 범위·산소 결핍",
                "다음 작업을 합니다.\n\n" +
                "1) PC 시점: 고개를 좌우로 80도까지 돌리고, 위로 115도까지 젖혀(뚜껑을 지나) 관 머리 쪽 일부를 볼 수 있게 합니다. 아래로는 45도.\n" +
                "2) GameFlow에 OxygenDeprivationEffect를 붙입니다. 남은 산소 35%부터 시야가 흐려지고 어두워지며 색이 빠지고, 3%에서 가장 심해집니다. 탈출하면 돌아옵니다.\n" +
                "   PC 테스트: F6을 누를 때마다 산소 10% 감소.\n\n" +
                "씬은 저장하지 않습니다. 결과 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        PcSimulatorHandControls pc = FindInScene<PcSimulatorHandControls>(scene);
        if (pc != null)
        {
            var pcSerialized = new SerializedObject(pc);
            pcSerialized.FindProperty("minimumYaw").floatValue = -80f;
            pcSerialized.FindProperty("maximumYaw").floatValue = 80f;
            pcSerialized.FindProperty("minimumPitch").floatValue = -115f;
            pcSerialized.FindProperty("maximumPitch").floatValue = 45f;
            pcSerialized.ApplyModifiedProperties();
            report.AppendLine("- PC 시점: 좌우 ±80도, 위로 115도(관 머리 쪽 일부), 아래로 45도");
        }
        else
        {
            report.AppendLine("- [확인 필요] PcSimulatorHandControls를 찾지 못해 시점 범위를 바꾸지 않았습니다.");
        }

        GameFlowManager flow = FindInScene<GameFlowManager>(scene);
        OxygenManager oxygen = FindInScene<OxygenManager>(scene);
        if (flow == null)
        {
            report.AppendLine("- [확인 필요] GameFlowManager가 없습니다. 메뉴 3번을 먼저 실행하세요.");
        }
        else
        {
            OxygenDeprivationEffect effect = GetOrAdd<OxygenDeprivationEffect>(flow.gameObject, report);
            var effectSerialized = new SerializedObject(effect);
            SetReference(effectSerialized, "oxygen", oxygen, "산소 결핍: OxygenManager", report);
            SetReference(effectSerialized, "gameFlow", flow, "산소 결핍: GameFlowManager", report);
            effectSerialized.ApplyModifiedProperties();

            if (oxygen != null)
            {
                float seconds = oxygen.decayRate > 0f ? oxygen.maxOxygen / oxygen.decayRate : 0f;
                SerializedProperty start = effectSerialized.FindProperty("startFraction");
                float startSeconds = seconds * (1f - start.floatValue);
                report.AppendLine($"- [참고] 산소는 약 {seconds:F0}초 동안 줄어들고, 시작 후 약 {startSeconds:F0}초부터 시야가 흐려집니다.");
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. 확인 후 Ctrl+S로 저장하세요.");
        Finish(report);
    }

    private const string KoreanFontPath = "Assets/_Project/Fonts/NanumGothic-Bold.ttf";

    [MenuItem("BURIED/개발 씬/8. 한국어 문구·한글 폰트 설정")]
    private static void SetupKoreanText()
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

        Font font = AssetDatabase.LoadAssetAtPath<Font>(KoreanFontPath);
        if (font == null)
        {
            EditorUtility.DisplayDialog("BURIED", $"한글 폰트를 찾지 못했습니다: {KoreanFontPath}", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 한국어 문구",
                "다음 작업을 합니다.\n\n" +
                "1) UiTextSettings에 한글 폰트(나눔고딕 Bold, OFL)를 연결하고 언어를 한국어로 정합니다.\n" +
                "2) 게임 안 문구를 짧은 한국어로 바꿉니다.\n" +
                "   시작: 트리거를 당겨 시작 / 안내: 망치로 관 뚜껑을 쳐서 부수세요 / 탈출: 탈출 성공, 트리거를 당겨 다시 시작\n\n" +
                "씬은 저장하지 않습니다. 결과 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();
        UiTextSettings text = FindInScene<UiTextSettings>(scene);
        if (text == null)
        {
            report.AppendLine("- [실패] UiTextSettings가 없습니다. 메뉴 4번을 먼저 실행하세요.");
            Finish(report);
            return;
        }

        var textSerialized = new SerializedObject(text);
        textSerialized.FindProperty("koreanFont").objectReferenceValue = font;
        textSerialized.FindProperty("language").enumValueIndex = (int)TextLanguage.Korean;
        textSerialized.ApplyModifiedProperties();
        report.AppendLine($"- 한글 폰트 연결: {KoreanFontPath}, 언어: 한국어");

        GameFlowManager flow = FindInScene<GameFlowManager>(scene);
        if (flow != null)
        {
            var flowSerialized = new SerializedObject(flow);
            flowSerialized.FindProperty("promptTextKorean").stringValue = "트리거를 당겨 시작\n(PC: Enter)";
            flowSerialized.FindProperty("promptText").stringValue = "Pull the trigger to start\n(PC: Enter)";
            flowSerialized.FindProperty("escapeTitleKorean").stringValue = "탈출 성공";
            flowSerialized.FindProperty("escapePromptKorean").stringValue = "트리거를 당겨 다시 시작\n(PC: Enter)";
            flowSerialized.ApplyModifiedProperties();
            report.AppendLine("- 시작·탈출 문구를 짧은 한국어로 바꿈");
        }
        else
        {
            report.AppendLine("- [확인 필요] GameFlowManager가 없어 시작·탈출 문구를 바꾸지 못했습니다.");
        }

        HammerObjective objective = FindInScene<HammerObjective>(scene);
        if (objective != null)
        {
            var objectiveSerialized = new SerializedObject(objective);
            objectiveSerialized.FindProperty("hintKorean").stringValue = "망치로 관 뚜껑을 쳐서 부수세요";
            objectiveSerialized.FindProperty("hintEnglish").stringValue = "Smash the lid with the hammer";
            objectiveSerialized.ApplyModifiedProperties();
            report.AppendLine("- 안내 문구: 망치로 관 뚜껑을 쳐서 부수세요");
        }
        else
        {
            report.AppendLine("- [확인 필요] HammerObjective가 없어 안내 문구를 바꾸지 못했습니다.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. 확인 후 Ctrl+S로 저장하세요.");
        Finish(report);
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        return Object
            .FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene);
    }

    private static T GetOrAdd<T>(GameObject host, StringBuilder report) where T : Component
    {
        T component = host.GetComponent<T>();
        if (component != null)
            return component;

        component = Undo.AddComponent<T>(host);
        report.AppendLine($"- {typeof(T).Name} 추가");
        return component;
    }

    private static void SetReference(SerializedObject serialized, string path, Object value, string label,
        StringBuilder report)
    {
        SerializedProperty property = serialized.FindProperty(path);
        if (property == null)
        {
            report.AppendLine($"- [실패] {path} 필드를 찾지 못했습니다.");
            return;
        }

        if (value == null)
        {
            report.AppendLine($"- [확인 필요] {label}을(를) 찾지 못해 연결하지 않았습니다.");
            return;
        }

        if (property.objectReferenceValue == value)
        {
            report.AppendLine($"- {label}: 이미 연결됨");
            return;
        }

        property.objectReferenceValue = value;
        report.AppendLine($"- {label} 연결");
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
