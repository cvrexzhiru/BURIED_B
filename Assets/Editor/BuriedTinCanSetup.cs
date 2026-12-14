using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 6단계: 양철통(Hanging_RectTinCan)을 관 안에 매달고, 망치를 통 안에 넣고, 번호 자물쇠 퍼즐을 연결합니다.
/// 씬 YAML을 직접 고치지 않고 Unity API로 배치하며, 씬 저장은 사용자가 직접 합니다(Ctrl+S).
/// 여러 번 실행해도 같은 결과가 나오도록 프리팹 원본 값을 기준으로 다시 계산합니다.
/// </summary>
public static class BuriedTinCanSetup
{
    private const string DevScenePath = "Assets/Scenes/SampleScene_WorldFramePrototype.unity";
    private const string PrefabPath = "Assets/_Project/Prefabs/Hanging_RectTinCan.prefab";

    /// <summary>
    /// 통 전체 크기 배율. 0.62배면 약 0.22×0.17×0.22m입니다(2026-12-10 VR 확인 후 0.88배에서 줄임, 관 안을 덜 가리게).
    /// 망치(약 0.28m)가 통보다 길면 통 바로 아래에 숨겨 두었다가 뚜껑이 열리면 떨어지게 합니다.
    /// </summary>
    private const float CanScale = 0.62f;
    /// <summary>통 몸체 높이 배율. 원본 높이(0.45m)를 그대로 쓰면 관(높이 0.5m)을 거의 막으므로 낮춥니다.</summary>
    private const float BodyHeightScale = 0.6f;
    /// <summary>통 윗면과 관 뚜껑 사이 기본 간격(m)</summary>
    private const float TopGap = 0.012f;
    /// <summary>
    /// 체인이 보이도록 통을 더 내리는 거리(m, 2026-12-14). 천장 판·체인(TinCanChain)이 뚜껑 안쪽면과 통 윗면을 잇습니다.
    /// 원래 연결 막대 모델(Ceiling_Mount)은 길이가 고정이라 뚜껑을 뚫고 나가므로 숨깁니다.
    /// </summary>
    private const float HangDrop = 0.06f;
    /// <summary>통 왼쪽 면과 관 왼쪽 벽 사이 간격(m)</summary>
    private const float SideGap = 0.02f;
    /// <summary>관 길이 방향 위치: 관 가운데에서 머리 쪽(-)으로 옮기는 거리(m). 누운 채 팔이 닿도록 조금 머리 쪽에 둡니다.</summary>
    private const float LengthOffsetFromCenter = -0.2f;
    /// <summary>망치와 통 바닥 사이 간격(m)</summary>
    private const float HammerFloorGap = 0.015f;

