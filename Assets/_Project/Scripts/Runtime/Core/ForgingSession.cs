using System;

public enum ForgeTarget { None, Tongs, Ore, Anvil, Quench, Grind, Complete }
public enum ForgeStep { SelectTongs, PickOre, ToForge, ToAnvil, Strike, ToQuench, Quenching, ToGrind, Grinding, Ground, Done }

/// <summary>재련 가공의 진행 상태(씬과 무관한 순수 로직): 단계 순서, 목표·누적 타격, 열량(불에 닿은 동안 가열·선형 냉각), 재가열 분기.
/// 1차 모루 단조(길이 가공 타수 + 형태 다듬기 타수, 마지막 타격에서 칼날 완성) → 2차 화로 재가열·기름 담금질(내구도 +1)
/// → 3차 연마대에서 끝까지 민 스트로크(pickStrokes회면 회수 가능, polishSteps회까지 광택 단계 상승) → 진열대에 놓아 완료(담금질 뒤 바로 놓아도 완료).
/// 컨트롤러가 동작 시작(TryBegin)·끝(Finish)·망치가 닿은 순간(RegisterHit)·시간 경과(Tick)를 알려 준다.</summary>
public sealed class ForgingSession
{
    readonly float _coolSeconds, _minHeat, _heatSeconds, _finalSeconds;
    readonly int _pickStrokes, _polishSteps;
    bool _cooling;
    float _finalFrom, _finalTime;   // 기름 속 냉각: 시작 열량, 지난 시간
    ForgeTarget _pending;

    public ForgeStep Step { get; private set; }
    /// <summary>길이 가공 목표 타수, 그 뒤 형태 다듬기 목표 타수(작업 시작 때 한 번씩 뽑음). 합 = 1차 전체 타수.</summary>
    public int LengthHits { get; }
    public int ShapeHits { get; }
    public int TargetHits => LengthHits + ShapeHits;
    public int Hits { get; private set; }
    /// <summary>0 = 원래 색, 1 = 새빨갛게 달아오름.</summary>
    public float Heat { get; private set; }
    /// <summary>담금질로 오른 내구도 단계(담금질을 마칠 때 한 번 +1).</summary>
    public int Durability { get; private set; }
    /// <summary>집게·망치가 움직이는 중(새 입력은 버림).</summary>
    public bool Busy { get; private set; }
    public bool OreOnAnvil { get; private set; }
    /// <summary>마지막 타격까지 끝나 칼날 형태가 됨.</summary>
    public bool IsShaped => Hits >= TargetHits;
    /// <summary>담금질(또는 연마)까지 마친 칼날을 진열대에 내려놓아 완료할 수 있음.</summary>
    public bool CanComplete => !Busy && (Step == ForgeStep.ToGrind || Step == ForgeStep.Ground);
    /// <summary>진열대에 놓아 이 흐름이 끝남.</summary>
    public bool IsDone => Step == ForgeStep.Done;
    /// <summary>형태 진행도: 0~1 = 길이 가공(1에서 최종 길이), 1~2 = 형태 다듬기(2에서 최종 형태). 보너스가 경계를 넘으면 남은 타수가 다음 구간에 들어간다.</summary>
    public float Form => FormAt(Hits);
    public float FormAt(float hits) => hits <= LengthHits ? hits / LengthHits : Math.Min(2f, 1f + (hits - LengthHits) / ShapeHits);
    /// <summary>기름 속 냉각 진행도(0~1, 담금질을 마친 뒤엔 1 유지).</summary>
    public float QuenchProgress => _finalTime / _finalSeconds;
    /// <summary>끝까지 민 연마 스트로크 수(polishSteps에서 멈춤).</summary>
    public int Strokes { get; private set; }
    /// <summary>광택 단계(0~1 = 스트로크 수 / polishSteps).</summary>
    public float Polish => (float)Strokes / _polishSteps;
    /// <summary>칼날이 연마대 위에 있어 연마할 수 있음(연마 중이거나 회수 가능해진 뒤).</summary>
    public bool OnGrinder { get; private set; }
    /// <summary>기름 속에서 다 식음(꺼내면 2차 작업 끝).</summary>
    public bool IsQuenched => Step == ForgeStep.Quenching && _finalTime >= _finalSeconds;
    /// <summary>한 번 달군 뒤 열량이 하한까지 식음 → 화로로 다시 달궈야 함(형태 완성 뒤에는 없음).</summary>
    public bool NeedsReheat => _cooling && !IsShaped && Heat <= _minHeat;

