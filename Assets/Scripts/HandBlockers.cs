using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 손(VR·PC)과 손에 든 물체(라이터·망치)가 통과하면 안 되는 장애물(양철통 등) 목록과 밀어내기 계산입니다.
/// 손목 목표 위치를 정하는 곳(ControllerHandPoseBridge, PcSimulatorHandControls)이 ComputeHandPush로 보정량을 받아 손을 표면에서 멈춥니다.
/// 든 물체는 손째로 밀어냅니다(물체만 밀면 손과 떨어져 보임).
/// 깊이 넣어도 반대편으로 튀어 넘어가지 않도록, 직전 위치가 있던 면 쪽으로 밀어냅니다.
/// 실제 손이 아주 깊이(MaxCorrection 넘게) 들어가면 보이는 손을 통과시킵니다(VR에서 손이 계속 붙잡혀 있지 않게).
/// </summary>
public static class HandBlockers
{
    /// <summary>장애물 표면과 손·물체 사이 여유(m)</summary>
    public static float Margin = 0.01f;
    /// <summary>이보다 크게 밀어내야 하면(실제 손이 깊이 들어감) 막지 않고 통과시킵니다(m).</summary>
    public static float MaxCorrection = 0.2f;
    /// <summary>든 물체 표면을 이 간격(m)마다 점으로 나눠 검사합니다.</summary>
    public static float HeldSampleSpacing = 0.03f;

    private const int Iterations = 4;
    private const float WristRadius = 0.03f;
    private const float PalmRadius = 0.025f;
    private const float FingerRadius = 0.01f;
    private static readonly string[] Fingers = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
    private static readonly string[] Segments = { "A", "B", "C", "C_end" };

    private sealed class Volume
    {
        public object owner;
        public Transform transform;
        public Vector3 center;
        public Vector3 halfSize;
        public Collider[] sources;   // 하나라도 켜져 있어야 막음. 비어 있으면 항상 막음
        public Transform requireUnder; // 이 Transform 아래에 있을 때만 막음(떨어진 자물쇠 등 제외)

        public bool IsActive
        {
            get
            {
                if (transform == null || !transform.gameObject.activeInHierarchy)
                    return false;
                if (requireUnder != null && !transform.IsChildOf(requireUnder))
                    return false;
                if (sources == null || sources.Length == 0)
                    return true;
                foreach (Collider c in sources)
                {
                    if (c != null && c.enabled && c.gameObject.activeInHierarchy)
                        return true;
                }

                return false;
            }
        }
    }

    private sealed class HandBones
    {
        public Transform[] bones;
        public float[] radii;
    }

    private static readonly List<Volume> Volumes = new List<Volume>();
    private static readonly Dictionary<Transform, Collider[]> Held = new Dictionary<Transform, Collider[]>();
    private static readonly Dictionary<Transform, HandBones> BoneCache = new Dictionary<Transform, HandBones>();
    private static readonly List<Vector3> PointBuffer = new List<Vector3>(128);
    private static readonly List<Vector3> PreviousBuffer = new List<Vector3>(128);
    private static readonly List<float> RadiusBuffer = new List<float>(128);
    private static readonly HashSet<Transform> LoggedBlocked = new HashSet<Transform>();
    private static readonly HashSet<Transform> LoggedPassThrough = new HashSet<Transform>();

    /// <summary>
    /// 손·든 물체가 장애물을 밀었을 때(실제 손 보정 때만, 자동 점검 계산은 제외) 알립니다.
    /// (장애물 주인, 가장 깊이 들어간 점, 꺼낸 이동량). 통 흔들림(TinCanSway)이 받습니다.
    /// </summary>
    public static event System.Action<object, Vector3, Vector3> Contact;

    private static object contactOwner;
    private static Vector3 contactPoint;

