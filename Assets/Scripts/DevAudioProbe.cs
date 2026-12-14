#if UNITY_EDITOR
using System.Collections;
using System.Text;
using UnityEngine;

/// <summary>
/// 에디터 전용 소리 출력 진단(자동 점검 4). Play 중 메뉴로 실행하면 0.6초 동안 "삐" 소리를 내고,
/// Unity 믹서에서 실제로 소리가 나가고 있는지(AudioListener 출력 크기)를 재서 원인을 Editor.log에 남깁니다.
/// - 믹서 출력이 있는데 사람이 못 들으면: Game 뷰 음소거, Windows 출력 장치(헤드셋 등), 볼륨 믹서 쪽 문제
/// - 믹서 출력이 0이면: AudioListener 없음·꺼짐·일시정지, 설정 음량 0 등 Unity 안의 문제
/// 끝나면 스스로 지워집니다.
/// </summary>
public sealed class DevAudioProbe : MonoBehaviour
{
    private const string Tag = "[자동 점검]";

    public static void Run()
    {
        var go = new GameObject("DevAudioProbe");
        go.AddComponent<DevAudioProbe>();
    }

    private IEnumerator Start()
    {
        var report = new StringBuilder();
        report.AppendLine($"{Tag} 소리 출력 진단 시작 (프레임 {Time.frameCount})");

        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int active = 0;
        foreach (AudioListener l in listeners)
        {
            bool on = l.enabled && l.gameObject.activeInHierarchy;
            if (on)
                active++;
            report.AppendLine($"{Tag} 참고 — AudioListener: {l.gameObject.name} (켜짐={on})");
        }

        AudioConfiguration config = AudioSettings.GetConfiguration();
        bool editorMute = UnityEditor.EditorUtility.audioMasterMute;
        report.AppendLine($"{Tag} 참고 — 켜진 AudioListener {active}개, 설정 음량(AudioListener.volume)={AudioListener.volume:F2}, " +
                          $"일시정지={AudioListener.pause}, Game 뷰 음소거={editorMute}, 출력 {config.sampleRate}Hz·{config.speakerMode}, " +
                          $"장치 스피커 모드={AudioSettings.driverCapabilities}");

        var source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.volume = 0.6f;
        source.clip = MakeBeep();
        source.Play();

        float peak = 0f;
        var samples = new float[256];
        float end = Time.realtimeSinceStartup + 0.6f;
        while (Time.realtimeSinceStartup < end)
        {
            yield return null;
            AudioListener.GetOutputData(samples, 0);
            float sum = 0f;
            foreach (float v in samples)
                sum += v * v;
            peak = Mathf.Max(peak, Mathf.Sqrt(sum / samples.Length));
        }

        string verdict;
        if (active == 0)
            verdict = "켜진 AudioListener가 없어 Unity가 소리를 내보내지 못합니다(카메라의 AudioListener 확인).";
        else if (editorMute)
            verdict = "Game 뷰의 음소거(Mute Audio)가 켜져 있습니다. Game 뷰 위쪽 스피커 아이콘을 끄세요.";
        else if (AudioListener.volume <= 0.001f || AudioListener.pause)
            verdict = "설정 음량이 0이거나 소리가 일시정지 상태입니다(타이틀 메뉴 > 설정 > 음량).";
        else if (peak > 0.001f)
            verdict = "Unity 안에서는 소리가 정상으로 나가고 있습니다. 못 들었다면 Windows 출력 장치(헤드셋·Oculus 가상 오디오 등), Windows 볼륨 믹서의 Unity 음량, Unity를 켠 뒤 바꾼 출력 장치(Unity 재시작 필요)를 확인하세요.";
        else
            verdict = "AudioListener는 있는데 믹서 출력이 0입니다. Project Settings > Audio(Disable Unity Audio), 오디오 장치 오류를 확인하세요.";

        bool ok = active == 1 && !editorMute && peak > 0.001f;
        report.AppendLine($"{Tag} {(ok ? "통과" : "실패")} — Unity 믹서 출력(삐 소리 재생 중 최대 크기 {peak:F4})");
        report.AppendLine($"{Tag} 참고 — 판정: {verdict}");
        report.AppendLine($"{Tag} 결과: 소리 출력 진단 {(ok ? "통과" : "확인 필요")}");
        if (ok)
            Debug.Log(report.ToString());
        else
            Debug.LogWarning(report.ToString());

        Destroy(gameObject);
    }

    private static AudioClip MakeBeep()
    {
        const int rate = 44100;
        int n = rate * 6 / 10;
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((0.6f - t) / 0.05f);
            data[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 660f * t) * env;
        }

        AudioClip clip = AudioClip.Create("DevAudioProbe_Beep", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
#endif
