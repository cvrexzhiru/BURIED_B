#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// 에디터 전용: 자동 점검 "0. 전체 한 판"처럼 씬을 다시 불러와도 이어지는 긴 점검을 돌리는 빈 오브젝트(DontDestroyOnLoad).
/// 점검이 끝나면 스스로 사라집니다. 빌드에는 들어가지 않습니다.
/// </summary>
public sealed class DevRunHost : MonoBehaviour
{
    public static DevRunHost Create(string name)
    {
        var go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        DontDestroyOnLoad(go);
        return go.AddComponent<DevRunHost>();
    }
}
#endif
