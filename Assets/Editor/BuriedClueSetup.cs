using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 6단계 단서: 관 안에 도형·숫자 단서 판 4장을 붙이고, 자물쇠가 판마다 새 번호를 쓰도록 연결합니다.
/// - 짝 그림(도형 = 숫자) 3장: 관 뚜껑(얼굴 위쪽에서 조금 발쪽), 왼쪽 벽, 오른쪽 벽(머리 쪽)
/// - 순서 그림(도형 3개 일렬) 1장: 양철통 앞면, 자물쇠 위
/// 그림은 실행할 때 ShapeCodeClues가 그리므로 여기서는 판(Quad)과 재질만 만듭니다.
/// 씬 YAML을 직접 고치지 않고 Unity API로 배치하며, 씬 저장은 사용자가 직접 합니다(Ctrl+S).
/// 여러 번 실행하면 기존 판을 지우고 다시 만듭니다.
/// </summary>
public static class BuriedClueSetup
{
    private const string DevScenePath = "Assets/Scenes/SampleScene_WorldFramePrototype.unity";
    private const string ShaderPath = "Assets/_Project/Clues/ClueReveal.shader";
    private const string MaterialPath = "Assets/_Project/Clues/M_ClueReveal.mat";
    private const string RootName = "ClueBoards";

    /// <summary>판과 붙는 면 사이 간격(m). 면과 겹쳐 깜박이지 않게 띄웁니다.</summary>
    private const float SurfaceGap = 0.003f;
    /// <summary>켜 둔 라이터가 산소를 더 쓰는 빠르기(초당). 0.1이면 내내 켜 두어도 약 3.9분 버팁니다(기본 산소 100, 초당 0.333 감소).</summary>
    private const float LighterDrain = 0.1f;

    private struct BoardSpec
    {
        internal string name;
        internal Vector3 origin;   // 관 기준 시작점(PlayArea 중심 기준, m)
        internal Vector3 direction; // 관 기준 붙일 면 방향
        internal Vector2 size;     // 가로×세로(m)
        internal bool upTowardHead; // 그림 위쪽: true면 관 머리 쪽(뚜껑을 올려다볼 때), false면 관 뚜껑 쪽(벽)
    }

