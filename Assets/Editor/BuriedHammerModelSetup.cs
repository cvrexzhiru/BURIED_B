using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 다운받은 망치 모델(CC0, OpenGameArt)을 임시 망치(기본 도형)에 입히는 도구입니다.
/// 씬 YAML을 직접 고치지 않고 Unity API로 처리하며, 씬 저장은 사용자가 직접 합니다(Ctrl+S).
/// 메뉴 4번으로 Hammer를 먼저 만든 뒤 실행합니다.
/// </summary>
public static class BuriedHammerModelSetup
{
    private const string DevScenePath = "Assets/Scenes/SampleScene_WorldFramePrototype.unity";
    private const string OldFolder = "Assets/Hammer";
    private const string ArtFolder = "Assets/_Project/Art";
    private const string TargetFolder = ArtFolder + "/Hammer";
    private const string ModelChildName = "Model";
    /// <summary>실제 망치 길이(m). 모델 크기가 크게 어긋나면 이 길이로 맞춥니다.</summary>
    private const float ExpectedLength = 0.27f;

    [MenuItem("BURIED/개발 씬/5. 망치 모델 적용 (임시 도형 → 다운받은 모델)")]
    private static void ApplyHammerModel()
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
        if (strike == null)
        {
            EditorUtility.DisplayDialog("BURIED", "씬에 망치(Hammer)가 없습니다.\n먼저 메뉴 4번(망치·관 파괴·탈출 오브젝트 추가)을 실행하세요.", "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog("BURIED 망치 모델 적용",
                "다음 작업을 합니다.\n\n" +
                $"1) {OldFolder} 폴더가 있으면 {TargetFolder}로 옮깁니다(연결 정보 유지).\n" +
                "2) 모델·텍스처 불러오기 설정을 Quest에 맞게 바꿉니다(축 변환, 애니메이션·재질 가져오기 끔, 텍스처 최대 1024, 노멀맵·선형 색공간).\n" +
                "3) URP Lit 재질 M_Hammer를 만들고 텍스처를 연결합니다.\n" +
                "4) Hammer 아래에 모델을 넣어 머리 위치·방향을 맞추고, 임시 도형은 겉모양만 끕니다(Collider·타격 판정 위치는 유지).\n" +
                "5) Handle·Head 상자 Collider를 모델 크기에 맞춥니다.\n\n" +
                "씬은 저장하지 않습니다. 결과 확인 후 Ctrl+S로 저장하세요.",
                "진행", "취소"))
            return;

        var report = new StringBuilder();

        // 1) 폴더 정리
        string folder = PrepareFolder(report);
        if (folder == null)
        {
            Finish(report);
            return;
        }

