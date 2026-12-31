using System.Collections;
using UnityEngine;

/// <summary>재련 씬 1인칭 원석 가열·타격 흐름. 입력은 받지 않고, 모루 작업 모드의 클릭(Tap)과 WorkMode의 동작 요청을 단계에 맞게 진행한다.
/// 모루에서 칠 수 있을 때는 어디를 눌러도 한 번 친다(소재를 눌렀으면 그 표면 점, 아니면 소재 가운데). 가열은 든 재료가 불에 닿은 동안 저절로 된다.
/// 진행 상태·열량·타격 수·완료 판정은 ForgingSession(순수 로직), 손·도구 움직임은 ForgingMotions가 맡는다.</summary>
public class ForgingController : MonoBehaviour
{
    [Header("장면")]
    [SerializeField] Camera view;
    [SerializeField] ForgingMotions motions;
    [Tooltip("작업대의 광석들(광석마다 진행 상태를 따로 가짐)")]
    [SerializeField] OreSet ores;
    [SerializeField] StrikeFeedback feedback;
    [SerializeField] FireZone fire;
    [Tooltip("화로의 연료(바닥나면 가열이 멈추고, 적을수록 느리게 달궈짐)")]
    [SerializeField] ForgeFuel fuel;
    [SerializeField] ArmReach reach;
    [Tooltip("다음 타격 위치 표시(칼끝 → 몸통). 제때 누르면 보너스 타격")]
    [SerializeField] StrikeGuide guide;
    [Tooltip("모루 상판 클릭 판정")]
    [SerializeField] Collider anvilTouch;
    [Tooltip("작업 지점마다 설 자리(위치 + 바라볼 방향)")]
    [SerializeField] Transform anvilStand;
    [SerializeField] Transform barrelStand;
    [Tooltip("3차 작업 연마대(담금질까지 마친 칼날을 올림). 비우면 없음")]
    [SerializeField] WorkStation grind;
    [Tooltip("플레이할 때 숨길 오브젝트(에디터에서 값 조정용으로 놓아 둔 검 등)")]
    [SerializeField] GameObject[] hideInPlay;

    [Header("타격")]
    [Tooltip("1차 길이 가공 목표 타수 범위(양 끝 포함, 작업 시작 때 한 번 뽑음, 화면에는 안 보임). 끝나면 최종 길이")]
    [SerializeField, Min(1)] int minLengthHits = 30;
    [SerializeField, Min(1)] int maxLengthHits = 50;
    [Tooltip("이어지는 형태 다듬기 목표 타수 범위(길이 고정, 폭·두께·칼끝 윤곽). 끝나면 칼날 완성")]
    [SerializeField, Min(1)] int minShapeHits = 10;
    [SerializeField, Min(1)] int maxShapeHits = 20;
    [Tooltip("보너스 타격 한 번이 일반 타격 몇 번만큼 나아가는지(소수 가능)")]
    [SerializeField, Min(1f)] float bonusHits = 2.5f;
    [Tooltip("성형 보너스가 N번 이어지면 보너스 진행량 × (1 + N × 이 값)")]
    [SerializeField, Min(0f)] float comboStep = 0.2f;
    [Tooltip("담금질 회차마다 재가열 뒤 모루에서 더 칠 타수(일반 타격만 했을 때). 채우면 담금질 준비 완료. 손님 검은 의뢰에 적힌 타수를 씀")]
    [SerializeField, Min(1)] int temperHits = 15;
    [Tooltip("담금질 준비 타격의 타이밍 보너스(망치가 겹칠 때 치면 bonusHits만큼 나아감)")]
    [SerializeField] HammerTiming timing = new HammerTiming();
    [Tooltip("담금질 최대 횟수(1회부터 연마 가능)")]
    [SerializeField, Min(1)] int maxQuenches = 3;

    [Header("열")]
    [Tooltip("새빨간 상태에서 원래 색까지 식는 시간(초, 선형)")]
    [SerializeField, Min(0.1f)] float coolSeconds = 30f;
    [Tooltip("타격 가능 열량 하한(0~1). 이 이하로 식으면 재가열해야 함")]
    [SerializeField, Range(0f, 1f)] float minHeat = 0.25f;
    [Tooltip("불에 닿은 채 새빨갛게 달궈지는 시간(초)")]
    [SerializeField, Min(0.1f)] float heatSeconds = 3f;
    [Tooltip("담금질: 칼날이 기름 속에서 다 식는 시간(초)")]
    [SerializeField, Min(0.1f)] float finalCoolSeconds = 3f;

