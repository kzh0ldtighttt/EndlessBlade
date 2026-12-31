using System;
using UnityEngine;

/// <summary>담금질 준비 타격의 타이밍(순수 로직): 망치 한 쌍이 period마다 나타나 travel초에 가운데서 만나고, 그 앞뒤 window초 안에 치면 보너스. 한 쌍은 한 번 치면 맞든 빗나가든 사라지고, 다음 쌍은 늘 정해진 때에 나온다.
/// 시간은 Tick이 넘긴 만큼만 흘러 일시 정지 중에는 이동과 판정이 함께 멈춘다.</summary>
[Serializable]
public sealed class HammerTiming
{
    [Tooltip("망치 한 쌍이 나타나는 간격(초). 나타남 → 가운데 → 판정 끝보다 짧으면 그만큼 늘려 씀")]
    [SerializeField, Min(0.2f)] float period = 1.2f;
    [Tooltip("양 끝에서 가운데까지 가는 시간(초)")]
    [SerializeField, Min(0.1f)] float travel = 0.9f;
    [Tooltip("가운데 도착 시각의 앞뒤로 보너스를 받는 시간(초)")]
    [SerializeField, Min(0.01f)] float window = 0.12f;

    float _time = -1f;   // 지금 쌍이 나타난 뒤 지난 시간. 음수 = 꺼짐
    bool _used;

    public HammerTiming() { }

    public HammerTiming(float period, float travel, float window)
    {
        this.period = period;
        this.travel = travel;
        this.window = window;
    }

    /// <summary>준비 타격을 할 수 있어 막대가 떠 있음.</summary>
    public bool Running => _time >= 0f;
    /// <summary>지금 쌍이 보임(치거나 놓치면 다음 쌍까지 꺼짐).</summary>
    public bool Shown => Running && !_used && _time <= travel + window;
    /// <summary>0 = 양 끝, 1 = 가운데.</summary>
    public float Progress => Mathf.Clamp01(_time / travel);
    /// <summary>가는 시간에 견준 판정 폭의 반(막대에 그릴 가운데 구간).</summary>
    public float WindowShare => window / travel;

    /// <summary>active = 지금 준비 타격을 할 수 있음. 꺼지면 쌍과 판정을 비우고, 다시 켜지면 새 쌍부터.</summary>
    public void Tick(bool active, float dt)
    {
        if (!active) { Stop(); return; }
        if (!Running) { _time = 0f; return; }
        _time += dt;
        float cycle = Mathf.Max(period, travel + window);
        if (_time < cycle) return;
        _time %= cycle;
        _used = false;
    }

    public void Stop()
    {
        _time = -1f;
        _used = false;
    }

    /// <summary>유효한 타격을 입력함: 판정 구간이면 true. 어느 쪽이든 지금 쌍은 사라진다.</summary>
    public bool Strike()
    {
        bool hit = Shown && Mathf.Abs(_time - travel) <= window;
        _used = Running;
        return hit;
    }
}
