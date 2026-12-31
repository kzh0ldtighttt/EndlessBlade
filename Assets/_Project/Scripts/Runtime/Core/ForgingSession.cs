using System;

public enum ForgeTarget { None, Tongs, Ore, Anvil, Quench, Grind, Complete }
public enum ForgeStep { SelectTongs, PickOre, ToForge, ToAnvil, Strike, ToQuench, Quenching, ToGrind, Grinding, Ground, Done }

/// <summary>재련 가공의 진행 상태(씬과 무관한 순수 로직): 단계 순서, 목표·누적 타격, 열량(불에 닿은 동안 가열·선형 냉각), 재가열 분기.
/// 1차 모루 단조(길이 가공 타수 + 형태 다듬기 타수, 마지막 타격에서 칼날 완성) → 2차 담금질 회차(화로에서 끝까지 재가열 → 모루 추가 타격 temperHits타(타이밍 보너스는 더 크게 셈) = 담금질 준비 완료
/// → 기름 담금질, 내구도 +1, 최대 maxQuenches회. 준비 완료 뒤 식으면 재가열만 하면 됨)
/// → 3차 연마대에서 집게로 문 채 숫돌에 대 연마율(0~1, 연마 지도가 계산)을 올림(100%면 연마 완료, 중간에 떠났다 이어 갈 수 있음) → 진열대에 놓아 완료.
/// 연마를 마치기 전에 진열대에 놓으면 그냥 놓일 뿐이라 다시 집어 이어 간다.
/// 컨트롤러가 동작 시작(TryBegin)·끝(Finish)·망치가 닿은 순간(RegisterHit)·시간 경과(Tick)를 알려 준다.</summary>
public sealed class ForgingSession
{
    readonly float _coolSeconds, _minHeat, _heatSeconds, _finalSeconds;
    readonly int _temperHits, _maxQuenches;
    int _grindFrom = 1;   // 이만큼 담금질해야 연마할 수 있음(수리 의뢰는 맡은 횟수를 다 해야 함: 연마를 시작하면 다시 달굴 수 없음)
    bool _repair;   // 손님 검: 진열대에 놓아도 완료되지 않음(납품 창구에서 돌려줄 때까지 이어 감)
    bool _cooling;
    float _finalFrom, _finalTime;   // 기름 속 냉각: 시작 열량, 지난 시간
    ForgeTarget _pending;

