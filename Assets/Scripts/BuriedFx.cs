using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 소리·효과 공용 도우미(step10).
/// - 효과 재질은 Assets/Resources/BuriedFx/ 에 두어 빌드에 반드시 들어가게 합니다(셰이더가 빠져 분홍·투명으로 보이는 문제 방지).
/// - 소리는 파일 없이 코드로 만듭니다(22.05kHz, 처음 한 번만 만들고 재사용). 파일을 꽂을 칸은 각 컴포넌트에 있습니다.
/// - 씬을 불러올 때마다(타이틀 복귀 포함) 라이터·관·양철통·게임 흐름에 효과 컴포넌트를 붙입니다(씬 변경 없음).
/// 모든 AudioSource는 AudioListener.volume(설정 음량)을 따릅니다.
/// </summary>
public static class BuriedFx
{
    public const int SampleRate = 22050;
    private const string MaterialFolder = "BuriedFx/";

    private static Material alphaMaterial;
    private static Material additiveMaterial;
    private static Material chipMaterial;
    private static Texture2D softDot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (LighterController lighter in Object.FindObjectsByType<LighterController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            AddOnce<LighterIgnitionFx>(lighter.gameObject, scene);
            AddOnce<LighterFlameFx>(lighter.gameObject, scene); // step11 불빛 일렁임·움직임 반응·연기·그림자
            AddOnce<LighterDustFx>(lighter.gameObject, scene); // step14 불빛 근처 먼지
        }
        foreach (BreakableCoffin coffin in Object.FindObjectsByType<BreakableCoffin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            AddOnce<CoffinHitDebris>(coffin.gameObject, scene);
            AddOnce<CoffinWoodFx>(coffin.gameObject, scene); // step13 나무 재질·흠집·흙
            AddOnce<CoffinOutsideFx>(coffin.gameObject, scene); // step13 수정: 부서진 뒤 밤의 묘지
        }
        foreach (HangingTinCanController can in Object.FindObjectsByType<HangingTinCanController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            AddOnce<TinCanClack>(can.gameObject, scene);
        foreach (GameFlowManager flow in Object.FindObjectsByType<GameFlowManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            AddOnce<AmbientSoundscape>(flow.gameObject, scene);
            AddOnce<ViewVignette>(flow.gameObject, scene); // step14 평소 화면 가장자리 아주 약하게 어둡게
        }
    }

    private static void AddOnce<T>(GameObject target, Scene scene) where T : Component
    {
        if (target.scene == scene && target.GetComponent<T>() == null)
            target.AddComponent<T>();
    }

    // ───────────── 재질 ─────────────

    /// <summary>먼지 등 반투명 입자(부드러운 원 텍스처)</summary>
    public static Material AlphaMaterial => alphaMaterial != null ? alphaMaterial : (alphaMaterial = MakeParticleMaterial("FX_ParticleAlpha"));
    /// <summary>스파크 등 빛나는 입자(더하기 합성)</summary>
    public static Material AdditiveMaterial => additiveMaterial != null ? additiveMaterial : (additiveMaterial = MakeParticleMaterial("FX_ParticleAdditive"));
    /// <summary>나무 조각(빛을 받는 불투명 재질)</summary>
    public static Material ChipMaterial
    {
        get
        {
            if (chipMaterial != null)
                return chipMaterial;
            Material source = Resources.Load<Material>(MaterialFolder + "FX_ChipLit");
            if (source == null)
            {
                Debug.LogError("[효과] Resources/BuriedFx/FX_ChipLit 재질이 없습니다. 나무 조각이 보이지 않을 수 있습니다.");
                return null;
            }

            chipMaterial = new Material(source) { name = "FX_ChipLit_Runtime" };
            return chipMaterial;
        }
    }

    /// <summary>Resources 재질 세 개가 모두 있는지(자동 점검용)</summary>
    public static bool MaterialsAvailable =>
        Resources.Load<Material>(MaterialFolder + "FX_ParticleAlpha") != null &&
        Resources.Load<Material>(MaterialFolder + "FX_ParticleAdditive") != null &&
        Resources.Load<Material>(MaterialFolder + "FX_ChipLit") != null;