    readonly RaycastHit[] _hits = new RaycastHit[16];
    ForgingSession[] _sessions;
    bool _toolsTaken;   // 집게를 한 번 들었음(다음 광석은 도구 고르기 생략)
    ForgingSession _session => _sessions[ores.Index];
    OreView ore => ores.Current;
    Vector3 _strikeLocal, _strikePoint;
    bool _bonus;   // 지금 타격이 보너스인지(누른 순간 정함)
    int _timedFrame = -1;
    /// <summary>작업 모드로 쓰는 작업 지점. 자유 이동이면 null.</summary>
    public Transform Station { get; set; }
    public bool Busy => _session.Busy;
    public ForgeStep Step => _session.Step;
    public bool IsHot => _session.Heat > 0f;
    public bool IsDone => _session.IsDone;
    public bool OreOnAnvil => _session.OreOnAnvil;
    /// <summary>지금 작업대의 작업을 방금 마쳐 재료를 들고 나갈 차례.</summary>
    public bool StageDone => _session.StageDone;
    /// <summary>담금질로 오른 내구도 단계.</summary>
    public int Durability => _session.Durability;
    /// <summary>칼날이 연마대 위에 있어 스트로크를 받음.</summary>
    public bool OnGrinder => _session.OnGrinder;
    /// <summary>전체 연마율(0~1).</summary>
    public float Grind => _session.Grind;
    /// <summary>연마대에서 계산한 전체 연마율을 넘긴다(100%면 연마 완료).</summary>
    public bool SetGrind(float progress) => _session.SetGrind(progress);
    /// <summary>지금 광석의 가공 상태(테스트 단축키용).</summary>
    public ForgingSession Session => _session;
    /// <summary>담금질 준비 타격의 타이밍(막대가 읽음).</summary>
    public HammerTiming Timing => timing;
    /// <summary>작업 중인 재료의 진행도(0~1). 작업 중이 아니면 음수.</summary>
    public float WorkProgress => Station == anvilStand || _session.Step == ForgeStep.Quenching ? _session.WorkProgress : -1f;
    /// <summary>집게에 물렸거나 작업 중인 모루에 놓인 재료가 뜨거움.</summary>
    public bool HotWork => IsHot && (motions.Tongs.Holding || (Station == anvilStand && _session.OreOnAnvil));
    /// <summary>그 재료에 남은 작업 가능 온도(1 = 다 달굼, 0 = 재가열해야 함).</summary>
    public float WorkHeat => HotWork ? _session.WorkableHeat : 0f;
    /// <summary>성형 보너스 위치를 이어서 맞힌 횟수(일반 타격, 성형 끝, 모루를 떠남, 재료 교체 때 0).</summary>
    public int Combo { get; private set; }
    /// <summary>실제 타격으로 1차 형태 가공을 마친 순간(테스트 단축키로는 안 남).</summary>
    public event System.Action Shaped;
    /// <summary>담금질 준비의 마지막 타격이 닿은 순간(회차마다 한 번, 식어서 다시 달굴 때는 안 남).</summary>
    public event System.Action QuenchPrepared;
    /// <summary>진열대에 놓아 가공이 최종 완료된 순간.</summary>
    public event System.Action Completed;
    public int MaxQuenches => maxQuenches;
    /// <summary>마지막 타격까지 끝나 칼날 형태가 됨(모루에서 망치가 더 필요 없음).</summary>
    public bool IsShaped => _session.IsShaped;
    /// <summary>집게로 문 재료가 화로 불 영역에 들어가 있음(이번 프레임).</summary>
    public bool InFire { get; private set; }
    /// <summary>모루에서 망치가 필요함(형태 가공 중이거나 담금질 회차 추가 타격이 남음).</summary>
    public bool NeedsHammer => Unforged(_session);
    /// <summary>other에 모루에서 두드릴 일이 남음.</summary>
    public bool NeedsHammerOf(OreView other) => Unforged(SessionOf(other));
    static bool Unforged(ForgingSession s) => !s.IsShaped || (s.Tempering && !s.QuenchReady);
    /// <summary>담금질 회차 중(재가열 뒤 모루 추가 타격 ~ 담금질 전).</summary>
    public bool Tempering => _session.Tempering;
    /// <summary>지금 광석을 아직 한 번도 치지 않음(도안을 바꿀 수 있음).</summary>
    public bool Unstruck => _session.Hits == 0;
    public bool CanAssemble => _session.CanAssemble;