    public ForgeStep Step { get; private set; }
    /// <summary>길이 가공 목표 타수, 그 뒤 형태 다듬기 목표 타수(작업 시작 때 한 번씩 뽑음). 합 = 1차 전체 타수.</summary>
    public int LengthHits { get; }
    public int ShapeHits { get; }
    public int TargetHits => LengthHits + ShapeHits;
    /// <summary>누적 유효 타수(일반 1, 보너스는 소수일 수 있음). 목표를 넘지 않는다.</summary>
    public float Hits { get; private set; }
    /// <summary>0 = 원래 색, 1 = 새빨갛게 달아오름.</summary>
    public float Heat { get; private set; }
    /// <summary>남은 작업 가능 온도: 다 달구면 1, 재가열해야 하는 하한(성형·담금질 준비 공통, NeedsReheat와 같은 값)에서 0.</summary>
    public float WorkableHeat => Math.Max(0f, (Heat - _minHeat) / (1f - _minHeat));
    /// <summary>담금질로 오른 내구도 단계 = 마친 담금질 횟수(담금질을 마칠 때 한 번 +1, 최대 maxQuenches).</summary>
    public int Durability { get; private set; }
    /// <summary>이번 담금질 회차의 모루 추가 타격 수(0~temperHits, 보너스는 소수일 수 있음). 담금질하면 0으로.</summary>
    public float TemperHits { get; private set; }
    /// <summary>회차마다 채울 추가 타격 수(0 = 달구면 바로 담금질)와 담금질 최대 횟수.</summary>
    public int TemperGoal => _temperHits;
    public int MaxQuenches => _maxQuenches;
    /// <summary>추가 타격을 다 채워 담금질할 수 있음(식으면 재가열만 하면 됨).</summary>
    public bool QuenchReady => TemperHits >= _temperHits;
    /// <summary>지금 모루에서 담금질 준비 타격을 할 수 있음(망치가 움직이는 동안 포함).</summary>
    public bool CanTemper => IsShaped && OreOnAnvil && Step == ForgeStep.Strike && !QuenchReady && !NeedsReheat;
    /// <summary>지금 하는 작업의 진행도(0~1): 모루에서는 성형이나 담금질 준비 타격(막 마쳤으면 1), 기름 속에서는 냉각. 하는 작업이 없으면 음수.</summary>
    public float WorkProgress
    {
        get
        {
            if (Step == ForgeStep.Quenching) return QuenchProgressThisDip;
            if (!OreOnAnvil) return -1f;
            if (StageDone) return 1f;
            return Step != ForgeStep.Strike ? -1f : !IsShaped ? Hits / TargetHits : _temperHits > 0 ? TemperHits / _temperHits : 1f;
        }
    }
    /// <summary>형태 완성 뒤 담금질 회차 진행 중(재가열을 마치고 모루 추가 타격 ~ 담금질 전).</summary>
    public bool Tempering => IsShaped && (Step == ForgeStep.ToAnvil || Step == ForgeStep.Strike || Step == ForgeStep.ToQuench);
    /// <summary>아직 한 번도 달구거나 두드리지 않은 원석(처음 자리로 되돌려 놓을 수 있음).</summary>
    public bool Pristine => Hits == 0 && Heat <= 0f && Step <= ForgeStep.ToForge;
    /// <summary>집게·망치가 움직이는 중(새 입력은 버림).</summary>
    public bool Busy { get; private set; }
    public bool OreOnAnvil { get; private set; }
    /// <summary>지금 작업대에서 할 일을 방금 마침(칼날 형태 완성·담금질 준비 마지막 타격·연마 100%). 재료를 들면 꺼진다. 테스트 단축키로는 켜지지 않는다.</summary>
    public bool StageDone { get; private set; }
    /// <summary>마지막 타격까지 끝나 칼날 형태가 됨.</summary>
    public bool IsShaped => Hits >= TargetHits;
    /// <summary>연마까지 마친 칼날을 진열대에 내려놓아 완료할 수 있음(손님 검은 아님).</summary>
    public bool CanComplete => !_repair && !Busy && !OnGrinder && Step == ForgeStep.Ground;
    /// <summary>진열대에 놓아 이 흐름이 끝남.</summary>
    public bool IsDone => Step == ForgeStep.Done;
    /// <summary>조립대에 올릴 수 있음: 담금질을 한 번 이상 마쳤고(연마율과 무관) 다른 동작·연마대 위가 아님. 연마 완료(CanComplete)와 별개이고 연마율은 바꾸지 않는다.</summary>
    public bool CanAssemble => !Busy && !OnGrinder && Durability > 0 && Step >= ForgeStep.ToGrind && Heat <= 0f;   // 다음 회차로 다시 달군 칼날은 식을 때까지 아님
    /// <summary>형태 진행도: 0~1 = 길이 가공(1에서 최종 길이), 1~2 = 형태 다듬기(2에서 최종 형태). 보너스가 경계를 넘으면 남은 타수가 다음 구간에 들어간다.</summary>
    public float Form => FormAt(Hits);
    public float FormAt(float hits) => hits <= LengthHits ? hits / LengthHits : Math.Min(2f, 1f + (hits - LengthHits) / ShapeHits);
    /// <summary>기름 속 냉각 진행도(0~1, 담금질을 마친 뒤엔 1 유지).</summary>
    public float QuenchProgress => Durability > 0 ? 1f : _finalTime / _finalSeconds;
    /// <summary>이번 담금질의 기름 속 냉각 진행도(0~1, 회차마다 처음부터).</summary>
    /// <summary>표면에 보일 담금질 단계: 마친 횟수 + 지금 기름 속 냉각 진행도(실제 담금질과 테스트 단축키가 같은 횟수면 같은 값).</summary>
    public float TemperLevel => Math.Min(_maxQuenches, Durability + (Step == ForgeStep.Quenching ? _finalTime / _finalSeconds : 0f));
    public float QuenchProgressThisDip => _finalTime / _finalSeconds;   // 한 번 담금질한 칼날은 다음 회차에도 담금질 표면 유지(기름 속 열색은 Heat가 맡음)
    /// <summary>전체 연마율(0~1). 줄지 않는다.</summary>
    public float Grind { get; private set; }
    /// <summary>칼날이 연마대 숫돌 위에 있어 연마할 수 있음.</summary>
    public bool OnGrinder { get; private set; }
    /// <summary>기름 속에서 다 식음(꺼내면 2차 작업 끝).</summary>
    public bool IsQuenched => Step == ForgeStep.Quenching && _finalTime >= _finalSeconds;
    /// <summary>한 번 달군 뒤 열량이 하한까지 식음 → 화로로 다시 달궈야 함(형태 가공 중과 담금질 회차 중).</summary>
    public bool NeedsReheat => _cooling && (!IsShaped || Tempering) && Heat <= _minHeat;

