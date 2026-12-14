using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 양철통을 관 뚜껑 안쪽에 매다는 천장 판과 고리 체인을 실행할 때 만듭니다(모델 파일 없이 코드로 만듦).
/// 원래 모델의 연결 막대(Ceiling_Mount)는 길이가 고정이라 관 뚜껑을 뚫고 나가므로 메뉴 9에서 숨기고 이 체인을 씁니다.
/// 천장 판은 관 뚜껑 안쪽면에 고정되고, 체인은 판과 통 윗면(attachPoint)을 매 프레임 잇습니다.
/// 통이 흔들려도(TinCanSway) 체인이 따라 기울어집니다.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(34700)] // 통 흔들림(34600)이 통 자세를 정한 뒤 체인을 맞춥니다.
public sealed class TinCanChain : MonoBehaviour
{
    [Header("연결 (메뉴 9가 채움)")]
    [Tooltip("관 내부 영역. 윗면이 관 뚜껑 안쪽면입니다.")]
    [SerializeField] private BoxCollider coffinInterior;
    [Tooltip("체인이 걸리는 통 윗면 가운데(RectCan_Body). 이 Transform의 위치를 씁니다.")]
    [SerializeField] private Transform attachPoint;
    [Tooltip("체인 재질의 바탕으로 쓸 렌더러(숨긴 Ceiling_Mount). 비어 있으면 URP Lit을 씁니다.")]
    [SerializeField] private Renderer materialSource;

    [Header("천장 판")]
    [SerializeField, Range(0.02f, 0.15f)] private float plateSize = 0.06f;
    [SerializeField, Range(0.002f, 0.02f)] private float plateThickness = 0.006f;

    [Header("고리")]
    [Tooltip("고리 하나의 바깥 길이(m)")]
    [SerializeField, Range(0.01f, 0.06f)] private float linkLength = 0.026f;
    [Tooltip("고리 하나의 바깥 폭(m)")]
    [SerializeField, Range(0.006f, 0.04f)] private float linkWidth = 0.015f;
    [Tooltip("고리 철사 반지름(m)")]
    [SerializeField, Range(0.001f, 0.006f)] private float wireRadius = 0.0024f;

    [Header("색")]
    [SerializeField] private Color chainColor = new Color(0.36f, 0.34f, 0.31f, 1f);
    [SerializeField, Range(0f, 1f)] private float metallic = 0.85f;
    [SerializeField, Range(0f, 1f)] private float smoothness = 0.45f;

    private Transform holder;
    private Transform plate;
    private Transform[] links;
    private Vector3 lastAttach;
    private Quaternion lastCoffinRotation;
    private Material chainMaterial;
    private static Mesh linkMesh;

    /// <summary>천장 판 아랫면 가운데(체인이 시작하는 점, 월드)입니다. 통 흔들림의 축으로도 씁니다.</summary>
    public Vector3 CeilingAnchor { get; private set; }

    public bool IsReady => holder != null;

    /// <summary>관 내부 영역(통 흔들림이 관 벽 검사에 씀)</summary>
    public BoxCollider CoffinInterior => coffinInterior;

    private void Awake()
    {
        Build();
    }

    private void OnDestroy()
    {
        if (holder != null)
            Destroy(holder.gameObject);
        if (chainMaterial != null)
            Destroy(chainMaterial);
    }

    private void LateUpdate()
    {
        if (holder == null || attachPoint == null)
            return;

        Vector3 attach = attachPoint.position;
        if ((attach - lastAttach).sqrMagnitude < 1e-10f && coffinInterior.transform.rotation == lastCoffinRotation)
            return;

        LayoutLinks(attach);
    }

