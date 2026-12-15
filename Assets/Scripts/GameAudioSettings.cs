using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 전체 음량(0~1)을 저장하고 게임 전체 소리에 적용합니다. 타이틀 메뉴의 설정 화면이 바꿉니다.
/// 게임 소리는 모두 실행할 때 만드는 AudioSource라, AudioListener.volume 하나로 한꺼번에 조절합니다.
/// 값은 PlayerPrefs에 저장되어 앱을 다시 켜도 유지됩니다(에디터에서는 Windows 레지스트리).
/// </summary>
public static class GameAudioSettings
{
    private const string MasterVolumeKey = "BURIED.MasterVolume";
    private const float DefaultVolume = 1f;

    /// <summary>현재 전체 음량입니다(0~1, 0.1 단위).</summary>
    public static float MasterVolume { get; private set; } = DefaultVolume;

    /// <summary>
    /// 연출용 페이드(0~1, 저장 안 함). 탈출할 때 0으로 내려 모든 소리를 끄고, 씬을 다시 불러오면 1로 돌아갑니다.
    /// 실제 음량 = 전체 음량 × 페이드.
    /// </summary>
    public static float SceneFade { get; private set; } = 1f;

    /// <summary>연출용 페이드를 바꿉니다(설정 음량은 그대로, 저장 안 함).</summary>
    public static void SetSceneFade(float value)
    {
        SceneFade = Mathf.Clamp01(value);
        AudioListener.volume = MasterVolume * SceneFade;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadSaved()
    {
        MasterVolume = Snap(PlayerPrefs.GetFloat(MasterVolumeKey, DefaultVolume));
        SceneFade = 1f;
        AudioListener.volume = MasterVolume;
        Debug.Log($"[소리] 저장된 전체 음량 {Mathf.RoundToInt(MasterVolume * 100f)}%를 적용합니다.");
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 탈출 뒤 타이틀로 돌아오면(씬 다시 불러오기) 소리를 다시 켭니다.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            SetSceneFade(1f);
    }

    /// <summary>전체 음량을 바꾸고 저장합니다. 0.1 단위로 맞춥니다.</summary>
    public static void SetMasterVolume(float value)
    {
        float snapped = Snap(value);
        if (Mathf.Approximately(snapped, MasterVolume))
            return;

        MasterVolume = snapped;
        AudioListener.volume = MasterVolume * SceneFade;
        PlayerPrefs.SetFloat(MasterVolumeKey, MasterVolume);
        PlayerPrefs.Save();
    }

    private static float Snap(float value)
    {
        return Mathf.Clamp01(Mathf.Round(value * 10f) / 10f);
    }
}
