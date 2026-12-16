using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 관이 부서진 뒤 보이는 바깥(밤의 묘지 구덩이)을 프리팹으로 만듭니다(step13 수정, 2026-12-16).
/// 결과: Assets/Resources/BuriedFx/P_CoffinOutside.prefab, M_NightSky.mat(밤하늘).
/// 씬은 바꾸지 않습니다. 실행 중에 CoffinOutsideFx가 프리팹을 불러와 숨겨 두었다가 관이 부서질 때 켭니다.
/// 모델: Kenney Graveyard Kit(CC0) — Assets/kenney_graveyard-kit/Models/FBX format.
/// 좌표: 프리팹 원점 = 관 뚜껑 안쪽 면 가운데, +Y = 위, +Z = 관의 발 쪽, 단위 m.
/// </summary>
public static class BuriedOutsideBuilder
{
    private const string KitFolder = "Assets/kenney_graveyard-kit/Models/FBX format/";
    private const string ArtFolder = "Assets/_Project/Art/Outside";
    private const string ResourceFolder = "Assets/Resources/BuriedFx";
    public const string PrefabPath = ResourceFolder + "/P_CoffinOutside.prefab";
    public const string SkyPath = ResourceFolder + "/M_NightSky.mat";

    // 구덩이: 뚜껑 위로 1.35m가 땅 높이, 구덩이 입구는 관보다 조금 넓게
    private const float GroundHeight = 1.35f;
    private const float PitHalfWidth = 0.6f;
    private const float PitHalfLength = 1.45f;
    private const float CoffinHalfWidth = 0.35f;
    private const float CoffinHalfLength = 1.1f;

