using UnityEditor;
using UnityEngine;

/// <summary>
/// 프로젝트 소유 손 프리팹 Variant에 좌우 분리 메시 Renderer를 추가합니다.
/// </summary>
public static class GleechiHandVariantBuilder
{
    private const string VariantPath =
        "Assets/Prefabs/ReplayBaseLinePhysicalHand_Lighter.prefab";
    private const string SplitPrefabPath =
        "Assets/ProjectOwned/Hands/Generated/GleechiRig_Split_All.prefab";
    private const string LeftObjectName = "GleechiHandMesh_LeftHand";
    private const string RightObjectName = "GleechiHandMesh_RightHand";

    [MenuItem("BURIED/Hands/Apply Split Meshes to Lighter Variant")]
    private static void ApplySplitMeshesToLighterVariant()
    {
        GameObject variantRoot = null;
        GameObject splitRoot = null;

        try
        {
            variantRoot = PrefabUtility.LoadPrefabContents(VariantPath);
            splitRoot = PrefabUtility.LoadPrefabContents(SplitPrefabPath);

            if (variantRoot == null || splitRoot == null)
            {
                Debug.LogError("대상 Variant 또는 손 분리 프리팹을 열지 못했습니다.");
                return;
            }

            Transform handMeshTransform = variantRoot.transform.Find("GleechiRig/GleechiHandMesh");
            if (handMeshTransform == null)
            {
                Debug.LogError("Variant에서 GleechiRig/GleechiHandMesh를 찾지 못했습니다.");
                return;
            }

            SkinnedMeshRenderer[] currentRenderers =
                handMeshTransform.GetComponents<SkinnedMeshRenderer>();
            if (currentRenderers.Length != 1)
            {
                Debug.LogError("기존 손 Renderer가 정확히 하나가 아닙니다. 중복 적용을 중단했습니다.");
                return;
            }

            SkinnedMeshRenderer originalRenderer = currentRenderers[0];
            if (handMeshTransform.Find(LeftObjectName) != null ||
                handMeshTransform.Find(RightObjectName) != null)
            {
                Debug.LogError("좌우 손 Renderer 자식이 이미 있습니다. 중복 적용을 중단했습니다.");
                return;
            }

            SkinnedMeshRenderer splitLeftRenderer = FindRenderer(splitRoot, LeftObjectName);
            SkinnedMeshRenderer splitRightRenderer = FindRenderer(splitRoot, RightObjectName);
            if (splitLeftRenderer == null || splitRightRenderer == null ||
                splitLeftRenderer.sharedMesh == null || splitRightRenderer.sharedMesh == null)
            {
                Debug.LogError("분리 프리팹에서 좌우 손 메시를 찾지 못했습니다.");
                return;
            }

            SkinnedMeshRenderer leftRenderer = CreateChildRenderer(
                handMeshTransform, LeftObjectName, originalRenderer, splitLeftRenderer.sharedMesh);
            SkinnedMeshRenderer rightRenderer = CreateChildRenderer(
                handMeshTransform, RightObjectName, originalRenderer, splitRightRenderer.sharedMesh);

            originalRenderer.enabled = false;

            bool saved;
            PrefabUtility.SaveAsPrefabAsset(variantRoot, VariantPath, out saved);
            if (!saved)
            {
                Debug.LogError("라이터용 손 Variant를 저장하지 못했습니다.");
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!ValidateSavedVariant())
                return;

            Debug.Log("라이터용 손 Variant에 좌우 자식 Renderer를 추가했습니다.");
        }
        finally
        {
            if (variantRoot != null)
                PrefabUtility.UnloadPrefabContents(variantRoot);
            if (splitRoot != null)
                PrefabUtility.UnloadPrefabContents(splitRoot);
        }
    }

    private static SkinnedMeshRenderer CreateChildRenderer(
        Transform parent, string objectName, SkinnedMeshRenderer source, Mesh mesh)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        SkinnedMeshRenderer renderer = child.AddComponent<SkinnedMeshRenderer>();
        EditorUtility.CopySerialized(source, renderer);
        renderer.sharedMesh = mesh;
        renderer.enabled = true;
        return renderer;
    }

    private static SkinnedMeshRenderer FindRenderer(GameObject root, string objectName)
    {
        SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (SkinnedMeshRenderer renderer in renderers)
        {
            if (renderer.gameObject.name == objectName)
                return renderer;
        }

        return null;
    }

    private static bool ValidateSavedVariant()
    {
        GameObject savedVariant = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath);
        GameObject splitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SplitPrefabPath);
        if (savedVariant == null || splitPrefab == null)
        {
            Debug.LogError("저장된 Variant 또는 분리 프리팹을 다시 불러오지 못했습니다.");
            return false;
        }

        Transform handMeshTransform = savedVariant.transform.Find("GleechiRig/GleechiHandMesh");
        SkinnedMeshRenderer splitLeftRenderer = FindRenderer(splitPrefab, "GleechiHandMesh_LeftHand");
        SkinnedMeshRenderer splitRightRenderer = FindRenderer(splitPrefab, "GleechiHandMesh_RightHand");
        if (handMeshTransform == null || splitLeftRenderer == null || splitRightRenderer == null)
        {
            Debug.LogError("저장 후 Variant 또는 좌우 분리 Renderer를 찾지 못했습니다.");
            return false;
        }

        SkinnedMeshRenderer[] renderers = handMeshTransform.GetComponents<SkinnedMeshRenderer>();
        Transform leftTransform = handMeshTransform.Find(LeftObjectName);
        Transform rightTransform = handMeshTransform.Find(RightObjectName);
        if (renderers.Length != 1 || leftTransform == null || rightTransform == null)
        {
            Debug.LogError("저장된 손 Variant의 원본 또는 좌우 자식 구조가 예상과 다릅니다.");
            return false;
        }

        SkinnedMeshRenderer originalRenderer = renderers[0];
        SkinnedMeshRenderer leftRenderer = leftTransform.GetComponent<SkinnedMeshRenderer>();
        SkinnedMeshRenderer rightRenderer = rightTransform.GetComponent<SkinnedMeshRenderer>();
        if (leftRenderer == null || rightRenderer == null)
        {
            Debug.LogError("저장된 좌우 자식에서 SkinnedMeshRenderer를 찾지 못했습니다.");
            return false;
        }
        if (originalRenderer.enabled || !leftRenderer.enabled || !rightRenderer.enabled ||
            leftRenderer.sharedMesh != splitLeftRenderer.sharedMesh ||
            rightRenderer.sharedMesh != splitRightRenderer.sharedMesh ||
            !SameBones(originalRenderer, leftRenderer) ||
            !SameBones(originalRenderer, rightRenderer))
        {
            Debug.LogError("저장된 Renderer 활성 상태, 메시 또는 본 참조 검증에 실패했습니다.");
            return false;
        }

        return true;
    }

    private static bool SameBones(SkinnedMeshRenderer expected, SkinnedMeshRenderer actual)
    {
        if (expected.rootBone != actual.rootBone || expected.bones.Length != actual.bones.Length)
            return false;

        for (int i = 0; i < expected.bones.Length; i++)
        {
            if (expected.bones[i] != actual.bones[i])
                return false;
        }

        return true;
    }
}