    /// <summary>켜져 있는 장애물이 하나라도 있으면 true</summary>
    public static bool HasVolumes => Volumes.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Volumes.Clear();
        Held.Clear();
        BoneCache.Clear();
        LoggedBlocked.Clear();
        LoggedPassThrough.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Contact = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>씬을 불러올 때마다(타이틀 복귀 포함) 양철통에 장애물 등록 컴포넌트를 붙입니다. 씬은 바꾸지 않습니다.</summary>
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        LoggedBlocked.Clear();
        LoggedPassThrough.Clear();
        foreach (HangingTinCanController can in Object.FindObjectsByType<HangingTinCanController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (can.gameObject.scene != scene)
                continue;
            if (can.GetComponent<TinCanBlocker>() == null)
                can.gameObject.AddComponent<TinCanBlocker>();
            if (can.GetComponent<TinCanSway>() == null)
                can.gameObject.AddComponent<TinCanSway>();
        }
    }

    /// <summary>장애물 상자 하나를 등록합니다. center·size는 transform의 로컬 공간 값입니다.</summary>
    public static void AddVolume(object owner, Transform transform, Vector3 center, Vector3 size,
        Collider[] sources = null, Transform requireUnder = null)
    {
        if (transform == null)
            return;
        Volumes.Add(new Volume
        {
            owner = owner,
            transform = transform,
            center = center,
            halfSize = size * 0.5f,
            sources = sources,
            requireUnder = requireUnder
        });
    }

    public static void RemoveVolumes(object owner)
    {
        Volumes.RemoveAll(v => v.owner == owner);
    }

    /// <summary>잡기 컴포넌트가 물체를 쥘 때 부릅니다. 그 손목으로 막기를 계산할 때 물체 Collider도 함께 검사합니다.</summary>
    public static void SetHeld(Transform wrist, Collider[] colliders)
    {
        if (wrist == null)
            return;
        if (colliders == null || colliders.Length == 0)
            Held.Remove(wrist);
        else
            Held[wrist] = colliders;
    }

    public static void ClearHeld(Transform wrist)
    {
        if (wrist != null)
            Held.Remove(wrist);
    }

    /// <summary>
    /// 손목을 wristNow에서 wristTarget으로 옮길 때, 손(손목·손바닥·손가락 마디)과 든 물체가 장애물에 들어가지 않도록 더할 보정량(월드)을 줍니다.
    /// 손의 현재 자세(뼈 위치)를 그대로 평행 이동한다고 보고 계산합니다.
    /// </summary>
    public static Vector3 ComputeHandPush(Transform wrist, bool rightHand, Vector3 wristNow, Vector3 wristTarget)
    {
        Vector3 push = ComputeHandPushCore(wrist, rightHand, wristNow, wristNow, wristTarget, out bool passThrough);
        if (passThrough)
        {
            if (LoggedPassThrough.Add(wrist))
                Debug.Log($"[통 막기] {(rightHand ? "오른손" : "왼손")}이 장애물 안으로 {MaxCorrection * 100f:F0}cm 넘게 들어가 통과시킵니다(이 안내는 손마다 한 번).");
            return Vector3.zero;
        }

        if (push != Vector3.zero)
            Contact?.Invoke(contactOwner, contactPoint, push);

        if (push != Vector3.zero && LoggedBlocked.Add(wrist))
            Debug.Log($"[통 막기] {(rightHand ? "오른손" : "왼손")}{(Held.ContainsKey(wrist) ? "(물체 든 채)" : "")}이 양철통에 닿아 표면에서 멈춤 (보정 {push.magnitude * 100f:F1}cm, 손목 목표={wristTarget:F3}, 닿은 점={contactPoint:F3}, 이 안내는 손마다 한 번)");
        return push;
    }

    /// <summary>
    /// 로그 없이 보정량만 계산합니다. wristPrevious는 "직전에 손목이 있던 곳"(어느 면으로 꺼낼지 정하는 기준)이며 보통 wristNow와 같습니다.
    /// passThrough가 true면 보정이 MaxCorrection을 넘어 막지 않기로 한 것입니다(반환값 0).
    /// </summary>
    public static Vector3 ComputeHandPushCore(Transform wrist, bool rightHand, Vector3 wristNow, Vector3 wristPrevious,
        Vector3 wristTarget, out bool passThrough)
    {
        passThrough = false;
        if (wrist == null || Volumes.Count == 0)
            return Vector3.zero;

        CollectPoints(wrist, rightHand, wristNow, wristPrevious, wristTarget);
        Vector3 push = ComputePush();
        if (push.magnitude > MaxCorrection)
        {
            passThrough = true;
            return Vector3.zero;
        }

        return push;
    }

    /// <summary>손목을 wristTarget에 두었을 때 손·든 물체 점 중 collider에 가장 가까운 거리(m)입니다(자동 점검용).</summary>
    public static float MinDistanceTo(Collider collider, Transform wrist, bool rightHand, Vector3 wristNow, Vector3 wristTarget)
    {
        if (collider == null || wrist == null)
            return float.PositiveInfinity;
        CollectPoints(wrist, rightHand, wristNow, wristNow, wristTarget);
        float best = float.PositiveInfinity;
        for (int i = 0; i < PointBuffer.Count; i++)
        {
            Vector3 p = PointBuffer[i];
            best = Mathf.Min(best, Vector3.Distance(collider.ClosestPoint(p), p) - RadiusBuffer[i]);
        }

        return best;
    }

    /// <summary>그 손목에 등록된 든 물체 Collider(자동 점검이 잠시 바꿨다가 되돌릴 때 씀)</summary>
    public static bool TryGetHeld(Transform wrist, out Collider[] colliders)
    {
        colliders = null;
        return wrist != null && Held.TryGetValue(wrist, out colliders);
    }

    public static int ActiveVolumeCount
    {
        get
        {
            int count = 0;
            foreach (Volume v in Volumes)
            {
                if (v.IsActive)
                    count++;
            }

            return count;
        }
    }

    public static int BoneCount(Transform wrist, bool rightHand)
    {
        HandBones bones = wrist != null ? GetBones(wrist, rightHand) : null;
        return bones != null ? bones.bones.Length : 0;
    }

    private static void CollectPoints(Transform wrist, bool rightHand, Vector3 wristNow, Vector3 wristPrevious, Vector3 wristTarget)
    {
        PointBuffer.Clear();
        PreviousBuffer.Clear();
        RadiusBuffer.Clear();
        Vector3 shift = wristTarget - wristNow;
        Vector3 previousShift = wristPrevious - wristNow;

        AddPoint(wristNow, WristRadius, shift, previousShift);
        HandBones bones = GetBones(wrist, rightHand);
        if (bones != null)
        {
            for (int i = 0; i < bones.bones.Length; i++)
            {
                Transform bone = bones.bones[i];
                if (bone != null)
                    AddPoint(bone.position, bones.radii[i], shift, previousShift);
            }
        }

        if (Held.TryGetValue(wrist, out Collider[] held))
            AddHeldPoints(held, shift, previousShift);
    }

    private static void AddPoint(Vector3 current, float radius, Vector3 shift, Vector3 previousShift)
    {
        PreviousBuffer.Add(current + previousShift);
        PointBuffer.Add(current + shift);
        RadiusBuffer.Add(radius);
    }

    private static void AddHeldPoints(Collider[] colliders, Vector3 shift, Vector3 previousShift)
    {
        foreach (Collider c in colliders)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy)
                continue;

            if (c is BoxCollider box)
            {
                AddBoxSamples(box, shift, previousShift);
            }
            else
            {
                Bounds b = c.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 p = new Vector3(
                        (corner & 1) == 0 ? b.min.x : b.max.x,
                        (corner & 2) == 0 ? b.min.y : b.max.y,
                        (corner & 4) == 0 ? b.min.z : b.max.z);
                    AddPoint(p, 0f, shift, previousShift);
                }
            }
        }
    }

    /// <summary>상자 Collider의 긴 축을 따라 일정 간격으로 단면 네 모서리와 가운데를 점으로 넣습니다(긴 손잡이가 모서리 사이로 빠지지 않게).</summary>
    private static void AddBoxSamples(BoxCollider box, Vector3 shift, Vector3 previousShift)
    {
        Transform t = box.transform;
        Vector3 half = box.size * 0.5f;
        Vector3 scale = t.lossyScale;
        Vector3 worldSize = new Vector3(Mathf.Abs(box.size.x * scale.x), Mathf.Abs(box.size.y * scale.y), Mathf.Abs(box.size.z * scale.z));
        int longAxis = worldSize.x >= worldSize.y ? (worldSize.x >= worldSize.z ? 0 : 2) : (worldSize.y >= worldSize.z ? 1 : 2);
        int a1 = (longAxis + 1) % 3;
        int a2 = (longAxis + 2) % 3;
        int steps = Mathf.Clamp(Mathf.CeilToInt(worldSize[longAxis] / Mathf.Max(0.005f, HeldSampleSpacing)), 1, 32);

        for (int s = 0; s <= steps; s++)
        {
            float along = Mathf.Lerp(-half[longAxis], half[longAxis], s / (float)steps);
            for (int k = 0; k < 5; k++)
            {
                Vector3 local = Vector3.zero;
                local[longAxis] = along;
                if (k < 4)
                {
                    local[a1] = (k & 1) == 0 ? -half[a1] : half[a1];
                    local[a2] = (k & 2) == 0 ? -half[a2] : half[a2];
                }

                AddPoint(t.TransformPoint(box.center + local), 0f, shift, previousShift);
            }
        }
    }

    /// <summary>모든 점이 장애물 밖에 있도록 하는 이동량을 반복해서 구합니다.</summary>
    private static Vector3 ComputePush()
    {
        Vector3 total = Vector3.zero;
        contactOwner = null;
        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            Vector3 best = Vector3.zero;
            float bestSqr = 0f;
            object bestOwner = null;
            Vector3 bestPoint = Vector3.zero;
            for (int i = 0; i < PointBuffer.Count; i++)
            {
                Vector3 p = PointBuffer[i] + total;
                foreach (Volume v in Volumes)
                {
                    if (!v.IsActive)
                        continue;
                    if (TryPushOut(v, p, RadiusBuffer[i], PreviousBuffer[i], out Vector3 delta))
                    {
                        float sqr = delta.sqrMagnitude;
                        if (sqr > bestSqr)
                        {
                            bestSqr = sqr;
                            best = delta;
                            bestOwner = v.owner;
                            bestPoint = p;
                        }
                    }
                }
            }

            if (bestSqr <= 0f)
                break;
            if (iteration == 0)
            {
                contactOwner = bestOwner;
                contactPoint = bestPoint;
            }

            total += best;
        }

        return total;
    }

    /// <summary>
    /// 점(반지름 radius)이 상자 안에 있으면 밖으로 꺼내는 이동량을 줍니다.
    /// 직전 위치(previous)가 상자 밖 어느 면 쪽에 있었다면 그 면으로 꺼냅니다(반대편으로 튀어 넘어가지 않게).
    /// </summary>
    private static bool TryPushOut(Volume v, Vector3 point, float radius, Vector3 previous, out Vector3 delta)
    {
        delta = Vector3.zero;
        Transform t = v.transform;
        Vector3 scale = t.lossyScale;
        float pad = radius + Margin;
        Vector3 e = v.halfSize + new Vector3(
            pad / Mathf.Max(1e-4f, Mathf.Abs(scale.x)),
            pad / Mathf.Max(1e-4f, Mathf.Abs(scale.y)),
            pad / Mathf.Max(1e-4f, Mathf.Abs(scale.z)));

        Vector3 q = t.InverseTransformPoint(point) - v.center;
        if (Mathf.Abs(q.x) >= e.x || Mathf.Abs(q.y) >= e.y || Mathf.Abs(q.z) >= e.z)
            return false;

        Vector3 prev = t.InverseTransformPoint(previous) - v.center;
        int bestAxis = -1;
        float bestSide = 0f;
        float bestWorldDepth = float.PositiveInfinity;

        // 1) 직전 위치가 밖에 있던 면 중 가장 얕은 면
        for (int axis = 0; axis < 3; axis++)
        {
            if (Mathf.Abs(prev[axis]) < e[axis])
                continue;
            float side = Mathf.Sign(prev[axis]);
            float depth = (e[axis] - side * q[axis]) * Mathf.Abs(scale[axis]);
            if (depth < bestWorldDepth)
            {
                bestWorldDepth = depth;
                bestAxis = axis;
                bestSide = side;
            }
        }

        // 2) 직전에도 안이었으면 가장 가까운 면
        if (bestAxis < 0)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                float side = q[axis] >= 0f ? 1f : -1f;
                float depth = (e[axis] - Mathf.Abs(q[axis])) * Mathf.Abs(scale[axis]);
                if (depth < bestWorldDepth)
                {
                    bestWorldDepth = depth;
                    bestAxis = axis;
                    bestSide = side;
                }
            }
        }

        Vector3 localDelta = Vector3.zero;
        localDelta[bestAxis] = bestSide * e[bestAxis] - q[bestAxis];
        delta = t.TransformVector(localDelta);
        return true;
    }

    private static HandBones GetBones(Transform wrist, bool rightHand)
    {
        if (BoneCache.TryGetValue(wrist, out HandBones cached))
            return cached;

        string suffix = rightHand ? "_R" : "_L";
        var bones = new List<Transform>();
        var radii = new List<float>();
        foreach (string finger in Fingers)
        {
            foreach (string segment in Segments)
            {
                string boneName = segment == "C_end" ? finger + "C" + suffix + "_end" : finger + segment + suffix;
                Transform bone = FindDescendant(wrist, boneName);
                if (bone == null)
                    continue;
                bones.Add(bone);
                radii.Add(segment == "A" && finger != "Thumb" ? PalmRadius : FingerRadius);
            }
        }

        HandBones result = bones.Count > 0 ? new HandBones { bones = bones.ToArray(), radii = radii.ToArray() } : null;
        if (result == null)
            Debug.LogWarning($"[통 막기] {wrist.name} 아래에서 손가락 뼈를 찾지 못해 손목만 검사합니다.");
        BoneCache[wrist] = result;
        return result;
    }

    private static Transform FindDescendant(Transform root, string targetName)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName)
                return child;
            Transform found = FindDescendant(child, targetName);
            if (found != null)
                return found;
        }

        return null;
    }
}
