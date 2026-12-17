using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 누운 자세 시작 시점(step16).
/// 예전(step13)에는 정면을 보면 관 뚜껑(바로 위)이 보였는데, 라이터·양철통을 쓰려면 고개를 많이 숙여야 했습니다.
/// 이제는 실행할 때마다 양철통 위치를 재서, 정면을 보면 화면 아래쪽에 양철통 윗부분이 걸쳐 보이도록 시선 높이를 정합니다.
///
/// 각도는 몸 기준 틀(카메라 부모)에서 잽니다. 0도 = 관의 발 쪽 수평, 90도 = 바로 위(관 뚜껑).
/// VR(ControllerHandPoseBridge)과 PC(PcSimulatorHandControls)가 같이 씁니다.
/// </summary>
public static class LyingStartView
{
    /// <summary>시선 높이를 이보다 낮추지 않습니다(발 쪽만 보게 되는 것을 막음).</summary>
    public const float MinimumTilt = 20f;
    /// <summary>바로 위(관 뚜껑). 양철통을 찾지 못하면 이 값(예전 방식)을 씁니다.</summary>
    public const float LidTilt = 90f;

    private static readonly List<Renderer> rendererBuffer = new();

    /// <summary>마지막으로 잰 내용(로그·자동 점검용): 어떤 통을, 눈의 어디에서 쟀는지.</summary>
    public static string LastDetail { get; private set; } = "";

    /// <summary>
    /// 양철통 몸체가 몸 기준 틀에서 보이는 높이 범위(도)를 잽니다. top은 화면에서 가장 위(뚜껑 쪽)에 보이는 점, bottom은 가장 아래.
    /// </summary>
    public static bool TryGetTinCanElevation(Transform bodyFrame, Quaternion bodyYaw, Vector3 eyeWorld,
        out float topElevation, out float bottomElevation)
    {
        topElevation = bottomElevation = 0f;
        HangingTinCanController can = Object.FindFirstObjectByType<HangingTinCanController>();
        if (can == null)
            return false;

        // 체인·천장 판이 섞이면 윗면이 뚜껑까지 올라가므로 몸체(RectCan_Body)만 잽니다. 없으면 통 전체.
        Transform body = FindDeep(can.transform, "RectCan_Body");
        rendererBuffer.Clear();
        (body != null ? body : can.transform).GetComponentsInChildren(false, rendererBuffer);

        Quaternion frame = bodyFrame != null ? bodyFrame.rotation : Quaternion.identity;
        Quaternion toBody = Quaternion.Inverse(frame * bodyYaw);
        float max = float.NegativeInfinity;
        float min = float.PositiveInfinity;
        int counted = 0;
        Vector3 sum = Vector3.zero;
        string names = "";
        foreach (Renderer r in rendererBuffer)
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer)
                continue;
            Bounds local = r.localBounds;
            counted++;
            sum += toBody * (r.bounds.center - eyeWorld);
            if (counted <= 3)
                names += (names.Length > 0 ? ", " : "") + r.name;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 d = toBody * (r.transform.TransformPoint(corner) - eyeWorld);
                float e = Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg;
                max = Mathf.Max(max, e);
                min = Mathf.Min(min, e);
            }
        }
        rendererBuffer.Clear();
        LastDetail = $"통 {can.name}/{(body != null ? body.name : "(몸체 없음)")}, 렌더러 {counted}개({names}), 눈 {eyeWorld:F2}, " +
                     $"눈에서 통 중심(몸 기준: x 옆·y 뚜껑 쪽·z 발 쪽) {(counted > 0 ? sum / counted : Vector3.zero):F2}, 높이 {min:F0}~{max:F0}도";

        if (float.IsInfinity(max))
            return false;
        topElevation = max;
        bottomElevation = min;
        return true;
    }

    /// <summary>
    /// 정면을 볼 때 양철통 윗면이 시선 중심보다 topBelowCenter도 아래에 오도록 하는 시선 높이(도)를 구합니다.
    /// 양철통을 찾지 못하면 false와 함께 90도(관 뚜껑)를 돌려줍니다.
    /// </summary>
    public static bool TryGetTilt(Transform bodyFrame, Quaternion bodyYaw, Vector3 eyeWorld, float topBelowCenter,
        out float tilt, out float tinTopElevation)
    {
        tilt = LidTilt;
        if (!TryGetTinCanElevation(bodyFrame, bodyYaw, eyeWorld, out tinTopElevation, out _))
            return false;
        tilt = Mathf.Clamp(tinTopElevation + topBelowCenter, MinimumTilt, LidTilt);
        return true;
    }

    /// <summary>
    /// 눈 위치가 관 안 공간(box) 밖이면 벽에서 margin(m)만큼 안쪽으로 옮긴 점을 돌려줍니다.
    /// VR의 머리 기준점(ControllerHandPoseBridge.UpdateHeadRest)과 같은 방식이라 PC에서도 같은 자리에서 잽니다.
    /// </summary>
    public static Vector3 ClampEyeInside(BoxCollider box, Vector3 eyeWorld, float margin)
    {
        if (box == null)
            return eyeWorld;
        Transform frame = box.transform;
        Vector3 scale = frame.lossyScale;
        Vector3 local = frame.InverseTransformPoint(eyeWorld) - box.center;
        Vector3 half = box.size * 0.5f;
        local.x = ClampAxis(local.x, half.x, margin, scale.x);
        local.y = ClampAxis(local.y, half.y, margin, scale.y);
        local.z = ClampAxis(local.z, half.z, margin, scale.z);
        return frame.TransformPoint(local + box.center);
    }

    private static float ClampAxis(float value, float half, float marginWorld, float scale)
    {
        float absScale = Mathf.Abs(scale) > 0.0001f ? Mathf.Abs(scale) : 1f;
        float limit = Mathf.Max(0f, half - marginWorld / absScale);
        return Mathf.Clamp(value, -limit, limit);
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        if (parent.name == name)
            return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDeep(parent.GetChild(i), name);
            if (found != null)
                return found;
        }
        return null;
    }
}