    [MenuItem("BURIED/개발 씬/관 밖 묘지 프리팹 만들기")]
    public static void Build()
    {
        var report = new StringBuilder("[관 밖] 묘지 프리팹 만들기\n");
        Directory.CreateDirectory(ArtFolder);
        Directory.CreateDirectory(ResourceFolder);

        Material wallSoil = MakeSoilMaterial("M_GraveSoil", new Color(0.42f, 0.33f, 0.25f), new Vector2(1.5f, 1.5f), 11);
        Material groundSoil = MakeSoilMaterial("M_GraveGround", new Color(0.3f, 0.3f, 0.24f), new Vector2(8f, 8f), 23);
        Material moon = MakeMoonMaterial();
        Material stars = MakeUnlitMaterial("M_Stars", new Color(0.9f, 0.92f, 1f));
        Mesh starMesh = MakeStarMesh();
        Material sky = MakeNightSky();

        var root = new GameObject("P_CoffinOutside");

        // 1) 구덩이 벽(입구 둘레, 뚜껑보다 조금 아래에서 땅 높이까지)
        Transform pit = Group(root.transform, "Pit");
        const float wallThickness = 0.5f;
        const float wallBottom = -0.6f;
        float wallHeight = GroundHeight - wallBottom;
        float wallCenterY = wallBottom + wallHeight * 0.5f;
        Slab(pit, "Wall_Left", new Vector3(-PitHalfWidth - wallThickness * 0.5f, wallCenterY, 0f), new Vector3(wallThickness, wallHeight, PitHalfLength * 2f + wallThickness * 2f), wallSoil, new Vector3(0f, 0f, -4f));
        Slab(pit, "Wall_Right", new Vector3(PitHalfWidth + wallThickness * 0.5f, wallCenterY, 0f), new Vector3(wallThickness, wallHeight, PitHalfLength * 2f + wallThickness * 2f), wallSoil, new Vector3(0f, 0f, 3f));
        Slab(pit, "Wall_Head", new Vector3(0f, wallCenterY, -PitHalfLength - wallThickness * 0.5f), new Vector3(PitHalfWidth * 2f, wallHeight, wallThickness), wallSoil, new Vector3(3f, 0f, 0f));
        Slab(pit, "Wall_Feet", new Vector3(0f, wallCenterY, PitHalfLength + wallThickness * 0.5f), new Vector3(PitHalfWidth * 2f, wallHeight, wallThickness), wallSoil, new Vector3(-4f, 0f, 0f));

        // 관 둘레를 메운 흙(관 위쪽 가장자리와 구덩이 벽 사이 빈틈)
        const float fillY = -0.03f;
        Slab(pit, "Fill_Left", new Vector3(-(CoffinHalfWidth + PitHalfWidth) * 0.5f, fillY, 0f), new Vector3(PitHalfWidth - CoffinHalfWidth, 0.06f, PitHalfLength * 2f), wallSoil, Vector3.zero);
        Slab(pit, "Fill_Right", new Vector3((CoffinHalfWidth + PitHalfWidth) * 0.5f, fillY, 0f), new Vector3(PitHalfWidth - CoffinHalfWidth, 0.06f, PitHalfLength * 2f), wallSoil, Vector3.zero);
        Slab(pit, "Fill_Head", new Vector3(0f, fillY, -(CoffinHalfLength + PitHalfLength) * 0.5f), new Vector3(CoffinHalfWidth * 2f, 0.06f, PitHalfLength - CoffinHalfLength), wallSoil, Vector3.zero);
        Slab(pit, "Fill_Feet", new Vector3(0f, fillY, (CoffinHalfLength + PitHalfLength) * 0.5f), new Vector3(CoffinHalfWidth * 2f, 0.06f, PitHalfLength - CoffinHalfLength), wallSoil, Vector3.zero);

        // 2) 땅(구덩이 입구만 비움)
        Transform ground = Group(root.transform, "Ground");
        const float groundExtent = 14f;
        const float groundThickness = 0.3f;
        float gy = GroundHeight - groundThickness * 0.5f;
        float sideWidth = groundExtent - PitHalfWidth;
        Slab(ground, "Ground_Left", new Vector3(-(PitHalfWidth + sideWidth * 0.5f), gy, 0f), new Vector3(sideWidth, groundThickness, groundExtent * 2f), groundSoil, Vector3.zero);
        Slab(ground, "Ground_Right", new Vector3(PitHalfWidth + sideWidth * 0.5f, gy, 0f), new Vector3(sideWidth, groundThickness, groundExtent * 2f), groundSoil, Vector3.zero);
        float endLength = groundExtent - PitHalfLength;
        Slab(ground, "Ground_Head", new Vector3(0f, gy, -(PitHalfLength + endLength * 0.5f)), new Vector3(PitHalfWidth * 2f, groundThickness, endLength), groundSoil, Vector3.zero);
        Slab(ground, "Ground_Feet", new Vector3(0f, gy, PitHalfLength + endLength * 0.5f), new Vector3(PitHalfWidth * 2f, groundThickness, endLength), groundSoil, Vector3.zero);
        // 파낸 흙 더미(구덩이 오른쪽 가장자리)
        GameObject mound = Slab(ground, "DirtMound", new Vector3(1.6f, GroundHeight + 0.05f, 0.4f), new Vector3(0.9f, 0.32f, 1.5f), wallSoil, new Vector3(0f, 8f, 4f));
        mound.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");

        // 3) 묘지 소품(Kenney Graveyard Kit, CC0). 높이(m)에 맞춰 크기를 정합니다.
        Transform props = Group(root.transform, "Graveyard");
        int placed = 0;
        // 누운 눈 위치(관 머리 쪽, 뚜껑 아래 약 0.2m, Z ≈ -0.96)에서 올려다볼 때 구덩이 입구 안에 보이도록 둡니다.
        placed += Prop(props, "gravestone-cross-large", new Vector3(0f, GroundHeight, -PitHalfLength - 0.08f), 0f, 1.25f, report);
        placed += Prop(props, "pine-crooked", new Vector3(-0.9f, GroundHeight, -2.7f), 150f, 4.8f, report);
        placed += Prop(props, "pine", new Vector3(1.4f, GroundHeight, 0.9f), 20f, 5.4f, report);
        placed += Prop(props, "pine-crooked", new Vector3(-1.5f, GroundHeight, 2.4f), 260f, 4.2f, report);
        placed += Prop(props, "shovel-dirt", new Vector3(0.85f, GroundHeight, -0.7f), 70f, 0.75f, report, new Vector3(0f, 0f, -12f));
        placed += Prop(props, "lantern-candle", new Vector3(-0.5f, GroundHeight, -PitHalfLength - 0.15f), 0f, 0.35f, report);
        placed += Prop(props, "gravestone-round", new Vector3(-1.1f, GroundHeight, -1.9f), 15f, 0.85f, report);
        placed += Prop(props, "gravestone-broken", new Vector3(1.0f, GroundHeight, -2.2f), -20f, 0.7f, report);
        placed += Prop(props, "cross-wood", new Vector3(0.9f, GroundHeight, 2.0f), 200f, 1.0f, report);
        placed += Prop(props, "gravestone-bevel", new Vector3(-1.0f, GroundHeight, 1.2f), 95f, 0.9f, report);
        placed += Prop(props, "gravestone-wide", new Vector3(-2.6f, GroundHeight, -2.4f), 30f, 0.8f, report);
        for (int i = 0; i < 5; i++)
            placed += Prop(props, "iron-fence", new Vector3(-4.2f, GroundHeight, -4f + i * 2f), 90f, 1.1f, report);
        placed += Prop(props, "rocks", new Vector3(0.9f, GroundHeight, 1.6f), 0f, 0.25f, report);

        // 4) 빛: 달빛(약한 푸른 방향광, 그림자 없음) + 등불(작은 따뜻한 점광원)
        Transform lights = Group(root.transform, "Lights");
        var moonLight = new GameObject("MoonLight").AddComponent<Light>();
        moonLight.transform.SetParent(lights, false);
        moonLight.transform.localRotation = Quaternion.Euler(72f, -25f, 0f);
        moonLight.type = LightType.Directional;
        moonLight.color = new Color(0.62f, 0.72f, 1f);
        moonLight.intensity = 0.35f;
        moonLight.shadows = LightShadows.None;
        var lantern = new GameObject("LanternLight").AddComponent<Light>();
        lantern.transform.SetParent(lights, false);
        lantern.transform.localPosition = new Vector3(-0.5f, GroundHeight + 0.25f, -PitHalfLength - 0.15f);
        lantern.type = LightType.Point;
        lantern.color = new Color(1f, 0.7f, 0.4f);
        lantern.intensity = 1.2f;
        lantern.range = 2.5f;
        lantern.shadows = LightShadows.None;

        // 5) 하늘: 달(누워서 올려다보면 보이는 자리)과 별
        Transform skyGroup = Group(root.transform, "Sky");
        var moonDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
        moonDisc.name = "Moon";
        Object.DestroyImmediate(moonDisc.GetComponent<Collider>());
        moonDisc.transform.SetParent(skyGroup, false);
        Vector3 moonDirection = new Vector3(-0.2f, 1f, 0.12f).normalized; // 누운 눈에서 조금 왼쪽·발 쪽 위
        moonDisc.transform.localPosition = new Vector3(0f, 0f, -0.96f) + moonDirection * 60f;
        moonDisc.transform.localRotation = Quaternion.LookRotation(moonDirection); // 앞면(-Z 쪽에서 보임)이 아래를 봄
        moonDisc.transform.localScale = Vector3.one * 4f;
        SetupRenderer(moonDisc, moon);
        var starObject = new GameObject("Stars", typeof(MeshFilter), typeof(MeshRenderer));
        starObject.transform.SetParent(skyGroup, false);
        starObject.GetComponent<MeshFilter>().sharedMesh = starMesh;
        SetupRenderer(starObject, stars);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        report.AppendLine($"- 프리팹 저장: {PrefabPath} (Kenney 모델 {placed}개, 구덩이 벽 4·흙 메움 4·땅 4·흙 더미, 달빛·등불, 달·별)");
        report.AppendLine($"- 밤하늘 재질: {SkyPath} ({(sky != null ? sky.shader.name : "실패")})");
        Debug.Log(report.ToString());
    }

