using System;

public enum ForgeTarget { None, Tongs, Ore, Anvil, Quench, Complete }
public enum ForgeStep { SelectTongs, PickOre, ToForge, ToAnvil, Strike, ToQuench, Quenching, NextCycle, Done }

/// <summary>재련 가공의 진행 상태(씬과 무관한 순수 로직): 단계 순서, 목표·누적 타격, 열량(불에 닿은 동안 가열·선형 냉각), 재가열 분기,
/// 형태 완성 뒤 후속 가공 사이클(화로 가열 → 기름 담금질 → 모루에서 cycleHits타)을 반복: minCycles회부터 완료 선택, maxCycles회면 완료만.
/// 사이클은 모루 복귀 후 마지막 타격 동작이 끝날 때 한 번 집계한다.
/// 컨트롤러가 동작 시작(TryBegin)·끝(Finish)·망치가 닿은 순간(RegisterHit)·시간 경과(Tick)를 알려 준다.</summary>
public sealed class ForgingSession
{
    readonly float _coolSeconds, _minHeat, _heatSeconds, _finalSeconds;
    readonly int _cycleHits, _minCycles, _maxCycles;
    bool _cooling, _revealed, _struck;   // _struck: 지금 후속 가공 타격 동작이 이미 집계됨   // _revealed: 첫 담금질을 마쳐 원석 외형이 칼날로 다 바뀜
    float _finalFrom, _finalTime;   // 기름 속 냉각: 시작 열량, 지난 시간
    ForgeTarget _pending;

    public ForgeStep Step { get; private set; }
    public int TargetHits { get; }
    public int Hits { get; private set; }
    /// <summary>0 = 원래 색, 1 = 새빨갛게 달아오름.</summary>
    public float Heat { get; private set; }
    /// <summary>집게·망치가 움직이는 중(새 입력은 버림).</summary>
    public bool Busy { get; private set; }
    public bool OreOnAnvil { get; private set; }
    /// <summary>마지막 타격까지 끝나 칼날 형태가 됨(담금질 대기·담금질 중 포함).</summary>
    public bool IsShaped => Hits >= TargetHits;
    /// <summary>끝낸 후속 가공 사이클 수, 지금 사이클에서 친 횟수.</summary>
    public int Cycles { get; private set; }
    public int CycleHits { get; private set; }
    public int MaxCycles => _maxCycles;
    /// <summary>사이클 사이에서 작업대로 완료할 수 있음(minCycles회 이상).</summary>
    public bool CanComplete => !Busy && Step == ForgeStep.NextCycle && Cycles >= _minCycles;
    /// <summary>후속 가공까지 마치고 작업대에 내려놓아 완료.</summary>
    public bool IsDone => Step == ForgeStep.Done;
    public float Progress => (float)Hits / TargetHits;
    /// <summary>기름 속 냉각 진행(0 = 담그기 전, 1 = 다 식음·완료). 원석 → 칼날 외형 전환에 쓴다.</summary>
    public float FinalCoolProgress => _revealed || Step == ForgeStep.Done ? 1f : Step == ForgeStep.Quenching ? Math.Min(1f, _finalTime / _finalSeconds) : 0f;
    /// <summary>기름 속에서 다 식음(꺼내면 완료).</summary>
    public bool IsQuenched => Step == ForgeStep.Quenching && _finalTime >= _finalSeconds;
    /// <summary>한 번 달군 뒤 열량이 하한까지 식음 → 화로로 다시 달궈야 함(형태 완성 뒤에는 없음).</summary>
    public bool NeedsReheat => _cooling && !IsShaped && Heat <= _minHeat;

    public ForgingSession(int minHits, int maxHits, float coolSeconds, float minHeat, float heatSeconds, float finalCoolSeconds, Random rng,
        int cycleHits = 3, int minCycles = 3, int maxCycles = 5)
    {
        if (cycleHits < 1 || minCycles < 1 || maxCycles < minCycles) throw new ArgumentOutOfRangeException(nameof(maxCycles), "사이클은 1 <= 최소 <= 최대");
        _cycleHits = cycleHits;
        _minCycles = minCycles;
        _maxCycles = maxCycles;
        if (minHits < 1 || maxHits < minHits) throw new ArgumentOutOfRangeException(nameof(maxHits), "타격 범위는 1 <= 최소 <= 최대");
        TargetHits = rng.Next(minHits, maxHits + 1);   // 양 끝 포함, 작업 시작 때 한 번만
        _coolSeconds = Math.Max(0.01f, coolSeconds);
        _heatSeconds = Math.Max(0.01f, heatSeconds);
        _finalSeconds = Math.Max(0.01f, finalCoolSeconds);
        _minHeat = minHeat;
    }

    /// <summary>불에 달궈야 다음으로 갈 수 있음(첫 가열·재가열·후속 사이클). 가열은 행동이 아니라 불에 닿은 시간(Tick)으로 진행한다.</summary>
    public bool NeedsFire => Step == ForgeStep.ToForge || NeedsReheat || (Step == ForgeStep.NextCycle && Cycles < _maxCycles);

