using UnityEngine;

/// <summary>씬 전환 진행 여부. 전환을 시작한 순간(효과음·밀려나기 포함)부터 다음 씬이 다 밝아질 때까지 Active.
/// 일시 정지 중에는 새 전환을 시작하지 않고(TryBegin), 전환 중에는 GamePause가 정지에 들어가지 않는다.</summary>
public static class SceneTransition
{
    public static bool Active { get; private set; }

    /// <summary>일시 정지 중이거나 이미 전환 중이면 false(시작하지 말 것).</summary>
    public static bool TryBegin()
    {
        if (Active || GamePause.IsPaused) return false;
        Active = true;
        return true;
    }

    /// <summary>ScreenFader가 다음 씬을 다 밝히거나 중간에 사라질 때 부른다.</summary>
    public static void End() => Active = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Active = false;   // 도메인 리로드 없이 플레이에 들어가도 이전 값이 남지 않게
}