    public ForgingSession(int minLengthHits, int maxLengthHits, int minShapeHits, int maxShapeHits, float coolSeconds, float minHeat, float heatSeconds, float finalCoolSeconds,
        Random rng, int temperHits = 10, int maxQuenches = 3)
    {
        if (minLengthHits < 1 || maxLengthHits < minLengthHits) throw new ArgumentOutOfRangeException(nameof(maxLengthHits), "길이 타격 범위는 1 <= 최소 <= 최대");
        if (minShapeHits < 1 || maxShapeHits < minShapeHits) throw new ArgumentOutOfRangeException(nameof(maxShapeHits), "형태 타격 범위는 1 <= 최소 <= 최대");
        LengthHits = rng.Next(minLengthHits, maxLengthHits + 1);   // 양 끝 포함, 작업 시작 때 한 번만
        ShapeHits = rng.Next(minShapeHits, maxShapeHits + 1);
        _coolSeconds = Math.Max(0.01f, coolSeconds);
        _heatSeconds = Math.Max(0.01f, heatSeconds);
        _finalSeconds = Math.Max(0.01f, finalCoolSeconds);
        _minHeat = minHeat;
        _temperHits = Math.Max(0, temperHits);
        _maxQuenches = Math.Max(1, maxQuenches);
    }

    /// <summary>도구(집게)를 이미 다른 원석 때 들었음 → 이 원석은 도구 고르기를 건너뛴다.</summary>
    public void ToolsReady()
    {
        if (Step == ForgeStep.SelectTongs) Step = ForgeStep.PickOre;
    }

    /// <summary>불에 달궈야 다음으로 갈 수 있음(첫 가열·재가열·담금질 전 재가열). 가열은 행동이 아니라 불에 닿은 시간(Tick)으로 진행한다.</summary>
    public bool NeedsFire => Step == ForgeStep.ToForge || NeedsReheat;