    private void Build()
    {
        if (coffinInterior == null || attachPoint == null)
        {
            Debug.LogWarning("[양철통 체인] 관 내부 영역이나 통 윗면이 연결되지 않아 체인을 만들지 않습니다. 메뉴 9를 다시 실행하세요.", this);
            return;
        }

        Transform area = coffinInterior.transform;
        Vector3 attachLocal = area.InverseTransformPoint(attachPoint.position);
        float topLocal = coffinInterior.center.y + coffinInterior.size.y * 0.5f;
        Vector3 ceilingPoint = area.TransformPoint(new Vector3(attachLocal.x, topLocal, attachLocal.z));
        Vector3 up = area.up;
        CeilingAnchor = ceilingPoint - up * plateThickness;

        chainMaterial = CreateMaterial();

        // 체인은 통의 자식이 아니라 따로 둡니다(통이 흔들려도 천장 판은 고정).
        // 부모 배율에 영향받지 않도록 씬 최상위에 둡니다(씬을 다시 불러오면 함께 지워짐).
        holder = new GameObject($"{name}_Chain").transform;

        GameObject plateObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plateObject.name = "CeilingPlate";
        Destroy(plateObject.GetComponent<Collider>());
        plate = plateObject.transform;
        plate.SetParent(holder, false);
        plate.SetPositionAndRotation(ceilingPoint - up * (plateThickness * 0.5f), area.rotation);
        plate.localScale = new Vector3(plateSize, plateThickness, plateSize);
        SetupRenderer(plateObject.GetComponent<MeshRenderer>());

        if (linkMesh == null)
            linkMesh = CreateLinkMesh(linkLength, linkWidth, wireRadius);

        float length = Vector3.Distance(CeilingAnchor, attachPoint.position);
        float pitch = Mathf.Max(0.005f, linkLength - 4f * wireRadius); // 맞물린 고리 사이 간격 = 고리 안쪽 길이
        int count = Mathf.Max(1, Mathf.RoundToInt(length / pitch));
        links = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            var link = new GameObject($"Link{i}", typeof(MeshFilter), typeof(MeshRenderer));
            link.GetComponent<MeshFilter>().sharedMesh = linkMesh;
            SetupRenderer(link.GetComponent<MeshRenderer>());
            link.transform.SetParent(holder, false);
            links[i] = link.transform;
        }