        // 2) 불러오기 설정
        string modelPath = $"{folder}/Models/hammer.fbx";
        GameObject modelAsset = ConfigureModel(modelPath, report);
        Texture2D baseColor = ConfigureTexture($"{folder}/Textures/BaseColor.png", TextureImporterType.Default, true, report);
        Texture2D normal = ConfigureTexture($"{folder}/Textures/Normal_OpenGL.png", TextureImporterType.NormalMap, false, report);
        Texture2D metallicSmoothness = ConfigureTexture($"{folder}/Textures/T_Hammer_MetallicSmoothness.png", TextureImporterType.Default, false, report);
        Texture2D occlusion = ConfigureTexture($"{folder}/Textures/AO.png", TextureImporterType.Default, false, report);
        foreach (string unused in new[] { "Metallic.png", "Glossiness.png" })
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Textures/{unused}") != null)
                report.AppendLine($"- [참고] {unused}는 T_Hammer_MetallicSmoothness에 합쳐져 쓰지 않습니다. 확인 후 지워도 됩니다.");
        }

        if (modelAsset == null)
        {
            Finish(report);
            return;
        }

        // 3) 재질
        Material material = GetOrCreateMaterial($"{folder}/Materials/M_Hammer.mat", baseColor, normal, metallicSmoothness, occlusion, report);

        // 4) 5) 씬
        ApplyToScene(strike, modelAsset, material, report);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = strike.gameObject;
        report.AppendLine("- 씬이 변경됨(저장 전) 상태입니다. Scene 뷰에서 확인한 뒤 Ctrl+S로 저장하세요.");
        Finish(report);
    }

    private static string PrepareFolder(StringBuilder report)
    {
        if (AssetDatabase.IsValidFolder(TargetFolder))
        {
            report.AppendLine($"- 에셋 폴더: {TargetFolder}");
            return TargetFolder;
        }

        if (!AssetDatabase.IsValidFolder(OldFolder))
        {
            report.AppendLine($"- [실패] {OldFolder} 또는 {TargetFolder} 폴더를 찾지 못했습니다.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder("Assets/_Project"))
            AssetDatabase.CreateFolder("Assets", "_Project");
        if (!AssetDatabase.IsValidFolder(ArtFolder))
            AssetDatabase.CreateFolder("Assets/_Project", "Art");

        string error = AssetDatabase.MoveAsset(OldFolder, TargetFolder);
        if (!string.IsNullOrEmpty(error))
        {
            report.AppendLine($"- [확인 필요] 폴더 이동 실패({error}). {OldFolder}에서 그대로 진행합니다.");
            return OldFolder;
        }

        report.AppendLine($"- 폴더 이동: {OldFolder} → {TargetFolder}");
        return TargetFolder;
    }

    private static GameObject ConfigureModel(string path, StringBuilder report)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            report.AppendLine($"- [실패] 모델을 찾지 못했습니다: {path}");
            return null;
        }

        importer.useFileUnits = true;
        importer.bakeAxisConversion = true;
        importer.addCollider = false;
        importer.isReadable = true; // 머리 방향을 찾고 Collider 크기를 맞출 때 정점을 읽습니다(정점 766개라 부담 없음).
        importer.importCameras = false;
        importer.importLights = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();
        report.AppendLine("- 모델 설정: 단위 변환·축 변환 켬, Collider·애니메이션·재질 가져오기 끔");
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static Texture2D ConfigureTexture(string path, TextureImporterType type, bool sRGB, StringBuilder report)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            report.AppendLine($"- [확인 필요] 텍스처를 찾지 못했습니다: {path}");
            return null;
        }

        importer.textureType = type;
        if (type == TextureImporterType.Default)
            importer.sRGBTexture = sRGB;
        importer.maxTextureSize = 1024;
        importer.alphaIsTransparency = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        report.AppendLine($"- 텍스처 설정: {System.IO.Path.GetFileName(path)} ({type}, {(type == TextureImporterType.NormalMap ? "노멀" : sRGB ? "sRGB" : "선형")}, 최대 1024)");
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material GetOrCreateMaterial(string path, Texture2D baseColor, Texture2D normal,
        Texture2D metallicSmoothness, Texture2D occlusion, StringBuilder report)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool created = false;
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                report.AppendLine("- [실패] URP Lit 셰이더를 찾지 못해 재질을 만들지 못했습니다.");
                return null;
            }

            string folder = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder))
            {
                string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
            }

            material = new Material(shader) { name = "M_Hammer" };
            AssetDatabase.CreateAsset(material, path);
            created = true;
        }

        if (baseColor != null)
        {
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MainTex", baseColor);
        }

        material.SetColor("_BaseColor", Color.white);

        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
        }

        if (metallicSmoothness != null)
        {
            material.SetTexture("_MetallicGlossMap", metallicSmoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic 텍스처의 알파 = 매끄러움
            material.SetFloat("_Smoothness", 1f);               // 텍스처 값을 그대로 씀(어둠 속에서 너무 번쩍이면 낮추기)
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (occlusion != null)
        {
            material.SetTexture("_OcclusionMap", occlusion);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_OCCLUSIONMAP");
        }

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        report.AppendLine(created ? $"- 재질 생성: {path}" : $"- 재질 갱신: {path}");
        return material;
    }

    private static void ApplyToScene(HammerStrike strike, GameObject modelAsset, Material material, StringBuilder report)
    {
        Transform hammer = strike.transform;
        Transform head = hammer.Find("Head");
        Transform handle = hammer.Find("Handle");
        if (head == null || handle == null)
        {
            report.AppendLine("- [실패] Hammer 아래에서 Head/Handle을 찾지 못했습니다. 메뉴 4번으로 만든 망치인지 확인하세요.");
            return;
        }

        Transform model = hammer.Find(ModelChildName);
        if (model == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, hammer);
            Undo.RegisterCreatedObjectUndo(instance, "Add Hammer Model");
            instance.name = ModelChildName;
            model = instance.transform;
            report.AppendLine("- Hammer 아래에 모델 'Model' 추가");
        }
        else
        {
            Undo.RecordObject(model, "Align Hammer Model");
            report.AppendLine("- 기존 'Model' 사용 (위치·방향만 다시 맞춤)");
        }

        // FBX 루트에 들어 있는 회전·배율(예: Blender 내보내기의 x100 배율)은 그대로 두고 시작합니다.
        Transform source = modelAsset.transform;
        model.localPosition = Vector3.zero;
        model.localRotation = source.localRotation;
        model.localScale = source.localScale;

        // 모델 안에 Collider가 있으면 잡기·경계 계산이 어긋나므로 끕니다(가져오기 설정에서 이미 끔).
        foreach (Collider extra in model.GetComponentsInChildren<Collider>(true))
        {
            Undo.RecordObject(extra, "Disable Model Collider");
            extra.enabled = false;
        }

        List<Vector3> points = CollectPoints(hammer, model);
        if (points.Count == 0)
        {
            report.AppendLine("- [실패] 모델 정점을 읽지 못했습니다. 위치를 직접 맞춰 주세요.");
            return;
        }

        // 크기가 실제 망치(약 27cm)와 크게 다르면(단위 문제) 같은 비율로 맞춥니다.
        Bounds bounds = BoundsOf(points);
        float rawLength = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (rawLength > 0f && (rawLength < 0.1f || rawLength > 1f))
        {
            float factor = ExpectedLength / rawLength;
            model.localScale *= factor;
            points = CollectPoints(hammer, model);
            bounds = BoundsOf(points);
            report.AppendLine($"- [보정] 모델 길이가 {rawLength * 100f:F1}cm라 {ExpectedLength * 100f:F0}cm가 되도록 배율 x{factor:F2} 적용");
        }

        // 가장 긴 축을 망치 손잡이 방향(Hammer의 로컬 Y)에 맞춥니다.
        int longAxis = LongestAxis(bounds.size);
        if (longAxis != 1)
        {
            Vector3 from = longAxis == 0 ? Vector3.right : Vector3.forward;
            model.localRotation = Quaternion.FromToRotation(from, Vector3.up) * model.localRotation;
            points = CollectPoints(hammer, model);
            bounds = BoundsOf(points);
        }

        // 굵은 쪽(머리)이 +Y로 가게 뒤집습니다.
        float length = bounds.size.y;
        float topCut = bounds.max.y - length * 0.25f;
        float bottomCut = bounds.min.y + length * 0.25f;
        Bounds top = BoundsOf(points.Where(p => p.y >= topCut));
        Bounds bottom = BoundsOf(points.Where(p => p.y <= bottomCut));
        if (Mathf.Max(bottom.size.x, bottom.size.z) > Mathf.Max(top.size.x, top.size.z))
        {
            model.localRotation = Quaternion.Euler(0f, 0f, 180f) * model.localRotation;
            points = CollectPoints(hammer, model);
            bounds = BoundsOf(points);
            topCut = bounds.max.y - length * 0.25f;
            top = BoundsOf(points.Where(p => p.y >= topCut));
        }

        // 머리 가로 방향을 Head 상자의 가로(X)에 맞춥니다.
        if (top.size.z > top.size.x)
        {
            model.localRotation = Quaternion.Euler(0f, 90f, 0f) * model.localRotation;
            points = CollectPoints(hammer, model);
            bounds = BoundsOf(points);
            topCut = bounds.max.y - length * 0.25f;
            top = BoundsOf(points.Where(p => p.y >= topCut));
        }

        // 머리 중심을 기존 Head 위치(타격 판정 점)에 맞춥니다.
        Vector3 offset = head.localPosition - top.center;
        model.localPosition += offset;
        points = points.Select(p => p + offset).ToList();
        bounds = BoundsOf(points);
        topCut = bounds.max.y - length * 0.25f;
        top = BoundsOf(points.Where(p => p.y >= topCut));
        // 손잡이 굵기는 아래쪽 절반에서 잽니다(장도리 갈고리가 손잡이 쪽으로 휘어 내려와 굵기를 키우지 않게).
        Bounds lowerHalf = BoundsOf(points.Where(p => p.y < bounds.min.y + length * 0.5f));
        Bounds shaft = BoundsOf(points.Where(p => p.y < top.min.y));
        shaft = new Bounds(
            new Vector3(lowerHalf.center.x, shaft.center.y, lowerHalf.center.z),
            new Vector3(lowerHalf.size.x, shaft.size.y, lowerHalf.size.z));
        report.AppendLine($"- 모델 맞춤: 길이 {length * 100f:F1}cm, 머리 폭 {top.size.x * 100f:F1}cm, 방향 보정 {model.localEulerAngles:F0}");

        // Collider 상자를 모델 크기에 맞춥니다(Head 위치 = 타격 판정 점은 그대로).
        Undo.RecordObject(head, "Fit Head Collider");
        head.localScale = new Vector3(Mathf.Max(top.size.x, 0.02f), Mathf.Max(top.size.y, 0.02f), Mathf.Max(top.size.z, 0.02f));
        if (shaft.size.y > 0.01f)
        {
            Undo.RecordObject(handle, "Fit Handle Collider");
            handle.localPosition = shaft.center;
            handle.localScale = new Vector3(Mathf.Max(shaft.size.x, 0.02f), shaft.size.y, Mathf.Max(shaft.size.z, 0.02f));
        }

        report.AppendLine($"- Collider 맞춤: Head {head.localScale * 100f:F1}cm, Handle {handle.localScale * 100f:F1}cm");

        // 임시 도형은 겉모양만 끄고 Collider는 남깁니다.
        foreach (Transform part in new[] { head, handle })
        {
            var renderer = part.GetComponent<MeshRenderer>();
            if (renderer != null && renderer.enabled)
            {
                Undo.RecordObject(renderer, "Hide Placeholder");
                renderer.enabled = false;
            }
        }

        report.AppendLine("- 임시 도형 Handle/Head: 겉모양 끔 (Collider 유지)");

        if (material != null)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(renderer, "Assign Hammer Material");
                renderer.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, renderer.sharedMaterials.Length)).ToArray();
            }

            report.AppendLine("- 모델에 M_Hammer 재질 연결");
        }
    }

    /// <summary>모델 정점을 Hammer 로컬 좌표로 모읍니다.</summary>
    private static List<Vector3> CollectPoints(Transform hammer, Transform model)
    {
        var points = new List<Vector3>();
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null)
                continue;

            Matrix4x4 toHammer = hammer.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            foreach (Vector3 v in mesh.vertices)
                points.Add(toHammer.MultiplyPoint3x4(v));
        }

        return points;
    }

    private static Bounds BoundsOf(IEnumerable<Vector3> points)
    {
        bool first = true;
        var bounds = new Bounds();
        foreach (Vector3 p in points)
        {
            if (first)
            {
                bounds = new Bounds(p, Vector3.zero);
                first = false;
            }
            else
            {
                bounds.Encapsulate(p);
            }
        }

        return bounds;
    }

    private static int LongestAxis(Vector3 size)
    {
        if (size.x >= size.y && size.x >= size.z)
            return 0;
        return size.y >= size.z ? 1 : 2;
    }

    private static void Finish(StringBuilder report)
    {
        string text = report.ToString();
        Debug.Log("[BURIED 망치 모델]\n" + text);
        EditorUtility.DisplayDialog("BURIED 망치 모델", text, "확인");
    }
}
