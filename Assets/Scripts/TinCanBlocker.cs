using UnityEngine;

/// <summary>
/// 양철통의 Collider를 손·든 물체 장애물(HandBlockers)로 등록합니다. 실행할 때 HandBlockers가 통에 붙입니다(씬 변경 없음).
/// 몸체는 벽 Collider 5장을 합친 꽉 찬 상자 하나로 봅니다(뚜껑이 열린 뒤에도 안으로 손을 넣지 못함).
/// 바닥 뚜껑은 열릴 때 Collider가 꺼지면 자동으로 빠지고, 떨어진 자물쇠(통에서 분리됨)도 빠집니다.
/// 원래 연결 막대(Ceiling_Mount)는 숨겨져 Collider가 꺼져 있으므로 넣지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class TinCanBlocker : MonoBehaviour
{
    [Tooltip("손·든 물체를 통에 닿지 않게 막습니다.")]
    [SerializeField] private bool blockHands = true;
    [Tooltip("통 표면과 손·물체 사이 여유(m)")]
    [SerializeField, Range(0f, 0.05f)] private float margin = 0.01f;
    [Tooltip("실제 손이 이보다 깊이 들어가면 보이는 손을 통과시킵니다(m).")]
    [SerializeField, Range(0.05f, 0.5f)] private float passThroughDepth = 0.2f;

    private static readonly string[] SolidPartNames = { "Bottom_Lid", "Latch_Hasp", "Combination_Padlock" };

    /// <summary>몸체 상자(자동 점검용): 몸체 Transform과 로컬 중심·크기</summary>
    public Transform BodyTransform { get; private set; }
    public Vector3 BodyCenter { get; private set; }
    public Vector3 BodySize { get; private set; }

    private void OnEnable()
    {
        if (!blockHands)
            return;

        HandBlockers.Margin = margin;
        HandBlockers.MaxCorrection = passThroughDepth;
        int count = 0;

        Transform body = FindDeep(transform, "RectCan_Body");
        if (body != null)
        {
            BoxCollider[] walls = body.GetComponents<BoxCollider>();
            if (walls.Length > 0)
            {
                // 벽들의 로컬 범위를 합쳐 꽉 찬 상자로 만듭니다.
                Vector3 min = walls[0].center - walls[0].size * 0.5f;
                Vector3 max = walls[0].center + walls[0].size * 0.5f;
                foreach (BoxCollider wall in walls)
                {
                    min = Vector3.Min(min, wall.center - wall.size * 0.5f);
                    max = Vector3.Max(max, wall.center + wall.size * 0.5f);
                }

                HandBlockers.AddVolume(this, body, (min + max) * 0.5f, max - min, walls, transform);
                BodyTransform = body;
                BodyCenter = (min + max) * 0.5f;
                BodySize = max - min;
                count++;
            }
        }

        foreach (string partName in SolidPartNames)
        {
            Transform part = FindDeep(transform, partName);
            if (part == null)
                continue;
            foreach (BoxCollider box in part.GetComponents<BoxCollider>())
            {
                HandBlockers.AddVolume(this, part, box.center, box.size, new Collider[] { box }, transform);
                count++;
            }
        }

        Debug.Log($"[통 막기] 양철통 장애물 {count}개 등록(여유 {margin * 100f:F0}cm, {passThroughDepth * 100f:F0}cm 넘게 들어가면 통과).", this);
    }

    private void OnDisable()
    {
        HandBlockers.RemoveVolumes(this);
    }

    private static Transform FindDeep(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;
            Transform found = FindDeep(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }
}