    private static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject Slab(Transform parent, string name, Vector3 position, Vector3 size, Material material, Vector3 euler)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // 손·판자 조각과 부딪히지 않게
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        SetupRenderer(go, material);
        return go;
    }

    private static void SetupRenderer(GameObject go, Material material)
    {
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static int Prop(Transform parent, string model, Vector3 position, float yaw, float height, StringBuilder report, Vector3? extraEuler = null)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + model + ".fbx");
        if (source == null)
        {
            report.AppendLine($"- [없음] {model}.fbx");
            return 0;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(extraEuler ?? Vector3.zero);
        instance.transform.localScale = Vector3.one;

        // 높이에 맞춰 크기를 정하고, 바닥이 땅에 닿게 옮깁니다.
        Bounds bounds = WorldBounds(instance);
        float scale = bounds.size.y > 0.0001f ? height / bounds.size.y : 1f;
        instance.transform.localScale = Vector3.one * scale;
        bounds = WorldBounds(instance);
        instance.transform.localPosition = position + new Vector3(0f, -bounds.min.y, 0f);
        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        foreach (Collider c in instance.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);
        return 1;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // ───────────── 재질·텍스처 ─────────────

    private static Material MakeSoilMaterial(string name, Color tint, Vector2 tiling, int seed)
    {
        string texturePath = $"{ArtFolder}/T_{name.Substring(2)}.png";
        WriteTexture(texturePath, MakeSoilTexture(seed), true);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

        string path = $"{ArtFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        material.SetTexture("_BaseMap", texture);
        material.SetTextureScale("_BaseMap", tiling);
        material.SetColor("_BaseColor", tint);
        material.SetFloat("_Smoothness", 0.05f);
        material.SetFloat("_SpecularHighlights", 1f); // 흙은 반사 끔
        material.DisableKeyword("_SPECULAR_COLOR");
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D MakeSoilTexture(int seed)
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        var rng = new System.Random(seed);
        float ox = rng.Next(0, 1000), oy = rng.Next(0, 1000);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 이어 붙여도 이음매가 안 보이게 원통 좌표로 노이즈를 뽑습니다.
                float u = x / (float)size * Mathf.PI * 2f, v = y / (float)size * Mathf.PI * 2f;
                float n = 0f, amp = 0.55f, freq = 1.5f;
                for (int o = 0; o < 4; o++)
                {
                    n += amp * Mathf.PerlinNoise(ox + Mathf.Cos(u) * freq + Mathf.Sin(v) * freq * 0.7f, oy + Mathf.Sin(u) * freq + Mathf.Cos(v) * freq * 0.7f);
                    amp *= 0.5f;
                    freq *= 2.1f;
                }
                float grain = (float)rng.NextDouble();
                float pebble = grain > 0.985f ? 0.35f : 0f;
                float value = Mathf.Clamp01(0.35f + n * 0.75f + (grain - 0.5f) * 0.12f + pebble);
                pixels[y * size + x] = new Color(value, value * 0.93f, value * 0.85f);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Material MakeMoonMaterial()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var rng = new System.Random(7);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float crater = Mathf.PerlinNoise(x * 0.09f, y * 0.09f);
                float shade = Mathf.Lerp(0.78f, 1f, crater) * (1f - 0.15f * r);
                float alpha = r < 0.96f ? 1f : 0f;
                tex.SetPixel(x, y, new Color(shade, shade * 0.98f, shade * 0.9f, alpha));
            }
        }
        tex.Apply();
        string texturePath = $"{ArtFolder}/T_Moon.png";
        WriteTexture(texturePath, tex, false);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

        Material material = MakeUnlitMaterial("M_Moon", new Color(1f, 0.98f, 0.9f));
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", 0.5f);
        material.EnableKeyword("_ALPHATEST_ON");
        material.renderQueue = 2450;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material MakeUnlitMaterial(string name, Color color)
    {
        string path = $"{ArtFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = Shader.Find("Universal Render Pipeline/Unlit");
        material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Cull"))
            material.SetFloat("_Cull", 0f); // 양면
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material MakeNightSky()
    {
        Shader shader = Shader.Find("Skybox/Procedural");
        if (shader == null)
            return null;
        var material = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, SkyPath);
        }

        material.shader = shader;
        material.SetFloat("_SunDisk", 0f);
        material.SetFloat("_SunSize", 0f);
        material.SetFloat("_AtmosphereThickness", 0.35f);
        material.SetColor("_SkyTint", new Color(0.22f, 0.27f, 0.45f));
        material.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.03f));
        material.SetFloat("_Exposure", 0.28f);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>하늘 반구에 작은 사각형 별 400개(하나의 메시, 그리기 한 번)</summary>
    private static Mesh MakeStarMesh()
    {
        string path = $"{ArtFolder}/StarDome.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = "StarDome" };
            AssetDatabase.CreateAsset(mesh, path);
        }

        var rng = new System.Random(31);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        const int count = 600;
        const float radius = 70f;
        for (int i = 0; i < count; i++)
        {
            float azimuth = (float)rng.NextDouble() * Mathf.PI * 2f;
            // 하늘 반구에 고르게(높이의 사인값을 고르게 뽑음)
            float elevation = Mathf.Asin(Mathf.Lerp(Mathf.Sin(18f * Mathf.Deg2Rad), 1f, (float)rng.NextDouble()));
            Vector3 dir = new Vector3(Mathf.Cos(elevation) * Mathf.Cos(azimuth), Mathf.Sin(elevation), Mathf.Cos(elevation) * Mathf.Sin(azimuth));
            float size = Mathf.Lerp(0.07f, 0.22f, (float)(rng.NextDouble() * rng.NextDouble() * rng.NextDouble()));
            Vector3 right = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.forward : Vector3.up).normalized * size;
            Vector3 up = Vector3.Cross(right.normalized, dir) * size;
            Vector3 c = dir * radius;
            int b = vertices.Count;
            vertices.Add(c - right - up);
            vertices.Add(c + right - up);
            vertices.Add(c + right + up);
            vertices.Add(c - right + up);
            triangles.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void WriteTexture(string path, Texture2D texture, bool repeat)
    {
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null)
        {
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.alphaIsTransparency = !repeat;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
        }
    }
}