    [MenuItem("BURIED/개발 씬/10. 도형·숫자 단서 넣기 (6단계)")]
    private static void SetupClues()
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

        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null)
        {
            EditorUtility.DisplayDialog("BURIED", $"셰이더를 찾지 못했습니다: {ShaderPath}", "확인");
            return;
        }

        CombinationLockPuzzle puzzle = FindInScene<CombinationLockPuzzle>(scene);
        HangingTinCanController can = FindInScene<HangingTinCanController>(scene);
        if (puzzle == null || can == null)
        {
            EditorUtility.DisplayDialog("BURIED", "양철통 자물쇠가 없습니다. 메뉴 9번을 먼저 실행하세요.", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 도형·숫자 단서",
                "다음 작업을 합니다.\n\n" +
                "1) 관 뚜껑·왼쪽 벽·오른쪽 벽에 '도형 = 숫자' 그림 판 3장을 붙입니다.\n" +
                "2) 양철통 앞면(자물쇠 위)에 도형 3개를 일렬로 그린 판을 붙입니다.\n" +
                "3) 자물쇠가 판마다 새로 만든 번호를 쓰도록 연결합니다(숫자 1~9, 6·9 제외, 겹치지 않음).\n" +
                $"4) 라이터를 켜 둘 때 더 쓰는 산소를 초당 {LighterDrain}로 줄입니다(단서를 찾을 시간).\n\n" +
                "숫자는 켠 라이터를 가까이 대야 보입니다. 씬은 저장하지 않습니다. 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        PcSimulatorHandControls hands = FindInScene<PcSimulatorHandControls>(scene);
        BoxCollider area = hands != null ? new SerializedObject(hands).FindProperty("playArea")?.objectReferenceValue as BoxCollider : null;
        if (area == null)
        {
            EditorUtility.DisplayDialog("BURIED", "관 내부 영역(PcSimulatorHandControls의 Play Area)을 찾지 못했습니다.", "확인");
            return;
        }

        // 1) 재질
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "M_ClueReveal" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            report.AppendLine($"- 재질 만듦: {MaterialPath}");
        }
        else if (material.shader != shader)
        {
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }

        // 2) 기존 판 지우고 루트 만들기
        foreach (ShapeCodeClues old in Object.FindObjectsByType<ShapeCodeClues>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(c => c.gameObject.scene == scene).ToArray())
        {
            var oldSerialized = new SerializedObject(old);
            SerializedProperty oldBoards = oldSerialized.FindProperty("pairBoards");
            for (int i = 0; oldBoards != null && i < oldBoards.arraySize; i++)
            {
                if (oldBoards.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r && r != null)
                    Undo.DestroyObjectImmediate(r.gameObject);
            }

            if (oldSerialized.FindProperty("sequenceBoard")?.objectReferenceValue is Renderer seq && seq != null)
                Undo.DestroyObjectImmediate(seq.gameObject);
            Undo.DestroyObjectImmediate(old.gameObject);
            report.AppendLine("- 기존 단서 판을 지우고 다시 만듦");
        }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create clue boards");
        root.transform.SetPositionAndRotation(area.bounds.center, area.transform.rotation);
        var clues = Undo.AddComponent<ShapeCodeClues>(root);

        // 3) 판 배치
        Physics.SyncTransforms();
        HammerObjective hammer = FindInScene<HammerObjective>(scene);
        LighterController lighter = FindInScene<LighterController>(scene);
        var ignoreRoots = new List<Transform> { can.transform };
        if (hammer != null)
            ignoreRoots.Add(hammer.transform);
        if (lighter != null)
            ignoreRoots.Add(lighter.transform);
        if (hands != null)
            ignoreRoots.Add(hands.transform);

        Quaternion coffinRotation = area.transform.rotation;
        Vector3 coffinCenter = area.bounds.center;
        Vector3 toHead = -(coffinRotation * Vector3.forward);

        var specs = new[]
        {
            new BoardSpec { name = "Clue_Lid", origin = new Vector3(0.08f, 0f, -0.62f), direction = Vector3.up, size = new Vector2(0.18f, 0.09f), upTowardHead = true },
            new BoardSpec { name = "Clue_LeftWall", origin = new Vector3(0f, 0.04f, -0.78f), direction = Vector3.left, size = new Vector2(0.18f, 0.09f) },
            new BoardSpec { name = "Clue_RightWall", origin = new Vector3(0f, 0.04f, -0.62f), direction = Vector3.right, size = new Vector2(0.18f, 0.09f) },
        };

        var pairRenderers = new Renderer[3];
        for (int i = 0; i < specs.Length; i++)
        {
            BoardSpec spec = specs[i];
            Vector3 origin = coffinCenter + coffinRotation * spec.origin;
            Vector3 direction = coffinRotation * spec.direction;
            Vector3 point, normal;
            Transform parent;
            if (!CastToSurface(origin, direction, area, ignoreRoots, out point, out normal, out parent))
            {
                report.AppendLine($"- {spec.name}: 면을 찾지 못해 관 내부 영역 경계에 붙임");
                parent = root.transform;
            }

            // 시점은 발쪽을 보는 똑바른 자세이므로, 벽 그림은 위쪽이 뚜껑, 뚜껑 그림은 위쪽이 머리 쪽이어야 똑바로 읽힙니다.
            Vector3 boardUp = spec.upTowardHead ? toHead : coffinRotation * Vector3.up;
            pairRenderers[i] = CreateBoard(spec.name, point + normal * SurfaceGap, normal, boardUp, spec.size, material, parent);
            report.AppendLine($"- {spec.name}: 관 기준 {Quaternion.Inverse(coffinRotation) * (point - coffinCenter):F2} " +
                              $"({(parent != root.transform ? parent.name : "영역 경계")})");
        }

        // 순서 그림: 양철통 몸체 앞면(플레이어 머리 쪽), 자물쇠 위와 통 윗면 사이
        Transform body = FindChildRecursive(can.transform, "RectCan_Body");
        Renderer sequenceRenderer = null;
        if (body != null)
        {
            Bounds canBounds = RendererBounds(body.gameObject);
            Vector3 up = coffinRotation * Vector3.up;
            Range(canBounds, toHead, out _, out float front);
            Range(canBounds, up, out _, out float top);
            // 통 크기에 맞춰 판 크기를 정합니다: 가로는 통 폭의 90%(최대 22cm), 세로는 가로의 1/3.
            Vector3 right = Vector3.Cross(up, toHead).normalized;
            Range(canBounds, right, out float canLeft, out float canRight);
            float width = Mathf.Min(0.22f, (canRight - canLeft) * 0.9f);
            float height = width / 3f;

            // 세로 위치: 자물쇠 위와 통 윗면 사이 가운데. 자리가 모자라면 판을 줄입니다.
            float lowLimit;
            Transform padlock = FindChildRecursive(can.transform, "Combination_Padlock");
            if (padlock != null)
            {
                Range(RendererBounds(padlock.gameObject), up, out _, out float lockTop);
                lowLimit = lockTop + 0.008f;
            }
            else
            {
                Range(canBounds, up, out lowLimit, out _);
            }

            float highLimit = top - 0.01f;
            if (highLimit - lowLimit < height)
            {
                height = Mathf.Max(0.03f, highLimit - lowLimit);
                width = height * 3f;
            }

            float centerUp = (lowLimit + highLimit) * 0.5f;
            Vector3 point = canBounds.center + toHead * (front - Vector3.Dot(canBounds.center, toHead)) +
                            up * (centerUp - Vector3.Dot(canBounds.center, up));
            var size = new Vector2(width, height);
            sequenceRenderer = CreateBoard("Clue_Sequence", point + toHead * 0.004f, toHead, up, size, material, body);
            report.AppendLine($"- Clue_Sequence: 양철통 앞면, 관 기준 {Quaternion.Inverse(coffinRotation) * (point - coffinCenter):F2}, " +
                              $"크기 {width * 100f:F1}×{height * 100f:F1}cm (자물쇠 위 {(centerUp - height * 0.5f - (lowLimit - 0.008f)) * 100f:F1}cm)");
        }
        else
        {
            report.AppendLine("- [확인 필요] RectCan_Body를 찾지 못해 순서 그림을 붙이지 못했습니다.");
        }

        // 4) 연결
        var cluesSerialized = new SerializedObject(clues);
        SetReference(cluesSerialized, "lighter", lighter, "LighterController", report);
        SetReference(cluesSerialized, "hint", FindInScene<HintPresenter>(scene), "HintPresenter", report);
        SetReference(cluesSerialized, "gameFlow", FindInScene<GameFlowManager>(scene), "GameFlowManager", report);
        SerializedProperty boards = cluesSerialized.FindProperty("pairBoards");
        boards.arraySize = 3;
        for (int i = 0; i < 3; i++)
            boards.GetArrayElementAtIndex(i).objectReferenceValue = pairRenderers[i];
        SetReference(cluesSerialized, "sequenceBoard", sequenceRenderer, "순서 그림 판", report);
        cluesSerialized.ApplyModifiedProperties();

        var puzzleSerialized = new SerializedObject(puzzle);
        SetReference(puzzleSerialized, "codeSource", clues, "ShapeCodeClues", report);
        CopyDefaults(puzzleSerialized, new[] { "panelVrKorean", "panelVrEnglish" }, typeof(CombinationLockPuzzle), report, "자물쇠 문구");
        puzzleSerialized.ApplyModifiedProperties();
        report.AppendLine("- 자물쇠: 판마다 단서 번호를 씀");

        if (lighter != null)
        {
            var lighterSerialized = new SerializedObject(lighter);
            SerializedProperty drain = lighterSerialized.FindProperty("oxygenDrainWhileLit");
            if (drain != null)
            {
                report.AppendLine($"- 라이터 산소 추가 소모: {drain.floatValue:0.###} → {LighterDrain}/초");
                drain.floatValue = LighterDrain;
                lighterSerialized.ApplyModifiedProperties();
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. 확인 후 Ctrl+S로 저장하세요.");
        string text = report.ToString();
        Debug.Log("[BURIED 단서]\n" + text);
        EditorUtility.DisplayDialog("BURIED 도형·숫자 단서", text, "확인");
    }

    /// <summary>관 안쪽 한 점에서 벽·뚜껑 쪽으로 쏘아 붙일 면을 찾습니다. 양철통·망치·라이터·손은 건너뜁니다.</summary>
    private static bool CastToSurface(Vector3 origin, Vector3 direction, BoxCollider area, List<Transform> ignoreRoots,
        out Vector3 point, out Vector3 normal, out Transform parent)
    {
        // 영역 경계(맞는 면이 없을 때 씀)
        Bounds bounds = area.bounds;
        Range(bounds, direction, out _, out float boundary);
        float toBoundary = boundary - Vector3.Dot(origin, direction);
        point = origin + direction * toBoundary;
        normal = -direction;
        parent = null;

        RaycastHit[] hits = Physics.RaycastAll(origin, direction, toBoundary + 0.1f, ~0, QueryTriggerInteraction.Ignore)
            .OrderBy(h => h.distance).ToArray();
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance < 0.02f || ignoreRoots.Any(r => r != null && hit.transform.IsChildOf(r)))
                continue;
            // 손(PhysicsHand)이나 움직이는 물체에는 붙이지 않습니다.
            if (hit.collider.GetComponentInParent<PhysicsHand>() != null ||
                (hit.rigidbody != null && !hit.rigidbody.isKinematic))
                continue;
            // 면이 쏜 방향과 거의 마주 보는 경우만 씁니다(비스듬한 모서리는 건너뜀).
            if (Vector3.Dot(hit.normal, -direction) < 0.8f)
                continue;
            point = hit.point;
            normal = -direction;
            parent = hit.collider.transform;
            return true;
        }

        return false;
    }

    private static Renderer CreateBoard(string objectName, Vector3 position, Vector3 normal, Vector3 up, Vector2 size,
        Material material, Transform parent)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.name = objectName;
        Undo.RegisterCreatedObjectUndo(quad, "Create clue board");
        // Quad는 앞면이 -Z를 봅니다. 앞면이 관 안쪽(normal)을 보고 그림 위쪽이 up을 향하게 돌립니다.
        Vector3 projectedUp = Vector3.ProjectOnPlane(up, normal).normalized;
        quad.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-normal, projectedUp));
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        if (parent != null)
            Undo.SetTransformParent(quad.transform, parent, "Parent clue board");

        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private static void CopyDefaults(SerializedObject target, string[] names, System.Type type, StringBuilder report, string label)
    {
        var temp = new GameObject("TempClueDefaults") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var defaults = new SerializedObject(temp.AddComponent(type));
            int changed = 0;
            foreach (string name in names)
            {
                SerializedProperty from = defaults.FindProperty(name);
                SerializedProperty to = target.FindProperty(name);
                if (from == null || to == null || to.stringValue == from.stringValue)
                    continue;
                to.stringValue = from.stringValue;
                changed++;
            }

            if (changed > 0)
                report.AppendLine($"- {label} {changed}개를 기본값으로 맞춤");
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !r.name.StartsWith("Clue_")).ToArray();
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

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

    private static void SetReference(SerializedObject serialized, string path, Object value, string label, StringBuilder report)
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
}