    readonly System.Random _rng = new System.Random();
    ForgingSession NewSession() => NewSession(temperHits, maxQuenches);
    ForgingSession NewSession(int hits, int quenches) => new ForgingSession(minLengthHits, maxLengthHits, minShapeHits, maxShapeHits, coolSeconds, minHeat, heatSeconds, finalCoolSeconds, _rng, hits, quenches);

    /// <summary>i번 칸의 손님 검을 job대로 손볼 상태로 둔다.</summary>
    public void BeginRepair(int i, in RepairJob job)
    {
        _sessions[i] = NewSession(job.hits, Mathf.Max(1, job.quenches));
        _sessions[i].BeginRepair(job.quenches > 0, job.startGrind / 100f);
    }

    /// <summary>지금 재료가 팔리거나 돌려줘 없어졌으면 놓여 있는 다른 재료로.</summary>
    public void SelectNext()
    {
        for (int i = 0; i < ores.Count; i++) if (!ores.IsSold(i) && Select(ores[i])) return;
    }

    /// <summary>i번 광석의 진행을 처음(원석)으로(판매 뒤 새로 구매).</summary>
    public void Renew(int i)
    {
        _sessions[i] = NewSession();
        if (_toolsTaken) _sessions[i].ToolsReady();
    }
    /// <summary>other 광석의 가공 상태(의뢰 HUD의 현재치).</summary>
    public ForgingSession SessionOf(OreView other) => _sessions[ores.IndexOf(other)];
    /// <summary>other 광석이 뜨거움(맨손으로 못 집음).</summary>
    public bool IsHotOre(OreView other) => _sessions[ores.IndexOf(other)].Heat > 0f;
    /// <summary>other 광석의 작업이 끝남(진열대 완성 칼날).</summary>
    public bool IsDoneOre(OreView other) => _sessions[ores.IndexOf(other)].IsDone;

    /// <summary>other 광석으로 바꿔 다룬다(지금 광석과 other가 모두 진열대나 바닥에 놓였을 때만). 같은 광석이면 true.</summary>
    public bool Select(OreView other)
    {
        if (other == ore) return true;
        if (!ores.Select(other)) return false;
        timing.Stop();
        Combo = 0;
        if (_toolsTaken) _session.ToolsReady();
        return true;
    }

    void OnValidate()
    {
        maxLengthHits = Mathf.Max(minLengthHits, maxLengthHits);
        maxShapeHits = Mathf.Max(minShapeHits, maxShapeHits);
    }

    void Awake()
    {
        foreach (var go in hideInPlay) if (go) go.SetActive(false);
        _sessions = new ForgingSession[ores.Count];
        for (int i = 0; i < _sessions.Length; i++) _sessions[i] = NewSession();
        motions.Barrel.Cooling = () => _session.QuenchProgressThisDip;   // 담금질 연기·기포 세기(이번 담금질의 냉각 진행도)
    }

    void Update()
    {
        bool inFire = InFire = motions.Tongs.Holding && fire.Touches(ore);
        for (int i = 0; i < _sessions.Length; i++)   // 내려놓은 광석도 각자 식는다
        {
            var s = _sessions[i];
            s.Tick(Time.deltaTime, i == ores.Index && inFire, ores[i].IsFinished, fuel.State.HeatRate);
            ores[i].SetSurface(s.Heat, s.TemperLevel);
        }
        TickTiming();
        if (Station != anvilStand || _session.IsShaped) Combo = 0;
        if (guide)
        {
            if (Station && _session.Next == ForgeTarget.Ore && _session.OreOnAnvil && !_session.IsShaped)   // 담금질 회차 추가 타격엔 보너스 위치 없음
                guide.Show(_session.FormAt(_session.Hits + 0.5f));
            else guide.Hide();
        }
    }