    private static Material MakeParticleMaterial(string assetName)
    {
        Material source = Resources.Load<Material>(MaterialFolder + assetName);
        if (source == null)
        {
            Debug.LogError($"[효과] Resources/BuriedFx/{assetName} 재질이 없습니다. 입자가 보이지 않을 수 있습니다.");
            return null;
        }

        var material = new Material(source) { name = assetName + "_Runtime" };
        Texture2D dot = SoftDot;
        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", dot);
        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", dot);
        return material;
    }

    private static Texture2D SoftDot
    {
        get
        {
            if (softDot != null)
                return softDot;
            const int size = 32;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "FX_SoftDot", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }

            softDot.SetPixels32(pixels);
            softDot.Apply(false, true);
            return softDot;
        }
    }

    // ───────────── 입자 ─────────────

    /// <summary>코드로 입자 시스템 하나를 만듭니다. 그림자 없음, 월드 공간, 직접 Emit()으로만 뿌림.</summary>
    public static ParticleSystem CreateParticles(string name, Transform parent, Material material, int maxParticles)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        // 반복 재생 상태로 두고(내보내기는 끔) Emit()한 입자가 언제나 움직이게 합니다.
        // 반복을 끄면 시작 후 5초(기본 길이)가 지나 시스템이 멈춰, 그 뒤 Emit한 입자가 제자리에 멈춰 보일 수 있습니다.
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.scalingMode = ParticleSystemScalingMode.Shape;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false; // Emit()으로만

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        ps.Play();
        return ps;
    }

    // ───────────── 소리 ─────────────

    /// <summary>위치 있는(3D) 소리용 AudioSource를 붙입니다.</summary>
    public static AudioSource CreateSource(GameObject host, bool spatial, float minDistance = 0.15f, float maxDistance = 3f)
    {
        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        source.ignoreListenerVolume = false; // 설정 음량(AudioListener.volume)을 따름
        source.ignoreListenerPause = false;
        return source;
    }

    public static AudioClip MakeClip(string name, float[] data, bool normalize = true, float peak = 0.9f)
    {
        if (normalize)
        {
            float max = 1e-5f;
            foreach (float v in data)
                max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < data.Length; i++)
                data[i] *= k;
        }

        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>재현 가능한 잡음(같은 seed면 같은 소리)</summary>
    public sealed class Noise
    {
        private uint state;
        public Noise(uint seed) { state = seed == 0 ? 1u : seed; }

        public float Next()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state / (float)uint.MaxValue) * 2f - 1f;
        }
    }

    /// <summary>한 극 저역 통과 필터 계수(차단 주파수 Hz)</summary>
    public static float LowPassAlpha(float cutoffHz)
    {
        float rc = 1f / (2f * Mathf.PI * Mathf.Max(1f, cutoffHz));
        float dt = 1f / SampleRate;
        return dt / (rc + dt);
    }

    public static int Samples(float seconds) => Mathf.Max(1, Mathf.CeilToInt(seconds * SampleRate));

    /// <summary>XR 컨트롤러 진동(손이 정해지지 않으면 아무것도 안 함)</summary>
    public static void Haptic(UnityEngine.XR.XRNode node, float amplitude, float seconds)
    {
        if (amplitude <= 0f)
            return;
        UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
            device.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), seconds);
    }

    public static float Rand(float min, float max) => UnityEngine.Random.Range(min, max);
    public static Vector3 RandomCone(Vector3 axis, float angleDegrees)
    {
        axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.up;
        Quaternion toAxis = Quaternion.FromToRotation(Vector3.forward, axis);
        float a = UnityEngine.Random.Range(0f, angleDegrees) * Mathf.Deg2Rad;
        float b = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
        Vector3 local = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(a));
        return toAxis * local;
    }

}