    public ForgingSession(int minLengthHits, int maxLengthHits, int minShapeHits, int maxShapeHits, float coolSeconds, float minHeat, float heatSeconds, float finalCoolSeconds,
        Random rng, int pickStrokes = 3, int polishSteps = 5)
    {
        if (minLengthHits < 1 || maxLengthHits < minLengthHits) throw new ArgumentOutOfRangeException(nameof(maxLengthHits), "길이 타격 범위는 1 <= 최소 <= 최대");
        if (minShapeHits < 1 || maxShapeHits < minShapeHits) throw new ArgumentOutOfRangeException(nameof(maxShapeHits), "형태 타격 범위는 1 <= 최소 <= 최대");
        LengthHits = rng.Next(minLengthHits, maxLengthHits + 1);   // 양 끝 포함, 작업 시작 때 한 번만
        ShapeHits = rng.Next(minShapeHits, maxShapeHits + 1);
        _polishSteps = Math.Max(1, polishSteps);
        _pickStrokes = Math.Max(1, Math.Min(_polishSteps, pickStrokes));
        _coolSeconds = Math.Max(0.01f, coolSeconds);
        _heatSeconds = Math.Max(0.01f, heatSeconds);
        _finalSeconds = Math.Max(0.01f, finalCoolSeconds);
        _minHeat = minHeat;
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
                case ForgeStep.Strike: return ForgeTarget.Ore;
                case ForgeStep.ToQuench: return ForgeTarget.Quench;
                case ForgeStep.ToGrind: return ForgeTarget.Grind;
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
            case ForgeTarget.Quench: Durability++; Step = ForgeStep.ToGrind; break;   // 꺼냄 → 연마대로
            case ForgeTarget.Grind: OreOnAnvil = false; OnGrinder = true; Step = Strokes >= _pickStrokes ? ForgeStep.Ground : ForgeStep.Grinding; break;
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
        if (Step == ForgeStep.Strike) Step = ForgeStep.ToAnvil;
    }

    /// <summary>망치가 원석에 닿은 순간. 타격 동작 하나에 한 번만 집계되고(count = 줄일 남은 타격 수, 목표를 넘지 않음), 목표에 닿으면 칼날 완성 → 재가열(열 유지)로.</summary>
    public bool RegisterHit(int count = 1)
    {
        if (_pending != ForgeTarget.Ore || Step != ForgeStep.Strike) return false;
        _pending = ForgeTarget.None;
        Hits = Math.Min(TargetHits, Hits + count);
        if (!IsShaped) return true;
        Step = ForgeStep.ToForge;   // 1차 끝 → 모루에서 다시 집어 화로로
        _cooling = false;
        return true;
    }

    /// <summary>연마대 위에서 끝까지 민 스트로크 한 번. 광택 단계가 오르고(polishSteps까지), pickStrokes회부터 회수할 수 있다. 받았으면 true.</summary>
    public bool RegisterStroke()
    {
        if (!OnGrinder || Busy || Strokes >= _polishSteps) return false;
        Strokes++;
        if (Strokes >= _pickStrokes) Step = ForgeStep.Ground;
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
    /// 형태 가공은 타격 하한(minHeat)을 넘으면 모루로, 완성 칼날은 끝까지 달궈지면 담금질로 넘어간다. 기름 속 냉각은 칼날 변형이 끝난 뒤에만 진행한다.</summary>
    public void Tick(float dt, bool inFire = false, bool shapeReady = true)
    {
        if (Step == ForgeStep.Quenching)
        {
            if (!shapeReady) return;
            _finalTime = Math.Min(_finalSeconds, _finalTime + dt);
            Heat = _finalFrom * (1f - _finalTime / _finalSeconds);
            return;
        }
        bool heating = inFire && (!IsShaped || Step == ForgeStep.ToForge || Step == ForgeStep.ToQuench);   // 담금질한 칼날은 더 달구지 않음
        if (heating)
        {
            Heat = Math.Min(1f, Heat + dt / _heatSeconds);
            _cooling = !IsShaped;
        }
        else if (_cooling) Heat = Math.Max(0f, Heat - dt / _coolSeconds);
        if (Busy || Step != ForgeStep.ToForge) return;
        if (!IsShaped) { if (Heat > _minHeat) Step = ForgeStep.ToAnvil; }
        else if (heating && Heat >= 1f) Step = ForgeStep.ToQuench;   // 완성 칼날은 화로에서 끝까지 다시 달궈야 담금질
    }
}
