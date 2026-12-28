using UnityEngine;

/// <summary>월드 시간과 소리를 멈춘 사유를 센다(일시 정지, 감상). 마지막 사유가 풀릴 때만 되돌려, 겹쳐도 한쪽이 다른 쪽의 정지를 풀거나 멈춘 채 남기지 않는다.</summary>
public static class WorldHold
{
    static int _count;
    static float _scale = 1f;

    public static void Hold()
    {
        if (_count++ > 0) return;
        _scale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    public static void Release()
    {
        if (_count == 0 || --_count > 0) return;
        Time.timeScale = _scale;
        AudioListener.pause = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => _count = 0;   // 도메인을 다시 읽지 않는 플레이 설정에서도 처음부터
}