    /// <summary>지금 받을 행동. 움직이는 중이거나 불에 달궈야 하면 None.</summary>
    public ForgeTarget Next
    {
        get
        {
            if (Busy || NeedsFire) return ForgeTarget.None;
            if (Step == ForgeStep.ToQuench) return ForgeTarget.Quench;
            if (Step == ForgeStep.NextCycle) return ForgeTarget.Complete;
            if (IsShaped && Step == ForgeStep.ToAnvil) return ForgeTarget.Anvil;
            if (IsShaped && Step == ForgeStep.Strike) return CycleHits < _cycleHits ? ForgeTarget.Ore : ForgeTarget.None;
            if (IsShaped) return ForgeTarget.None;
            switch (Step)
            {
                case ForgeStep.SelectTongs: return ForgeTarget.Tongs;
                case ForgeStep.PickOre: return ForgeTarget.Ore;
                case ForgeStep.ToAnvil: return ForgeTarget.Anvil;
                case ForgeStep.Strike: return ForgeTarget.Ore;
                default: return ForgeTarget.None;
            }
        }
    }

    /// <summary>target이 지금 받을 행동이면 시작(Busy)하고 true.</summary>
    public bool TryBegin(ForgeTarget target)
    {
        if (target == ForgeTarget.None || (target != Next && !(target == ForgeTarget.Complete && CanComplete))) return false;
        Busy = true;
        _pending = target;
        _struck = false;
        return true;
    }

    /// <summary>시작한 동작이 끝남 → 다음 단계로.</summary>
    public void Finish()
    {
        if (!Busy || (_pending == ForgeTarget.Quench && !IsQuenched)) return;   // 기름 속에서 다 식기 전엔 끝나지 않음
        Busy = false;
        switch (_pending)
        {
            case ForgeTarget.Tongs: Step = ForgeStep.PickOre; break;
            case ForgeTarget.Ore when Step == ForgeStep.PickOre: Step = ForgeStep.ToForge; break;
            case ForgeTarget.Anvil: OreOnAnvil = true; Step = ForgeStep.Strike; break;
            case ForgeTarget.Quench: _revealed = true; Step = ForgeStep.ToAnvil; break;   // 꺼냄 → 모루로 돌아가 침
            case ForgeTarget.Ore when IsShaped && CycleHits >= _cycleHits: CycleHits = 0; Cycles++; Step = ForgeStep.NextCycle; break;
            case ForgeTarget.Complete: OreOnAnvil = false; Step = ForgeStep.Done; break;
        }
        _pending = ForgeTarget.None;
    }

    /// <summary>동작 사이에 원석을 모루에서 집어 감. 타격 수·사이클은 그대로이고 다시 모루에 올려야 한다.</summary>
    public void Lift()
    {
        if (Busy) return;
        OreOnAnvil = false;
        if (Step == ForgeStep.Strike) Step = ForgeStep.ToAnvil;
    }

    /// <summary>망치가 원석에 닿은 순간. 타격 동작 하나에 한 번만 집계되고(count = 줄일 남은 타격 수, 목표를 넘지 않음), 목표에 닿으면 담금질 대기(열 유지)로.</summary>
    public bool RegisterHit(int count = 1)
    {
        if (_pending != ForgeTarget.Ore || Step != ForgeStep.Strike) return false;
        if (IsShaped)   // 후속 가공 타격(형태는 그대로)
        {
            if (_struck) return false;
            _struck = true;
            CycleHits = Math.Min(_cycleHits, CycleHits + count);
            return true;   // _pending은 동작이 끝날 때(Finish) 사이클 집계에 씀
        }
        _pending = ForgeTarget.None;
        Hits = Math.Min(TargetHits, Hits + count);
        if (!IsShaped) return true;
        Step = ForgeStep.NextCycle;   // 형태 완성 → 첫 후속 가공 사이클(가열부터)
        _cooling = false;
        return true;
    }

    /// <summary>담금질 동작 중 칼끝이 기름 수면에 닿은 순간. 이때부터 기름 속에서 식는다.</summary>
    public void BeginQuench()
    {
        if (_pending != ForgeTarget.Quench || Step != ForgeStep.ToQuench) return;
        Step = ForgeStep.Quenching;
        _finalFrom = Heat;
        _finalTime = 0f;
    }

    /// <summary>시간 경과. 불에 닿아 있으면(inFire) 열이 오르고, 빼면 바로 멈춰 형태 가공 중엔 선형으로 식는다(형태 완성 뒤에는 담금질까지 유지).
    /// 형태 가공은 타격 하한(minHeat)을 넘으면 모루로, 후속 가공은 끝까지 달궈지면 담금질로 넘어간다. 기름 속 냉각은 칼날 변형이 끝난 뒤에만 진행한다.</summary>
    public void Tick(float dt, bool inFire = false, bool shapeReady = true)
    {
        if (Step == ForgeStep.Quenching)
        {
            if (!shapeReady) return;
            _finalTime = Math.Min(_finalSeconds, _finalTime + dt);
            Heat = _finalFrom * (1f - _finalTime / _finalSeconds);
            return;
        }
        bool heating = inFire && !IsDone && Next != ForgeTarget.Complete;   // 완료만 남은 칼날은 더 달구지 않음
        if (heating)
        {
            Heat = Math.Min(1f, Heat + dt / _heatSeconds);
            _cooling = !IsShaped;
        }
        else if (_cooling) Heat = Math.Max(0f, Heat - dt / _coolSeconds);
        if (Busy) return;
        if (!IsShaped) { if (Step == ForgeStep.ToForge && Heat > _minHeat) Step = ForgeStep.ToAnvil; }
        else if (heating && Heat >= 1f && (Step == ForgeStep.NextCycle || Step == ForgeStep.ToAnvil)) Step = ForgeStep.ToQuench;
    }
}