    /// <summary>프레임마다 한 번. 입력(DesktopControls)이 이 Update보다 먼저 와도 이번 프레임까지의 겹침으로 판정하도록 Strike에서도 부른다.</summary>
    void TickTiming()
    {
        if (_timedFrame == Time.frameCount) return;
        _timedFrame = Time.frameCount;
        timing.Tick(Station == anvilStand && _session.CanTemper, Time.deltaTime);
    }

    /// <summary>화면 점을 지나는 눈에서 쏜 광선(바짝 붙으면 near 평면이 판정 상자 안이라 못 맞히므로 조준(AimSelector)처럼 눈에서 쏨).</summary>
    public Ray RayAt(Vector2 screen)
    {
        var ray = view.ScreenPointToRay(screen);
        ray.origin = view.transform.position;
        return ray;
    }

    /// <summary>모루 작업 모드에서 월드 광선으로 누른다: 칠 수 있으면 한 번 치고, 아니면 누른 대상(모루·모루 위 재료)의 다음 일을 한다.</summary>
    public void Tap(Ray ray)
    {
        if (Busy || Station != anvilStand || !reach.ToAnvil) return;
        if (CanStrike) { Strike(ray); return; }
        var action = Pick(ray);
        if (action != ForgeTarget.None && _session.TryBegin(action)) StartCoroutine(Run(action));
    }

    bool CanStrike => _session.Next == ForgeTarget.Ore && !(_session.IsShaped && _session.QuenchReady) && _session.OreOnAnvil;

    void Strike(Ray ray)
    {
        if (!ore.DesignReady) return;   // 고른 도안의 준비 전에는 시작하지 않음(보너스 위치·타수도 그대로)
        TickTiming();
        bool onOre = ore.TryHit(ray, out _strikeLocal);
        if (!onOre) _strikeLocal = ore.transform.InverseTransformPoint(ore.TopCenter);
        _bonus = _session.IsShaped ? timing.Strike() : onOre && guide && guide.ClaimBonus(ore.transform.TransformPoint(_strikeLocal));   // 형태 완성 뒤에는 위치 대신 타이밍
        if (_session.TryBegin(ForgeTarget.Ore)) StartCoroutine(Run(ForgeTarget.Ore));
    }

