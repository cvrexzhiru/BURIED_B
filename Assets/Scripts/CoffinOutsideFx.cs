using UnityEngine;

/// <summary>
/// 관이 부서진 뒤 보이는 바깥(밤의 묘지 구덩이)을 보여 줍니다(step13 수정, 2026-12-16).
/// - 씬을 불러올 때 BuriedFx가 관에 붙입니다(씬 변경 없음).
/// - Resources/BuriedFx/P_CoffinOutside 프리팹(메뉴 BURIED > 개발 씬 > 관 밖 묘지 프리팹 만들기로 만듦)을
///   관 뚜껑 위치에 숨겨 두었다가, 관이 부서지는 순간 켜고 하늘을 밤하늘(M_NightSky)로 바꿉니다.
/// - 부서질 때 켜지는 빛(BreakableCoffin.BreakLight)은 눈부신 흰 빛 대신 약한 푸른 달빛으로 줄입니다.
/// - 부서진 뒤 탈출 엔딩까지(기본 3초) 산소가 바닥나 실패로 넘어가지 않게 산소 감소를 멈춥니다.
/// 모델: Kenney Graveyard Kit(CC0).
/// </summary>
[DisallowMultipleComponent]
public sealed class CoffinOutsideFx : MonoBehaviour
{
    public const string PrefabPath = "BuriedFx/P_CoffinOutside";
    public const string SkyPath = "BuriedFx/M_NightSky";

    [Tooltip("부서질 때 켜지는 빛을 달빛처럼 바꿀 색")]
    [SerializeField] private Color moonlightColor = new Color(0.66f, 0.76f, 1f);
    [Tooltip("부서질 때 켜지는 빛의 최대 세기(원래 8, 흰 빛). 달빛이라 약하게")]
    [SerializeField, Range(0f, 8f)] private float moonlightIntensity = 1.6f;
    [Tooltip("관 밖이 보일 때 주변광(아주 어두운 푸른빛)")]
    [SerializeField] private Color nightAmbient = new Color(0.08f, 0.09f, 0.13f);
    [Tooltip("묘지 소품(Kenney, 밝은 만화 색)에 곱하는 밤 색. 달빛 아래 어두운 실루엣처럼 보이게 합니다.")]
    [SerializeField] private Color propNightTint = new Color(0.3f, 0.33f, 0.42f);

    private BreakableCoffin coffin;
    private GameObject outside;
    private bool shown;

    /// <summary>관 밖 프리팹을 불러왔는지</summary>
    public bool OutsideReady => outside != null;
    /// <summary>관 밖이 지금 보이는지</summary>
    public bool OutsideShown => shown && outside != null && outside.activeSelf;
    /// <summary>불러온 관 밖 오브젝트(자동 점검용)</summary>
    public GameObject Outside => outside;

    private void Start()
    {
        coffin = GetComponent<BreakableCoffin>();
        if (coffin == null)
            return;

        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[관 밖] Resources/BuriedFx/P_CoffinOutside 프리팹이 없습니다. 메뉴 BURIED > 개발 씬 > 관 밖 묘지 프리팹 만들기를 실행하세요. 지금은 빈 하늘만 보입니다.", this);
        }
        else
        {
            Transform area = coffin.CoffinInterior != null ? coffin.CoffinInterior.transform : transform;
            Vector3 up = coffin.UpDirection;
            Vector3 forward = Vector3.ProjectOnPlane(area.forward, up).normalized;
            outside = Instantiate(prefab, coffin.LidCenter, Quaternion.LookRotation(forward, up));
            outside.name = "CoffinOutside (실행 중)";
            TintProps();
            outside.SetActive(false);
        }

        coffin.Broken += OnBroken;
    }

    private void TintProps()
    {
        Transform props = outside.transform.Find("Graveyard");
        if (props == null)
            return;
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in props.GetComponentsInChildren<Renderer>(true))
        {
            Material m = r.sharedMaterial;
            r.GetPropertyBlock(block);
            if (m != null && m.HasProperty("_BaseColor"))
                block.SetColor("_BaseColor", m.GetColor("_BaseColor") * propNightTint);
            if (m != null && m.HasProperty("_Color"))
                block.SetColor("_Color", m.GetColor("_Color") * propNightTint);
            r.SetPropertyBlock(block);
        }
    }

    private void OnDestroy()
    {
        if (coffin != null)
            coffin.Broken -= OnBroken;
        if (outside != null)
            Destroy(outside);
    }

    private void OnBroken()
    {
        shown = true;
        if (outside != null)
            outside.SetActive(true);

        var sky = Resources.Load<Material>(SkyPath);
        if (sky != null)
            RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = nightAmbient;

        // 탈출 엔딩 전에 산소가 바닥나 실패로 넘어가지 않게 합니다.
        OxygenManager oxygen = FindAnyObjectByType<OxygenManager>();
        if (oxygen != null)
            oxygen.StopDepletion();

        Debug.Log($"[관 밖] 관이 부서져 밤의 묘지를 보여 줍니다({(outside != null ? "프리팹" : "프리팹 없음")}, 하늘 {(sky != null ? sky.name : "그대로")}), {coffin.EscapeDelay:F1}초 뒤 탈출 엔딩.", this);
    }

    private void LateUpdate()
    {
        if (!shown || coffin == null || coffin.BreakLight == null)
            return;

        // BreakableCoffin이 빛을 키우는 중에도 달빛 세기·색을 넘지 않게 합니다.
        Light light = coffin.BreakLight;
        light.color = moonlightColor;
        if (light.intensity > moonlightIntensity)
            light.intensity = moonlightIntensity;
    }
}