    [MenuItem("BURIED/개발 씬/9. 양철통 자물쇠·망치 넣기 (6단계)")]
    private static void SetupTinCan()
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

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("BURIED", $"양철통 프리팹을 찾지 못했습니다: {PrefabPath}", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 양철통 자물쇠",
                "다음 작업을 합니다.\n\n" +
                "1) 양철통을 관 가운데쯤(조금 머리 쪽) 왼쪽 위에 매답니다. 자물쇠가 플레이어 쪽을 봅니다.\n" +
                $"2) 크기: 전체 {CanScale}배, 몸체 높이 {BodyHeightScale}배(관 높이에 맞춤). 망치가 눕혀 들어갑니다.\n" +
                "3) 망치를 통 안(통보다 길면 통 바로 아래)에 숨겨 둡니다(자물쇠가 풀려 뚜껑이 열리면 떨어짐).\n" +
                "4) 번호 자물쇠(CombinationLockPuzzle)를 붙이고 연결합니다. 안내 문구는 기본값으로 맞춥니다.\n" +
                $"5) 통을 뚜껑 아래 {(TopGap + HangDrop) * 100f:F1}cm에 매달고, 원래 연결 막대를 숨긴 뒤 실행 중에 천장 판·체인(TinCanChain)을 만듭니다.\n" +
                "   메뉴 10(단서)도 다시 실행해 순서 그림 위치를 맞추세요.\n\n" +
                "씬은 저장하지 않습니다. 결과 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        PcSimulatorHandControls hands = FindInScene<PcSimulatorHandControls>(scene);
        // PlayArea·TrackingCamera는 게임 어셈블리 내부(internal) 접근자라 에디터에서는 직렬화 값으로 읽습니다.
        var handsSerialized = hands != null ? new SerializedObject(hands) : null;
        BoxCollider area = handsSerialized?.FindProperty("playArea")?.objectReferenceValue as BoxCollider;
        Camera viewCamera = handsSerialized?.FindProperty("viewCamera")?.objectReferenceValue as Camera;
        if (viewCamera == null)
            viewCamera = Camera.main;
        if (area == null || viewCamera == null)
        {
            EditorUtility.DisplayDialog("BURIED", "관 내부 영역(PcSimulatorHandControls의 Play Area) 또는 카메라를 찾지 못했습니다.", "확인");
            return;
        }

        // 1) 양철통 인스턴스
        HangingTinCanController can = FindInScene<HangingTinCanController>(scene);
        GameObject root;
        if (can != null)
        {
            root = can.gameObject;
            report.AppendLine($"- 기존 양철통 사용: {root.name}");
        }
        else
        {
            root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(root, "Create Hanging_RectTinCan");
            can = root.GetComponent<HangingTinCanController>();
            report.AppendLine("- 양철통 프리팹을 씬에 추가");
        }

        Transform body = FindChildRecursive(root.transform, "RectCan_Body");
        Transform mount = FindChildRecursive(root.transform, "Ceiling_Mount");
        Transform lid = FindChildRecursive(root.transform, "Bottom_Lid");
        Transform padlock = FindChildRecursive(root.transform, "Combination_Padlock");
        Transform prefabBody = FindChildRecursive(prefab.transform, "RectCan_Body");
        Transform prefabMount = FindChildRecursive(prefab.transform, "Ceiling_Mount");
        if (body == null || lid == null || padlock == null || prefabBody == null)
        {
            EditorUtility.DisplayDialog("BURIED", "양철통 안의 RectCan_Body / Bottom_Lid / Combination_Padlock을 찾지 못했습니다.", "확인");
            return;
        }

        // 2) 몸체 높이 줄이기: 바닥(뚜껑 쪽)은 그대로 두고 위쪽을 낮춥니다. 연결 막대는 새 윗면에 붙입니다.
        Undo.RecordObjects(new Object[] { root.transform, body, mount != null ? mount : body }, "Resize tin can");
        float minLocal = prefabBody.GetComponents<BoxCollider>().Select(c => c.center.z - c.size.z * 0.5f).DefaultIfEmpty(-0.45f).Min();
        float bottom = prefabBody.localPosition.z + minLocal * prefabBody.localScale.z;
        body.localScale = new Vector3(prefabBody.localScale.x, prefabBody.localScale.y, prefabBody.localScale.z * BodyHeightScale);
        body.localPosition = new Vector3(prefabBody.localPosition.x, prefabBody.localPosition.y,
            bottom - minLocal * body.localScale.z);
        if (mount != null && prefabMount != null)
        {
            float rodAboveBody = prefabMount.localPosition.z - prefabBody.localPosition.z;
            mount.localPosition = new Vector3(prefabMount.localPosition.x, prefabMount.localPosition.y,
                body.localPosition.z + rodAboveBody);
        }

        report.AppendLine($"- 크기: 전체 {CanScale}배, 몸체 높이 {BodyHeightScale}배");

        // 3) 방향: 자물쇠가 플레이어(관 머리 쪽)를 보게 돌립니다.
        Vector3 up = area.transform.up;
        Vector3 viewForward = Vector3.ProjectOnPlane(viewCamera.transform.forward, up);
        if (viewForward.sqrMagnitude < 0.01f)
            viewForward = Vector3.ProjectOnPlane(area.transform.forward, up);
        viewForward.Normalize();
        Vector3 viewRight = Vector3.Cross(up, viewForward).normalized;

        root.transform.localScale = Vector3.one * CanScale;
        root.transform.rotation = Quaternion.identity;
        Bounds unrotated = CanBounds(body, lid);
        Vector3 lockDirection = Vector3.ProjectOnPlane(padlock.position - unrotated.center, up);
        float yaw = lockDirection.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(lockDirection, -viewForward, up) : 0f;
        root.transform.rotation = Quaternion.AngleAxis(yaw, up);

        // 4) 위치: 위쪽은 뚜껑 바로 아래, 왼쪽 벽에 붙이고, 관 가운데에서 조금 머리 쪽.
        Bounds interior = area.bounds;
        Bounds canBounds = CanBounds(body, lid);
        Range(interior, up, out float interiorDown, out float interiorTop);
        Range(interior, viewRight, out float interiorLeft, out _);
        float interiorMid = Vector3.Dot(interior.center, viewForward);
        Range(canBounds, up, out _, out float canTop);
        Range(canBounds, viewRight, out float canLeft, out _);
        float canMid = Vector3.Dot(canBounds.center, viewForward);

        Vector3 move = up * (interiorTop - TopGap - HangDrop - canTop) +
                       viewRight * (interiorLeft + SideGap - canLeft) +
                       viewForward * (interiorMid + LengthOffsetFromCenter - canMid);
        root.transform.position += move;
        canBounds = CanBounds(body, lid);
        Range(canBounds, up, out float canBottom, out canTop);
        report.AppendLine($"- 위치: 관 기준 {area.transform.InverseTransformPoint(canBounds.center):F2}, " +
                          $"크기 {canBounds.size:F2}m, 통 아래와 관 바닥 사이 {canBottom - interiorDown:F2}m");

        // 5) 망치를 통 안에 눕혀 넣고 처음에는 숨깁니다.
        HammerObjective hammer = FindInScene<HammerObjective>(scene);
        if (hammer != null)
        {
            Undo.RecordObject(hammer.transform, "Move hammer into tin can");
            Bounds hammerBounds = RendererBounds(hammer.gameObject);
            float hammerHalfHeight = Mathf.Abs(Vector3.Dot(hammerBounds.extents, up));
            Vector3 room = canBounds.size - hammerBounds.size;
            bool fitsInside = room.x > 0.02f && room.z > 0.02f && room.y > 0f;
            Vector3 target = canBounds.center;
            if (fitsInside)
            {
                float lidThickness = 0.015f * CanScale;
                target += up * ((canBottom + lidThickness + HammerFloorGap + hammerHalfHeight) - Vector3.Dot(canBounds.center, up));
            }
            else
            {
                // 통보다 긴 망치는 통 바닥 뚜껑 바로 아래에 숨깁니다. 뚜껑이 열리면 통에서 빠져나온 것처럼 떨어집니다.
                float below = canBottom - HammerFloorGap - hammerHalfHeight;
                target += up * (Mathf.Max(below, interiorDown + hammerHalfHeight + 0.005f) - Vector3.Dot(canBounds.center, up));
            }

            hammer.transform.position += target - hammerBounds.center;

            // 관 벽 안쪽(1cm 여유)으로 들어오게 좌우·앞뒤를 맞춥니다.
            hammerBounds = RendererBounds(hammer.gameObject);
            Vector3 push = Vector3.zero;
            foreach (Vector3 axis in new[] { viewRight, viewForward })
            {
                Range(hammerBounds, axis, out float hMin, out float hMax);
                Range(interior, axis, out float iMin, out float iMax);
                if (hMin < iMin + 0.01f)
                    push += axis * (iMin + 0.01f - hMin);
                else if (hMax > iMax - 0.01f)
                    push += axis * (iMax - 0.01f - hMax);
            }

            hammer.transform.position += push;

            report.AppendLine(fitsInside
                ? $"- 망치를 통 안으로 옮김 (망치 {hammerBounds.size:F2}m, 남는 공간 {room:F2}m)"
                : $"- 망치({hammerBounds.size:F2}m)가 통({canBounds.size:F2}m)보다 길어 통 바로 아래에 숨김(뚜껑이 열리면 떨어짐)");

            var hammerSerialized = new SerializedObject(hammer);
            SetBool(hammerSerialized, "startAvailable", false, report, "망치: 처음에는 숨김(통 안)");
            SetEnum(hammerSerialized, "hintTiming", (int)HammerObjective.HintTiming.OnHammerRevealed, report,
                "망치 안내 문구: 망치가 떨어질 때");
            hammerSerialized.ApplyModifiedProperties();
        }
        else
        {
            report.AppendLine("- [확인 필요] HammerObjective(망치)를 찾지 못했습니다. 메뉴 4번을 먼저 실행하세요.");
        }

        // 5-1) 천장 판·체인: 원래 연결 막대는 숨기고(Collider도 끔) 실행 중에 체인을 만듭니다.
        if (mount != null)
        {
            var mountRenderer = mount.GetComponent<Renderer>();
            if (mountRenderer != null && mountRenderer.enabled)
            {
                Undo.RecordObject(mountRenderer, "Hide ceiling mount");
                mountRenderer.enabled = false;
            }

            foreach (Collider mountCollider in mount.GetComponents<Collider>())
            {
                if (!mountCollider.enabled)
                    continue;
                Undo.RecordObject(mountCollider, "Disable ceiling mount collider");
                mountCollider.enabled = false;
            }

            report.AppendLine("- 원래 연결 막대(Ceiling_Mount) 숨김·Collider 끔(뚜껑을 뚫고 나가던 부분)");
        }

        TinCanChain chain = root.GetComponent<TinCanChain>();
        if (chain == null)
            chain = Undo.AddComponent<TinCanChain>(root);
        var chainSerialized = new SerializedObject(chain);
        SetReference(chainSerialized, "coffinInterior", area, "관 내부 영역", report);
        SetReference(chainSerialized, "attachPoint", body, "통 윗면(RectCan_Body)", report);
        SetReference(chainSerialized, "materialSource", mount != null ? mount.GetComponent<Renderer>() : null,
            "체인 재질 바탕(Ceiling_Mount)", report);
        chainSerialized.ApplyModifiedProperties();
        report.AppendLine($"- 천장 판·체인 연결: 뚜껑 안쪽면 ~ 통 윗면 약 {(TopGap + HangDrop) * 100f:F1}cm (실행할 때 만들어짐)");

        // 6) 번호 자물쇠 연결
        CombinationLockPuzzle puzzle = root.GetComponent<CombinationLockPuzzle>();
        if (puzzle == null)
        {
            puzzle = Undo.AddComponent<CombinationLockPuzzle>(root);
            report.AppendLine("- CombinationLockPuzzle 추가 (번호는 메뉴 10번 단서가 정함, 단서가 없으면 119)");
        }

        var serialized = new SerializedObject(puzzle);
        SetReference(serialized, "tinCan", can, "HangingTinCanController", report);
        SetReference(serialized, "padlockCollider", padlock.GetComponent<Collider>(), "자물쇠 Collider", report);
        SetReference(serialized, "hammer", hammer, "망치", report);
        SetReference(serialized, "gameFlow", FindInScene<GameFlowManager>(scene), "GameFlowManager", report);
        SetReference(serialized, "hint", FindInScene<HintPresenter>(scene), "HintPresenter", report);
        SetReference(serialized, "textSettings", FindInScene<UiTextSettings>(scene), "UiTextSettings", report);
        SetReference(serialized, "handSource", hands, "PcSimulatorHandControls", report);
        SetReference(serialized, "screenFader", FindInScene<ScreenFader>(scene), "ScreenFader", report);
        SerializedProperty lids = serialized.FindProperty("lidColliders");
        Collider[] lidColliders = lid.GetComponents<Collider>();
        lids.arraySize = lidColliders.Length;
        for (int i = 0; i < lidColliders.Length; i++)
            lids.GetArrayElementAtIndex(i).objectReferenceValue = lidColliders[i];
        CopyDefaultTexts(serialized, report);
        serialized.ApplyModifiedProperties();
        report.AppendLine($"- 바닥 뚜껑 Collider {lidColliders.Length}개 연결(열릴 때 꺼서 망치가 걸리지 않게 함)");

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. 확인 후 Ctrl+S로 저장하세요.");
        string text = report.ToString();
        Debug.Log("[BURIED 양철통]\n" + text);
        EditorUtility.DisplayDialog("BURIED 양철통 자물쇠", text, "확인");
    }