    /// <summary>누른 위치에서 가장 가까운 대상: 모루 위 재료나 모루.</summary>
    ForgeTarget Pick(Ray ray)
    {
        var result = ForgeTarget.None;
        float best = float.MaxValue;
        int n = Physics.RaycastNonAlloc(ray, _hits, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i].collider;
            bool onOre = c == ore.Touch && _session.OreOnAnvil;
            if ((!onOre && c != anvilTouch) || _hits[i].distance >= best) continue;
            best = _hits[i].distance;
            result = onOre ? ForgeTarget.Ore : ForgeTarget.Anvil;
        }
        return result;
    }

    IEnumerator Run(ForgeTarget action)
    {
        switch (action)
        {
            case ForgeTarget.Ore:
                _strikePoint = ore.SurfacePoint(_strikeLocal);
                yield return motions.Hammer.Strike(_strikePoint, OnContact);
                break;
            case ForgeTarget.Anvil:
                yield return motions.OntoAnvil();
                feedback.SetDown();
                yield return motions.ReadyHammer();
                break;
            case ForgeTarget.Quench: yield return motions.Quench(_session.BeginQuench, () => _session.IsQuenched); break;
        }
        _session.Finish();
    }

    /// <summary>자유 이동에서 왼손으로 집게를 든다(처음이면 도구 선택 단계도 끝냄).</summary>
    public IEnumerator TakeTongs()
    {
        bool first = _session.TryBegin(ForgeTarget.Tongs);
        yield return motions.TakeTongs();
        if (first) _session.Finish();
        _toolsTaken = true;
    }

    /// <summary>놓인 자리(작업대·모루)에서 원석을 집게로 물어 든다.</summary>
    public IEnumerator LiftOre()
    {
        bool first = _session.Step == ForgeStep.PickOre && _session.TryBegin(ForgeTarget.Ore);
        yield return motions.Grip(true);
        bool anvil = _session.OreOnAnvil;
        OreLifted();
        if (anvil) yield return motions.LiftFromAnvil();
        else yield return motions.Raise();
        if (first) _session.Finish();
    }

    /// <summary>모루에 둔 작업을 이어서 잡는다(누르고 망치 대기).</summary>
    public IEnumerator Resume()
    {
        if (!_session.OreOnAnvil) { yield return LiftOre(); yield break; }
        yield return motions.Grip(false);
        if (motions.TipLeft) yield return motions.OntoAnvil();   // 반대쪽 넓은 면에서 다시 잡으면 칼끝이 오른쪽으로 오게 돌려 놓음
        yield return motions.ReadyHammer();
    }

    /// <summary>지금 모루에 올려 두드릴 수 있음(다 달궜고 모루 차례).</summary>
    public bool CanAnvil => CanAnvilOf(ore);
    public bool CanAnvilOf(OreView other) => SessionOf(other).Next == ForgeTarget.Anvil;

    /// <summary>집게로 든 재료를 모루에 올리고 망치를 대기시킨다. 그새 식어 올릴 차례가 아니면 아무 일도 없다.</summary>
    public IEnumerator PutOnAnvil()
    {
        if (_session.TryBegin(ForgeTarget.Anvil)) yield return Run(ForgeTarget.Anvil);
    }

    /// <summary>재료가 진열대에 놓였음. 연마까지 마친 칼날이면 완료가 된다.</summary>
    public void CompleteOnBench()
    {
        if (!_session.TryBegin(ForgeTarget.Complete)) return;
        _session.Finish();
        if (_session.IsDone) Completed?.Invoke();
    }

    /// <summary>담금질까지 마친(연마가 남은) 칼날을 연마대에 올릴 수 있음.</summary>
    public bool CanGrind => _session.Next == ForgeTarget.Grind;

    /// <summary>집게로 든 칼날을 숫돌 위로 옮긴다(place = 집게 동작). 3차 작업으로 넘어간다.</summary>
    public IEnumerator PutOnGrind(IEnumerator place)
    {
        if (!_session.TryBegin(ForgeTarget.Grind)) yield break;
        yield return place;
        _session.Finish();
    }

    /// <summary>지금 담금질할 차례(다 달군 칼날).</summary>
    public bool CanQuench => _session.Next == ForgeTarget.Quench;

    /// <summary>집게로 문 칼날을 담가 식히고 꺼낸다(집게에 문 채). 담금질할 차례가 아니면 아무 일도 없다.</summary>
    public IEnumerator Quench()
    {
        if (_session.TryBegin(ForgeTarget.Quench)) yield return Run(ForgeTarget.Quench);
    }

    /// <summary>원석이 모루를 떠남(손이나 집게로 집음).</summary>
    public void OreLifted() => _session.Lift();

    void OnContact(float strength)
    {
        bool tempering = _session.IsShaped;
        float hits = _bonus ? bonusHits : 1f;
        int combo = _bonus && !tempering ? Combo + 1 : 0;
        if (!_session.RegisterHit(hits * (1f + combo * comboStep))) return;
        Combo = combo;
        feedback.Play(ores.Index, _strikePoint, strength, _bonus, ore.Shake);
        if (!tempering) ore.MorphTo(_session.Form, _session.Hits / _session.TargetHits, hits);   // 표면 혼합 = 보너스 포함 누적 타수 / 목표, 담금질 회차 타격은 길이·형태 그대로. 콤보가 커져도 변형 시간은 보너스 한 번만큼(다음 표시가 늦지 않게)
        if (!tempering && _session.IsShaped) Shaped?.Invoke();
        if (tempering && _session.QuenchReady) QuenchPrepared?.Invoke();   // 준비가 끝나면 ToQuench라 더 칠 수 없음
    }

    /// <summary>작업 모드에 들어갈 때 바라볼 점.</summary>
    public Vector3 LookTarget(Transform stand)
    {
        if (stand == anvilStand) return motions.AnvilPosition;
        if (stand == barrelStand) return motions.Barrel.Surface;
        if (grind && stand == grind.Stand) return motions.GrindPosition;
        return ore.transform.position;
    }
}
