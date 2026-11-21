#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 프로젝트 소유 Gleechi 손 메시 복사본을 공통 몸체, 왼손, 오른손 렌더 메시로 나눠 검증용 에셋을 만든다.
/// SDK 원본 FBX와 씬은 변경하지 않는다.
/// </summary>
internal static class GleechiHandMeshSplitter
{
    private const string SourceModelPath = "Assets/ProjectOwned/Hands/GleechiRig_SplitSource.fbx";
    private const string OutputFolder = "Assets/ProjectOwned/Hands/Generated";
    private const float HandInfluenceThreshold = 0.05f;

    private enum MeshPart
    {
        Body,
        LeftHand,
        RightHand
    }

    private enum VisibilityVariant
    {
        AllVisible,
        LeftHidden,
        RightHidden
    }

    private sealed class RendererSplit
    {
        internal SkinnedMeshRenderer sourceRenderer;
        internal int sourceIndex;
        internal Mesh bodyMesh;
        internal Mesh leftMesh;
        internal Mesh rightMesh;
        internal int bodyTriangleCount;
        internal int leftTriangleCount;
        internal int rightTriangleCount;
    }

    [MenuItem("BURIED/Hands/Generate Split Validation Assets")]
    private static void GenerateSplitValidationAssets()
    {
        GameObject sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModelPath);
        if (sourceModel == null)
        {
            Debug.LogError("분리 원본 모델을 찾지 못했습니다: " + SourceModelPath);
            return;
        }

        SkinnedMeshRenderer[] sourceRenderers =
            sourceModel.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (sourceRenderers.Length == 0)
        {
            Debug.LogError("원본 모델에서 SkinnedMeshRenderer를 찾지 못했습니다.");
            return;
        }

        EnsureFolder(OutputFolder);
        List<RendererSplit> splits = new List<RendererSplit>();
        int totalLeftTriangles = 0;
        int totalRightTriangles = 0;

        for (int i = 0; i < sourceRenderers.Length; i++)
        {
            SkinnedMeshRenderer renderer = sourceRenderers[i];
            Mesh sourceMesh = renderer.sharedMesh;
            if (sourceMesh == null || !sourceMesh.isReadable)
            {
                Debug.LogError("메시를 읽을 수 없습니다. 복사본의 Read/Write 설정을 확인하세요: " +
                               renderer.name);
                CleanupSplits(splits);
                return;
            }

            RendererSplit split = SplitRenderer(renderer, i);
            if (split == null)
            {
                CleanupSplits(splits);
                return;
            }

            SaveSplitMeshes(split);
            totalLeftTriangles += split.leftTriangleCount;
            totalRightTriangles += split.rightTriangleCount;
            splits.Add(split);
        }

        if (totalLeftTriangles == 0 || totalRightTriangles == 0)
        {
            Debug.LogError("좌우 손 메시를 분리하지 못했습니다. 좌삼각형=" + totalLeftTriangles +
                           ", 우삼각형=" + totalRightTriangles +
                           ". 생성된 메시 에셋은 진단용으로 남겨 둡니다.");
            AssetDatabase.SaveAssets();
            CleanupSplits(splits);
            return;
        }