    /// <summary>안내·번호판 문구를 스크립트 기본값으로 맞춥니다(씬에 예전 문구가 저장돼 있으면 새 문구로 바뀜).</summary>
    private static void CopyDefaultTexts(SerializedObject target, StringBuilder report)
    {
        var temp = new GameObject("TempCombinationLockDefaults") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var defaults = new SerializedObject(temp.AddComponent<CombinationLockPuzzle>());
            int changed = 0;
            foreach (string name in new[]
                     {
                         "approachVrKorean", "approachVrEnglish", "approachPcKorean", "approachPcEnglish",
                         "panelVrKorean", "panelVrEnglish", "panelPcKorean", "panelPcEnglish",
                         "titleKorean", "titleEnglish", "openedKorean", "openedEnglish"
                     })
            {
                SerializedProperty from = defaults.FindProperty(name);
                SerializedProperty to = target.FindProperty(name);
                if (from == null || to == null || to.stringValue == from.stringValue)
                    continue;
                to.stringValue = from.stringValue;
                changed++;
            }

            report.AppendLine(changed > 0 ? $"- 자물쇠 문구 {changed}개를 기본값으로 맞춤" : "- 자물쇠 문구: 기본값과 같음");
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    private static Bounds CanBounds(Transform body, Transform lid)
    {
        var renderers = new List<Renderer>();
        renderers.AddRange(body.GetComponentsInChildren<Renderer>(true));
        renderers.AddRange(lid.GetComponentsInChildren<Renderer>(true));
        Bounds bounds = renderers.Count > 0 ? renderers[0].bounds : new Bounds(body.position, Vector3.zero);
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        // 꺼 둔 임시 도형(Handle/Head 상자 등)은 크기를 재지 않습니다.
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    /// <summary>상자(bounds)를 축 방향으로 투영한 최소·최대값입니다.</summary>
    private static void Range(Bounds bounds, Vector3 axis, out float min, out float max)
    {
        float center = Vector3.Dot(bounds.center, axis);
        float extent = Mathf.Abs(bounds.extents.x * axis.x) + Mathf.Abs(bounds.extents.y * axis.y) +
                       Mathf.Abs(bounds.extents.z * axis.z);
        min = center - extent;
        max = center + extent;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        return Object
            .FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene);
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;
            Transform found = FindChildRecursive(child, childName);
            if (found != null)
                return found;
        }

        return null;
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

        property.objectReferenceValue = value;
    }

    private static void SetBool(SerializedObject serialized, string path, bool value, StringBuilder report, string label)
    {
        SerializedProperty property = serialized.FindProperty(path);
        if (property == null)
        {
            report.AppendLine($"- [실패] {path} 필드를 찾지 못했습니다.");
            return;
        }

        property.boolValue = value;
        report.AppendLine($"- {label}");
    }

    private static void SetEnum(SerializedObject serialized, string path, int value, StringBuilder report, string label)
    {
        SerializedProperty property = serialized.FindProperty(path);
        if (property == null)
        {
            report.AppendLine($"- [실패] {path} 필드를 찾지 못했습니다.");
            return;
        }

        property.enumValueIndex = value;
        report.AppendLine($"- {label}");
    }
}