    /// <summary>지금 받을 행동. 움직이는 중이거나 불에 달궈야 하면 None.</summary>
    public ForgeTarget Next
    {
        get
        {
            if (Busy || NeedsFire) return ForgeTarget.None;
            switch (Step)
            {
                case ForgeStep.SelectTongs: return ForgeTarget.Tongs;
                case ForgeStep.PickOre: return ForgeTarget.Ore;
                case ForgeStep.ToAnvil: return ForgeTarget.Anvil;
                case ForgeStep.Strike: return IsShaped && QuenchReady ? ForgeTarget.None : ForgeTarget.Ore;   // 준비 타격은 회차당 temperHits타까지
                case ForgeStep.ToQuench: return ForgeTarget.Quench;
                case ForgeStep.ToGrind: return Durability >= _grindFrom ? ForgeTarget.Grind : ForgeTarget.None;
                case ForgeStep.Grinding: return OnGrinder ? ForgeTarget.None : ForgeTarget.Grind;   // 떠났다가 다시 연마대로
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
            case ForgeTarget.Quench: Durability = Math.Min(_maxQuenches, Durability + 1); TemperHits = 0; _cooling = false; Step = ForgeStep.ToGrind; break;   // 꺼냄 → 연마대로(또는 다음 회차)
            case ForgeTarget.Grind: OreOnAnvil = false; OnGrinder = true; Step = Grind >= 1f ? ForgeStep.Ground : ForgeStep.Grinding; break;
            case ForgeTarget.Complete: OreOnAnvil = false; Step = ForgeStep.Done; break;
        }
        _pending = ForgeTarget.None;
    }

    /// <summary>동작 사이에 원석을 모루(연마대)에서 집어 감. 타격 수는 그대로이고 (형태 가공 중이면) 다시 모루에 올려야 한다.</summary>
    public void Lift()
    {
        if (Busy) return;
        OreOnAnvil = false;
        OnGrinder = false;
        StageDone = false;
        if (Step == ForgeStep.Strike) Step = ForgeStep.ToAnvil;
    }

    /// <summary>망치가 원석에 닿은 순간. 타격 동작 하나에 한 번만 집계되고(count = 줄일 남은 타격 수, 목표를 넘지 않음), 목표에 닿으면 칼날 완성 → 재가열로.
    /// 형태 완성 뒤(담금질 회차)는 준비 타수에 더하고, temperHits에 닿으면 담금질 준비 완료 → 기름통으로.</summary>
    public bool RegisterHit(float count = 1f)
    {
        if (_pending != ForgeTarget.Ore || Step != ForgeStep.Strike) return false;
        _pending = ForgeTarget.None;
        if (IsShaped)
        {
            TemperHits = Math.Min(_temperHits, TemperHits + count);
            if (QuenchReady) { Step = ForgeStep.ToQuench; StageDone = true; }
            return true;
        }
        Hits = Math.Min(TargetHits, Hits + count);
        if (!IsShaped) return true;
        Step = ForgeStep.ToForge;   // 1차 끝 → 모루에서 다시 집어 화로로
        StageDone = true;
        _cooling = true;
        TemperHits = 0;
        return true;
    }

    /// <summary>수리 의뢰로 맡은 완성 칼날에서 시작한다. quench = 담금질부터(최대 횟수까지), 아니면 바로 연마. grind = 맡을 때 연마율(0~1).</summary>
    public void BeginRepair(bool quench, float grind)
    {
        _repair = true;
        Hits = TargetHits;
        Durability = quench ? 0 : _maxQuenches;
        _grindFrom = _maxQuenches;
        _finalTime = quench ? 0f : _finalSeconds;
        Grind = grind;
        Step = quench ? ForgeStep.ToForge : ForgeStep.ToGrind;
    }

    /// <summary>테스트 단축키 1: 같은 광석의 처음 상태(가열·형태·담금질·연마 모두 0, 화로로 갈 차례).</summary>
    public void TestRestart() => TestReset(0);

    /// <summary>테스트 단축키 2: 1차 형태 가공을 마친 칼날(담금질·연마 0, 회차 재가열 차례).</summary>
    public void TestShaped() => TestReset(TargetHits);

    void TestReset(int hits)
    {
        if (Busy) return;
        Hits = hits;
        Heat = 0f; Durability = 0; TemperHits = 0; Grind = 0f; _finalTime = 0f;
        _cooling = StageDone = false;
        Step = ForgeStep.ToForge;
    }

    /// <summary>단조 표면 비교(에디터 메뉴): 지금 열량을 유지한다(불에 넣지 않으면 식지 않음).</summary>
    public void TestHoldHeat() => _cooling = false;

    /// <summary>테스트 단축키 3: 완성 칼날의 담금질 횟수 +1(최대 뒤엔 0으로 순환). 식은 담금질 표면으로 바로 보인다.</summary>
    public void TestQuench()
    {
        if (Busy || !IsShaped) return;
        Durability = (Durability + 1) % (_maxQuenches + 1);
        Heat = 0f; TemperHits = 0; _cooling = false;
        _finalTime = Durability > 0 ? _finalSeconds : 0f;
        Step = Durability > 0 ? GrindStep : ForgeStep.ToForge;
    }

    /// <summary>테스트 단축키 4: 완성 칼날의 전체 연마율을 level(0~1)로 둔다.</summary>
    public void TestGrind(float level)
    {
        if (Busy || !IsShaped) return;
        Grind = Math.Max(0f, Math.Min(1f, level));
        if (Durability > 0) Step = GrindStep;
    }

    ForgeStep GrindStep => Grind >= 1f ? ForgeStep.Ground : OnGrinder ? ForgeStep.Grinding : ForgeStep.ToGrind;

    /// <summary>연마대 위에서 계산한 전체 연마율(0~1). 줄지 않고, 1이면 연마 완료(Ground). 받았으면 true.</summary>
    public bool SetGrind(float progress)
    {
        if (!OnGrinder || Busy || Step != ForgeStep.Grinding) return false;
        Grind = Math.Max(Grind, Math.Min(1f, progress));
        if (Grind >= 1f) { Step = ForgeStep.Ground; StageDone = true; }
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
    /// 형태 가공은 타격 하한(minHeat)을 넘으면 모루로, 완성 칼날은 끝까지 달궈지면 담금질로 넘어간다. 기름 속 냉각은 칼날 변형이 끝난 뒤에만 진행한다.
    /// fireHeat = 불의 세기(1 = heatSeconds 그대로, 0 = 꺼진 불: 닿아 있어도 달궈지지 않고 식음).</summary>
    public void Tick(float dt, bool inFire = false, bool shapeReady = true, float fireHeat = 1f)
    {
        if (Step == ForgeStep.Quenching)
        {
            if (!shapeReady) return;
            _finalTime = Math.Min(_finalSeconds, _finalTime + dt);
            Heat = _finalFrom * (1f - _finalTime / _finalSeconds);
            return;
        }
        bool nextCycle = Step == ForgeStep.ToGrind && Durability < _maxQuenches;   // 담금질 뒤 연마 전이면 다음 회차를 위해 다시 달굴 수 있음
        bool heating = inFire && fireHeat > 0f && (!IsShaped || Step == ForgeStep.ToForge || Tempering || nextCycle);   // 연마를 시작한 칼날은 더 달구지 않음
        if (heating)
        {
            Heat = Math.Min(1f, Heat + dt * fireHeat / _heatSeconds);
            _cooling = true;
        }
        else if (_cooling) Heat = Math.Max(0f, Heat - dt / _coolSeconds);
        if (Busy) return;
        if (Step == ForgeStep.ToForge && !IsShaped) { if (Heat > _minHeat) Step = ForgeStep.ToAnvil; }
        else if ((Step == ForgeStep.ToForge || nextCycle) && heating && Heat >= 1f) { Step = QuenchReady ? ForgeStep.ToQuench : ForgeStep.ToAnvil; _cooling = true; }   // 완성 칼날은 끝까지 달궈야 회차 시작(모루 추가 타격)
    }
}