        LayoutLinks(attachPoint.position);
        Debug.Log($"[양철통 체인] 천장 판과 고리 {count}개를 만들었습니다(길이 {length * 100f:F1}cm).", this);
    }

    private void LayoutLinks(Vector3 attach)
    {
        lastAttach = attach;
        lastCoffinRotation = coffinInterior.transform.rotation;

        Vector3 span = attach - CeilingAnchor;
        float length = span.magnitude;
        Vector3 down = length > 1e-5f ? span / length : -coffinInterior.transform.up;
        Vector3 side = Vector3.ProjectOnPlane(coffinInterior.transform.right, down);
        if (side.sqrMagnitude < 1e-6f)
            side = Vector3.ProjectOnPlane(coffinInterior.transform.forward, down);
        Quaternion baseRotation = Quaternion.LookRotation(side.normalized, -down); // 고리의 긴 축(y)을 체인 방향으로

        int count = links.Length;
        float step = length / count;
        for (int i = 0; i < count; i++)
        {
            Quaternion twist = Quaternion.AngleAxis(i % 2 == 0 ? 0f : 90f, Vector3.up); // 고리마다 90도씩 엇갈림
            links[i].SetPositionAndRotation(CeilingAnchor + down * (step * (i + 0.5f)), baseRotation * twist);
        }
    }

    private void SetupRenderer(MeshRenderer renderer)
    {
        renderer.sharedMaterial = chainMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off; // Quest 성능: 작은 부품은 그림자를 만들지 않음
        renderer.receiveShadows = true;
    }

    private Material CreateMaterial()
    {
        Material baseMaterial = materialSource != null ? materialSource.sharedMaterial : null;
        Material material = baseMaterial != null
            ? new Material(baseMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = "TinCanChain_Runtime";

        // 통 텍스처 대신 단색 금속으로 칠합니다(체인 메시에는 통 텍스처 좌표가 없음).
        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", null);
        if (material.HasProperty("_MetallicGlossMap"))
            material.SetTexture("_MetallicGlossMap", null);
        if (material.HasProperty("_BumpMap"))
            material.SetTexture("_BumpMap", null);
        material.DisableKeyword("_METALLICSPECGLOSSMAP");
        material.DisableKeyword("_NORMALMAP");
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", chainColor);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    /// <summary>
    /// 길쭉한 고리(양 끝이 반원인 타원 고리) 메시를 만듭니다. 긴 축은 y, 고리 면은 x-y 평면입니다.
    /// </summary>
    private static Mesh CreateLinkMesh(float outerLength, float outerWidth, float tube)
    {
        const int pathSegments = 28;
        const int tubeSides = 8;
        float a = Mathf.Max(0.0005f, outerWidth * 0.5f - tube);                 // 반원 중심선 반지름
        float s = Mathf.Max(0f, outerLength * 0.5f - tube - a);                  // 직선 부분 반 길이
        float straight = 2f * s;
        float arc = Mathf.PI * a;
        float perimeter = 2f * straight + 2f * arc;

        var vertices = new Vector3[pathSegments * tubeSides];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[pathSegments * tubeSides * 6];

        for (int i = 0; i < pathSegments; i++)
        {
            float d = perimeter * i / pathSegments;
            PathPoint(d, s, a, straight, arc, out Vector3 center, out Vector3 tangent);
            Vector3 outward = Vector3.Cross(tangent, Vector3.forward).normalized; // 고리 면 안에서 바깥 방향
            for (int j = 0; j < tubeSides; j++)
            {
                float angle = 2f * Mathf.PI * j / tubeSides;
                Vector3 normal = outward * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
                int index = i * tubeSides + j;
                vertices[index] = center + normal * tube;
                normals[index] = normal;
            }
        }

        int t = 0;
        for (int i = 0; i < pathSegments; i++)
        {
            int nextI = (i + 1) % pathSegments;
            for (int j = 0; j < tubeSides; j++)
            {
                int nextJ = (j + 1) % tubeSides;
                int v00 = i * tubeSides + j;
                int v01 = i * tubeSides + nextJ;
                int v10 = nextI * tubeSides + j;
                int v11 = nextI * tubeSides + nextJ;
                triangles[t++] = v00;
                triangles[t++] = v11;
                triangles[t++] = v10;
                triangles[t++] = v00;
                triangles[t++] = v01;
                triangles[t++] = v11;
            }
        }

        var mesh = new Mesh { name = "TinCanChainLink" };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>고리 중심선 위 거리 d의 점과 진행 방향입니다(반시계 방향).</summary>
    private static void PathPoint(float d, float s, float a, float straight, float arc, out Vector3 point, out Vector3 tangent)
    {
        if (d < straight)
        {
            // 오른쪽 직선: 아래 → 위
            point = new Vector3(a, -s + d, 0f);
            tangent = Vector3.up;
            return;
        }

        d -= straight;
        if (d < arc)
        {
            // 위쪽 반원
            float angle = d / a;
            point = new Vector3(a * Mathf.Cos(angle), s + a * Mathf.Sin(angle), 0f);
            tangent = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);
            return;
        }

        d -= arc;
        if (d < straight)
        {
            // 왼쪽 직선: 위 → 아래
            point = new Vector3(-a, s - d, 0f);
            tangent = Vector3.down;
            return;
        }

        d -= straight;
        // 아래쪽 반원
        float bottomAngle = Mathf.PI + d / a;
        point = new Vector3(a * Mathf.Cos(bottomAngle), -s + a * Mathf.Sin(bottomAngle), 0f);
        tangent = new Vector3(-Mathf.Sin(bottomAngle), Mathf.Cos(bottomAngle), 0f);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // 에디터에서는 체인을 만들지 않으므로 Scene 뷰에 연결선만 보여 줍니다.
        if (Application.isPlaying || coffinInterior == null || attachPoint == null)
            return;
        Transform area = coffinInterior.transform;
        Vector3 attachLocal = area.InverseTransformPoint(attachPoint.position);
        Vector3 ceiling = area.TransformPoint(new Vector3(attachLocal.x,
            coffinInterior.center.y + coffinInterior.size.y * 0.5f, attachLocal.z));
        Gizmos.color = new Color(0.8f, 0.7f, 0.4f);
        Gizmos.DrawLine(ceiling, attachPoint.position);
        Gizmos.DrawWireCube(ceiling, new Vector3(plateSize, plateThickness, plateSize));
    }
#endif
}
