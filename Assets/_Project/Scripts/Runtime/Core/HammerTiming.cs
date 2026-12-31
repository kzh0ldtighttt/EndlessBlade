using System;
using UnityEngine;

/// <summary>담금질 준비 타격의 타이밍(순수 로직): 같은 방향을 보는 망치 한 쌍이 period마다 양 끝에서 나타나 travel초에 가운데서 똑같이 포개지고, 같은 빠르기로 서로를 지나간다. 화면에 마지막으로 그린 자세(Drawn)에서 두 그림이 겹쳐 있을 때 치면 보너스.
/// 한 쌍은 한 번 치면 맞든 빗나가든 끝나고(짧은 연출), 다음 쌍은 늘 정해진 때에 나온다. 시간은 Tick이 넘긴 만큼만 흘러 일시 정지 중에는 이동·판정·연출이 함께 멈춘다.</summary>
[Serializable]
public sealed class HammerTiming
{
    public enum Result { None, Hit, Miss }

    [Tooltip("망치 한 쌍이 나타나는 간격(초). 나타남 → 겹침 끝 → 사라짐보다 짧으면 그만큼 늘려 씀")]
    [SerializeField, Min(0.2f)] float period = 1.2f;
    [Tooltip("양 끝에서 가운데(완전히 포개짐)까지 가는 시간(초). 짧을수록 빨라 겹치는 시간도 줄어듦")]
    [SerializeField, Min(0.1f)] float travel = 0.9f;
    [Tooltip("포개짐·튕김 연출과, 치지 않은 쌍이 지나간 뒤 사라지는 시간(초)")]
    [SerializeField, Min(0.01f)] float fade = 0.18f;

    float _time = -1f;   // 지금 쌍이 나타난 뒤 지난 시간. 음수 = 꺼짐
    float _struckAt;
    float _drawn = -1f;  // 막대가 마지막으로 그린 때(화면에 보이는 자세). 음수 = 지금 쌍을 아직 그리지 않음
    bool _used;

    public HammerTiming() { }

    public HammerTiming(float period, float travel, float fade, float overlapShare)
    {
        this.period = period;
        this.travel = travel;
        this.fade = fade;
        OverlapShare = overlapShare;
    }

    /// <summary>그림의 보이는 폭의 절반 / 그림이 가운데까지 가는 거리. 막대가 실제 그림에서 재어 넣으므로 보이는 겹침과 판정이 같다.</summary>
    public float OverlapShare { get; set; } = 0.1f;
    float OverlapStart => travel * (1f - OverlapShare);
    float OverlapEnd => travel * (1f + OverlapShare);

    /// <summary>준비 타격을 할 수 있어 막대가 떠 있음.</summary>
    public bool Running => _time >= 0f;
    /// <summary>지금 쌍을 친 결과(다음 쌍이 나오면 None).</summary>
    public Result Outcome { get; private set; }
    /// <summary>결과 연출의 진행(0~1, 1 = 다 사라짐).</summary>
    public float OutcomeProgress => Mathf.Clamp01((_time - _struckAt) / fade);
    /// <summary>0 = 양 끝, 1 = 가운데에서 포개짐, 1 ± OverlapShare = 겹치기 시작·완전히 지나침. 친 뒤에는 친 순간에 멈춘다.</summary>
    public float Progress => (Outcome == Result.None ? _time : _struckAt) / travel;
    /// <summary>치지 않은 쌍의 진하기(다 지나친 뒤 흐려짐).</summary>
    public float Alpha => 1f - Mathf.Clamp01((_time - OverlapEnd) / fade);

    /// <summary>active = 지금 준비 타격을 할 수 있음. 꺼지면 쌍과 판정을 비우고, 다시 켜지면 새 쌍부터.</summary>
    public void Tick(bool active, float dt)
    {
        if (!active) { Stop(); return; }
        if (!Running) { _time = 0f; return; }
        _time += dt;
        float cycle = Mathf.Max(period, OverlapEnd + fade);
        if (_time < cycle) return;
        _time %= cycle;
        _drawn = -1f;
        _used = false;
        Outcome = Result.None;
    }

    /// <summary>막대가 지금 시간의 자세를 화면에 그림.</summary>
    public void Drawn() => _drawn = _time;

    public void Stop()
    {
        _time = _drawn = -1f;
        _used = false;
        Outcome = Result.None;
    }

    /// <summary>유효한 타격을 입력함: 화면에 보이는 두 그림이 겹쳐 있으면 true. 결과는 여기서 확정되고 연출도 바로 시작한다. 이미 지나친 쌍은 건드리지 않는다(그대로 사라짐).</summary>
    public bool Strike()
    {
        if (_drawn < 0f || _used || _drawn >= OverlapEnd) return false;
        bool hit = _drawn > OverlapStart;
        _used = true;
        _struckAt = _drawn;
        Outcome = hit ? Result.Hit : Result.Miss;
        return hit;
    }
}