        SaveValidationPrefab(sourceModel, splits, VisibilityVariant.AllVisible, "GleechiRig_Split_All");
        SaveValidationPrefab(sourceModel, splits, VisibilityVariant.LeftHidden, "GleechiRig_Split_LeftHidden");
        SaveValidationPrefab(sourceModel, splits, VisibilityVariant.RightHidden, "GleechiRig_Split_RightHidden");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("좌우 손 분리 에셋을 만들었습니다. 왼손 삼각형=" + totalLeftTriangles +
                  ", 오른손 삼각형=" + totalRightTriangles +
                  ". 테스트 프리팹은 " + OutputFolder + "에서 확인하세요.");
        CleanupSplits(splits);
    }

    private static RendererSplit SplitRenderer(SkinnedMeshRenderer renderer, int rendererIndex)
    {
        Mesh sourceMesh = renderer.sharedMesh;
        Transform[] bones = renderer.bones;
        if (bones == null || bones.Length == 0)
        {
            Debug.LogError("스킨 본 참조가 비어 있습니다: " + renderer.name);
            return null;
        }

        BoneWeight[] weights = sourceMesh.boneWeights;
        if (weights == null || weights.Length != sourceMesh.vertexCount)
        {
            Debug.LogError("메시 본 가중치와 정점 수가 맞지 않습니다: " + renderer.name);
            return null;
        }

        bool[] leftHandBones = new bool[bones.Length];
        bool[] rightHandBones = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            string boneName = bones[i] != null ? bones[i].name : string.Empty;
            leftHandBones[i] = IsHandBone(boneName, "L");
            rightHandBones[i] = IsHandBone(boneName, "R");
        }

        List<int>[] bodyTriangles = CreateTriangleLists(sourceMesh.subMeshCount);
        List<int>[] leftTriangles = CreateTriangleLists(sourceMesh.subMeshCount);
        List<int>[] rightTriangles = CreateTriangleLists(sourceMesh.subMeshCount);
        int bodyCount = 0;
        int leftCount = 0;
        int rightCount = 0;

        for (int subMesh = 0; subMesh < sourceMesh.subMeshCount; subMesh++)
        {
            int[] triangles = sourceMesh.GetTriangles(subMesh);
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];

                float leftScore = (HandWeight(weights[a], leftHandBones) +
                                   HandWeight(weights[b], leftHandBones) +
                                   HandWeight(weights[c], leftHandBones)) / 3f;
                float rightScore = (HandWeight(weights[a], rightHandBones) +
                                    HandWeight(weights[b], rightHandBones) +
                                    HandWeight(weights[c], rightHandBones)) / 3f;

                if (leftScore >= HandInfluenceThreshold && leftScore > rightScore)
                {
                    leftTriangles[subMesh].Add(a);
                    leftTriangles[subMesh].Add(b);
                    leftTriangles[subMesh].Add(c);
                    leftCount++;
                }
                else if (rightScore >= HandInfluenceThreshold && rightScore > leftScore)
                {
                    rightTriangles[subMesh].Add(a);
                    rightTriangles[subMesh].Add(b);
                    rightTriangles[subMesh].Add(c);
                    rightCount++;
                }
                else
                {
                    bodyTriangles[subMesh].Add(a);
                    bodyTriangles[subMesh].Add(b);
                    bodyTriangles[subMesh].Add(c);
                    bodyCount++;
                }
            }
        }

        RendererSplit result = new RendererSplit
        {
            sourceRenderer = renderer,
            sourceIndex = rendererIndex,
            bodyTriangleCount = bodyCount,
            leftTriangleCount = leftCount,
            rightTriangleCount = rightCount,
            bodyMesh = CreatePartition(sourceMesh, bodyTriangles, renderer.name + "_Body"),
            leftMesh = CreatePartition(sourceMesh, leftTriangles, renderer.name + "_LeftHand"),
            rightMesh = CreatePartition(sourceMesh, rightTriangles, renderer.name + "_RightHand")
        };

        Debug.Log(renderer.name + " 메시 분리 결과: 공통 " + bodyCount +
                  " 삼각형, 왼손 " + leftCount + " 삼각형, 오른손 " + rightCount + " 삼각형.");
        return result;
    }

    private static List<int>[] CreateTriangleLists(int count)
    {
        List<int>[] lists = new List<int>[count];
        for (int i = 0; i < count; i++)
            lists[i] = new List<int>();
        return lists;
    }

    private static bool IsHandBone(string boneName, string sideSuffix)
    {
        if (!boneName.EndsWith("_" + sideSuffix, StringComparison.OrdinalIgnoreCase))
            return false;

        return boneName.StartsWith("Wrist", StringComparison.OrdinalIgnoreCase) ||
               boneName.StartsWith("Index", StringComparison.OrdinalIgnoreCase) ||
               boneName.StartsWith("Middle", StringComparison.OrdinalIgnoreCase) ||
               boneName.StartsWith("Ring", StringComparison.OrdinalIgnoreCase) ||
               boneName.StartsWith("Pinky", StringComparison.OrdinalIgnoreCase) ||
               boneName.StartsWith("Thumb", StringComparison.OrdinalIgnoreCase);
    }

    private static float HandWeight(BoneWeight weight, bool[] handBones)
    {
        float score = 0f;
        AddWeight(ref score, weight.boneIndex0, weight.weight0, handBones);
        AddWeight(ref score, weight.boneIndex1, weight.weight1, handBones);
        AddWeight(ref score, weight.boneIndex2, weight.weight2, handBones);
        AddWeight(ref score, weight.boneIndex3, weight.weight3, handBones);
        return score;
    }

    private static void AddWeight(ref float score, int boneIndex, float weight, bool[] handBones)
    {
        if (boneIndex >= 0 && boneIndex < handBones.Length && handBones[boneIndex])
            score += weight;
    }

    private static Mesh CreatePartition(Mesh source, List<int>[] triangles, string meshName)
    {
        Mesh mesh = UnityEngine.Object.Instantiate(source);
        mesh.name = meshName;
        for (int subMesh = 0; subMesh < triangles.Length; subMesh++)
            mesh.SetTriangles(triangles[subMesh], subMesh, false);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SaveSplitMeshes(RendererSplit split)
    {
        string baseName = "GleechiRig_Renderer" + split.sourceIndex;
        if (split.bodyTriangleCount > 0)
            split.bodyMesh = SaveMesh(split.bodyMesh, baseName + "_Body");
        else
            DestroyTemporary(split.bodyMesh);

        if (split.leftTriangleCount > 0)
            split.leftMesh = SaveMesh(split.leftMesh, baseName + "_LeftHand");
        else
            DestroyTemporary(split.leftMesh);

        if (split.rightTriangleCount > 0)
            split.rightMesh = SaveMesh(split.rightMesh, baseName + "_RightHand");
        else
            DestroyTemporary(split.rightMesh);
    }

    private static Mesh SaveMesh(Mesh mesh, string fileName)
    {
        string path = OutputFolder + "/" + fileName + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = fileName;
            EditorUtility.SetDirty(existing);
            DestroyTemporary(mesh);
            return existing;
        }

        mesh.name = fileName;
        AssetDatabase.CreateAsset(mesh, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    private static void SaveValidationPrefab(
        GameObject sourceModel,
        List<RendererSplit> splits,
        VisibilityVariant variant,
        string prefabName)
    {
        GameObject instance = UnityEngine.Object.Instantiate(sourceModel);
        try
        {
            instance.name = prefabName;
            SkinnedMeshRenderer[] originalRenderers =
                instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            for (int i = 0; i < originalRenderers.Length && i < splits.Count; i++)
            {
                SkinnedMeshRenderer original = originalRenderers[i];
                RendererSplit split = splits[i];
                original.enabled = false;

                AddPartitionRenderer(original, split.bodyMesh, MeshPart.Body, variant);
                AddPartitionRenderer(original, split.leftMesh, MeshPart.LeftHand, variant);
                AddPartitionRenderer(original, split.rightMesh, MeshPart.RightHand, variant);
            }

            string path = OutputFolder + "/" + prefabName + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, path);
        }
        finally
        {
            if (instance != null)
                UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static void AddPartitionRenderer(
        SkinnedMeshRenderer source,
        Mesh mesh,
        MeshPart part,
        VisibilityVariant variant)
    {
        if (mesh == null)
            return;

        GameObject rendererObject = new GameObject(source.name + "_" + part);
        rendererObject.transform.SetParent(source.transform, false);
        SkinnedMeshRenderer renderer = rendererObject.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = mesh;
        renderer.bones = source.bones;
        renderer.rootBone = source.rootBone;
        renderer.sharedMaterials = source.sharedMaterials;
        renderer.quality = source.quality;
        renderer.updateWhenOffscreen = source.updateWhenOffscreen;
        renderer.skinnedMotionVectors = source.skinnedMotionVectors;
        renderer.shadowCastingMode = source.shadowCastingMode;
        renderer.receiveShadows = source.receiveShadows;
        renderer.lightProbeUsage = source.lightProbeUsage;
        renderer.reflectionProbeUsage = source.reflectionProbeUsage;
        renderer.localBounds = source.localBounds;

        if (part == MeshPart.LeftHand && variant == VisibilityVariant.LeftHidden)
            renderer.enabled = false;
        else if (part == MeshPart.RightHand && variant == VisibilityVariant.RightHidden)
            renderer.enabled = false;
        else
            renderer.enabled = true;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        string folderName = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }

    private static void CleanupSplits(List<RendererSplit> splits)
    {
        for (int i = 0; i < splits.Count; i++)
        {
            DestroyTemporary(splits[i].bodyMesh);
            DestroyTemporary(splits[i].leftMesh);
            DestroyTemporary(splits[i].rightMesh);
        }
    }

    private static void DestroyTemporary(Mesh mesh)
    {
        if (mesh != null && !EditorUtility.IsPersistent(mesh))
            UnityEngine.Object.DestroyImmediate(mesh);
    }
}
#endif
