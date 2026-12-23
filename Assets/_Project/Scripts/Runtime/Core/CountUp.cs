using System;

/// <summary>표시 숫자의 짧은 전환(씬과 무관한 순수 로직). 도중에 목표가 바뀌면 지금 보이는 값에서 이어 간다. 표시에만 쓰고 판정에는 쓰지 않는다.</summary>
public struct CountUp
{
    float _from, _value, _t;

    public int Target { get; private set; }
    public int Shown => (int)Math.Round(_value);
    public bool Done => _t >= 1f;

    public void Snap(int value)
    {
        Target = value;
        _from = _value = value;
        _t = 1f;
    }

    public void To(int value)
    {
        if (value == Target) return;
        Target = value;
        _from = _value;
        _t = 0f;
    }

    /// <summary>seconds 동안 처음엔 빠르게, 끝은 느리게.</summary>
    public void Tick(float dt, float seconds)
    {
        if (Done) return;
        _t = Math.Min(1f, _t + dt / Math.Max(1e-4f, seconds));
        float left = 1f - _t;
        _value = _t >= 1f ? Target : Target + (_from - Target) * left * left * left;
    }
}
