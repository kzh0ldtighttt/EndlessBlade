using System;
using UnityEngine;

/// <summary>담금질 준비 타격의 타이밍(순수 로직): 망치 한 쌍이 period마다 나타나 travel초에 가운데서 타격면이 닿고, 같은 빠르기로 서로를 지나는 동안(그림이 겹친 동안) 치면 보너스.
/// 한 쌍은 한 번 치면 맞든 빗나가든 끝나고(짧은 연출), 다음 쌍은 늘 정해진 때에 나온다. 시간은 Tick이 넘긴 만큼만 흘러 일시 정지 중에는 이동·판정·연출이 함께 멈춘다.</summary>
[Serializable]
public sealed class HammerTiming
{
    public enum Result { None, Hit, Miss }

    [Tooltip("망치 한 쌍이 나타나는 간격(초). 나타남 → 겹침 끝 → 사라짐보다 짧으면 그만큼 늘려 씀")]
    [SerializeField, Min(0.2f)] float period = 1.2f;
    [Tooltip("양 끝에서 가운데(타격면이 닿음)까지 가는 시간(초). 짧을수록 빨라 겹치는 시간도 줄어듦")]
    [SerializeField, Min(0.1f)] float travel = 0.9f;
    [Tooltip("부딪침·튕김 연출과, 치지 않은 쌍이 지나간 뒤 사라지는 시간(초)")]
    [SerializeField, Min(0.01f)] float fade = 0.18f;

    float _time = -1f;   // 지금 쌍이 나타난 뒤 지난 시간. 음수 = 꺼짐
    float _struckAt;
    bool _used, _touched;   // _touched = 이번 프레임 사이에 한순간이라도 겹쳤음

    public HammerTiming() { }

    public HammerTiming(float period, float travel, float fade, float overlapShare)
    {
        this.period = period;
        this.travel = travel;
        this.fade = fade;
        OverlapShare = overlapShare;
    }

    /// <summary>그림의 보이는 폭 / 타격면이 가운데까지 가는 거리. 막대가 실제 그림에서 재어 넣으므로 보이는 겹침과 판정이 같다.</summary>
    public float OverlapShare { get; set; } = 0.1f;
    float OverlapEnd => travel * (1f + OverlapShare);

    /// <summary>준비 타격을 할 수 있어 막대가 떠 있음.</summary>
    public bool Running => _time >= 0f;
    /// <summary>지금 쌍을 친 결과(다음 쌍이 나오면 None).</summary>
    public Result Outcome { get; private set; }
    /// <summary>결과 연출의 진행(0~1, 1 = 다 사라짐).</summary>
    public float OutcomeProgress => Mathf.Clamp01((_time - _struckAt) / fade);
    /// <summary>0 = 양 끝, 1 = 가운데에서 닿음, 1 + OverlapShare = 완전히 지나침. 친 뒤에는 친 순간에 멈춘다.</summary>
    public float Progress => (Outcome == Result.None ? _time : _struckAt) / travel;
    /// <summary>치지 않은 쌍의 진하기(다 지나친 뒤 흐려짐).</summary>
    public float Alpha => 1f - Mathf.Clamp01((_time - OverlapEnd) / fade);

    /// <summary>active = 지금 준비 타격을 할 수 있음. 꺼지면 쌍과 판정을 비우고, 다시 켜지면 새 쌍부터.</summary>
    public void Tick(bool active, float dt)
    {
        if (!active) { Stop(); return; }
        if (!Running) { _time = 0f; return; }
        float from = _time;
        _time += dt;
        _touched = !_used && from < OverlapEnd && _time > travel;   // 프레임 사이에 겹쳤다 지나가도 놓치지 않음
        float cycle = Mathf.Max(period, OverlapEnd + fade);
        if (_time < cycle) return;
        _time %= cycle;
        _used = false;
        Outcome = Result.None;
    }

    public void Stop()
    {
        _time = -1f;
        _used = _touched = false;
        Outcome = Result.None;
    }

    /// <summary>유효한 타격을 입력함: 두 그림이 겹쳐 있으면 true. 이미 지나친 쌍은 건드리지 않는다(그대로 사라짐).</summary>
    public bool Strike()
    {
        bool hit = _touched;
        if (!Running || _used || (!hit && _time >= OverlapEnd)) return false;
        _used = true;
        _touched = false;
        _struckAt = _time;
        Outcome = hit ? Result.Hit : Result.Miss;
        return hit;
    }
}
