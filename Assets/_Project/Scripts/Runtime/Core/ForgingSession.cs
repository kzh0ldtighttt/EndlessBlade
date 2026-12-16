using System;

public enum ForgeTarget { None, Tongs, Ore, Forge, Anvil, Quench, Complete }
public enum ForgeStep { SelectTongs, PickOre, ToForge, Heating, ToAnvil, Strike, ToQuench, Quenching, NextCycle, Done }

/// <summary>재련 가공의 진행 상태(씬과 무관한 순수 로직): 단계 순서, 목표·누적 타격, 열량(가열·선형 냉각), 재가열 분기,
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

    /// <summary>지금 받을 행동. 움직이는 중·가열 중이면 None, 형태 완성 뒤엔 담금질(통)만.</summary>
    public ForgeTarget Next
    {
        get
        {
            if (Busy || Step == ForgeStep.Heating) return ForgeTarget.None;
            if (Step == ForgeStep.ToQuench) return ForgeTarget.Quench;
            if (Step == ForgeStep.NextCycle) return Cycles >= _maxCycles ? ForgeTarget.Complete : ForgeTarget.Forge;
            if (IsShaped && Step == ForgeStep.ToAnvil) return ForgeTarget.Anvil;
            if (IsShaped && Step == ForgeStep.Strike) return CycleHits < _cycleHits ? ForgeTarget.Ore : ForgeTarget.None;
            if (IsShaped) return ForgeTarget.None;
            if (NeedsReheat) return ForgeTarget.Forge;
            switch (Step)
            {
                case ForgeStep.SelectTongs: return ForgeTarget.Tongs;
                case ForgeStep.PickOre: return ForgeTarget.Ore;
                case ForgeStep.ToForge: return ForgeTarget.Forge;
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

    /// <summary>시작한 동작(또는 가열 후 꺼내기)이 끝남 → 다음 단계로.</summary>
    public void Finish()
    {
        if (!Busy || (_pending == ForgeTarget.Quench && !IsQuenched)) return;   // 기름 속에서 다 식기 전엔 끝나지 않음
        Busy = false;
        switch (_pending)
        {
            case ForgeTarget.Tongs: Step = ForgeStep.PickOre; break;
            case ForgeTarget.Ore when Step == ForgeStep.PickOre: Step = ForgeStep.ToForge; break;
            case ForgeTarget.Forge: OreOnAnvil = false; _cooling = false; Step = ForgeStep.Heating; break;
            case ForgeTarget.Anvil: OreOnAnvil = true; Step = ForgeStep.Strike; break;
            case ForgeTarget.Quench: _revealed = true; Step = ForgeStep.ToAnvil; break;   // 꺼냄 → 모루로 돌아가 침
            case ForgeTarget.Ore when IsShaped && CycleHits >= _cycleHits: CycleHits = 0; Cycles++; Step = ForgeStep.NextCycle; break;
            case ForgeTarget.Complete: OreOnAnvil = false; Step = ForgeStep.Done; break;
        }
        _pending = ForgeTarget.None;
    }

    /// <summary>동작 사이에 원석을 모루·화로에서 집어 감. 타격 수·사이클은 그대로이고 다시 모루에 올리거나(가열 중이었으면 화로에) 넣어야 한다.</summary>
    public void Lift()
    {
        if (Busy) return;
        OreOnAnvil = false;
        if (Step == ForgeStep.Strike) Step = ForgeStep.ToAnvil;
        else if (Step == ForgeStep.Heating)
        {
            Step = IsShaped ? ForgeStep.NextCycle : ForgeStep.ToForge;
            _cooling = !IsShaped;
        }
    }

    /// <summary>망치가 원석에 닿은 순간. 타격 동작 하나에 한 번만 집계되고, 목표에 닿으면 담금질 대기(열 유지)로.</summary>
    public bool RegisterHit()
    {
        if (_pending != ForgeTarget.Ore || Step != ForgeStep.Strike) return false;
        if (IsShaped)   // 후속 가공 타격(형태는 그대로)
        {
            if (_struck) return false;
            _struck = true;
            CycleHits++;
            return true;   // _pending은 동작이 끝날 때(Finish) 사이클 집계에 씀
        }
        _pending = ForgeTarget.None;
        Hits++;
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

    /// <summary>시간 경과. 가열 중엔 열을 올리고, 다 달궈진 틱에 true(꺼내는 동안 Busy, 끝나면 Finish).
    /// 그 뒤로는 선형으로 식는다. 기름 속 냉각은 칼날 변형이 끝난 뒤에만 진행한다.</summary>
    public bool Tick(float dt, bool shapeReady = true)
    {
        if (Step == ForgeStep.Heating)
        {
            Heat = Math.Min(1f, Heat + dt / _heatSeconds);
            if (Heat < 1f) return false;
            Step = IsShaped ? ForgeStep.ToQuench : ForgeStep.ToAnvil;
            _cooling = !IsShaped;   // 형태 가공 중엔 꺼내는 순간부터 냉각, 후속 가공은 담금질 전까지 열 유지
            Busy = true;
            _pending = ForgeTarget.None;
            return true;
        }
        if (Step == ForgeStep.Quenching)
        {
            if (!shapeReady) return false;
            _finalTime = Math.Min(_finalSeconds, _finalTime + dt);
            Heat = _finalFrom * (1f - _finalTime / _finalSeconds);
            return false;
        }
        if (!_cooling) return false;
        Heat = Math.Max(0f, Heat - dt / _coolSeconds);
        return false;
    }
}
