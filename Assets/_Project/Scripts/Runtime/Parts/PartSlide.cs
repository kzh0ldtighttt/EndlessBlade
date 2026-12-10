using UnityEngine;

/// <summary>소켓 앞 일정 거리에서 축을 따라 끼워지는 진행도(순수 로직). Step은 남은 거리 비율(1→0)을 돌려준다.</summary>
public class PartSlide
{
    float _elapsed, _duration;

    public bool Active { get; private set; }

    public void Start(float duration)
    {
        _duration = duration; _elapsed = 0f; Active = true;
    }

    public float Step(float dt)
    {
        _elapsed += dt;
        float t = _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 1f;
        if (t >= 1f) Active = false;
        return (1f - t) * (1f - t);   // ease-out quad: 빠르게 들어가 끝에서 살짝 감속
    }

    public void Stop() => Active = false;
}
