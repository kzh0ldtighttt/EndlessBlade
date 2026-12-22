using System.Collections;
using UnityEngine;

/// <summary>재련 씬 1인칭 원석 가열·타격 흐름. 짧은 탭은 카메라 레이캐스트로 대상(작업대 집게·망치, 원석, 모루, 기름통)을 판별해
/// 손이 닿으면 행동하고 닿지 않으면 그 작업 지점으로 걸어가기만 한다. 드래그는 시점을 돌린다(걷는 중에도). 가열은 든 재료가 불에 닿은 동안 저절로 된다.
/// 단계가 바뀌면 한 번 다음 대상을 바라보게 하고, 칠 수 있을 때는 어디를 탭해도 한 번 친다(소재를 탭했으면 그 표면 점, 아니면 소재 가운데).
/// 진행 상태·열량·타격 수·완료 판정은 ForgingSession(순수 로직), 손·도구 움직임은 ForgingMotions가 맡는다.
/// PC에서는 DesktopControls가 TouchInput을 끄고, WorkMode가 작업 모드에서 같은 탭 판정(Tap)을 부른다.</summary>
public class ForgingController : MonoBehaviour
{
    [Header("장면")]
    [SerializeField] Camera view;
    [SerializeField] PlayerRig player;
    [SerializeField] ForgingMotions motions;
    [Tooltip("작업대의 광석들(광석마다 진행 상태를 따로 가짐)")]
    [SerializeField] OreSet ores;
    [SerializeField] StrikeFeedback feedback;
    [SerializeField] FireZone fire;
    [SerializeField] ArmReach reach;
    [Tooltip("다음 타격 위치 표시(칼끝 → 몸통). 제때 누르면 보너스 타격")]
    [SerializeField] StrikeGuide guide;
    [Tooltip("작업대(집게·망치·원석이 놓인 곳) 터치 콜라이더")]
    [SerializeField] Collider benchTouch;
    [SerializeField] Collider forgeTouch;
    [SerializeField] Collider anvilTouch;
    [Tooltip("작업 지점마다 설 자리(위치 + 바라볼 방향)")]
    [SerializeField] Transform benchStand;
    [SerializeField] Transform forgeStand;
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
    [Tooltip("보너스 타격 한 번이 줄이는 남은 타격 수")]
    [SerializeField, Min(1)] int bonusHits = 2;
    [Tooltip("담금질 회차마다 재가열 뒤 모루에서 더 칠 타수(보너스 없음). 채우면 담금질 준비 완료")]
    [SerializeField, Min(1)] int temperHits = 10;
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

    [Header("입력")]
    [Tooltip("이만큼(화면 높이 비율) 움직이면 탭이 아니라 시점 드래그")]
    [SerializeField, Range(0.001f, 0.1f)] float dragThreshold = 0.015f;

    readonly RaycastHit[] _hits = new RaycastHit[16];
    ForgingSession[] _sessions;
    bool _toolsTaken;   // 집게를 한 번 들었음(다음 광석은 도구 고르기 생략)
    ForgingSession _session => _sessions[ores.Index];
    OreView ore => ores.Current;
    PointerGesture _gesture;
    Vector3 _strikeLocal, _strikePoint;
    int _focusKey;
    bool _bonus;   // 지금 타격이 보너스인지(누른 순간 정함)
    bool _moving, _hammerHome;   // _moving: 단계와 상관없는 동작(망치 내려놓기, 모루에서 들고 떠나기)

    /// <summary>화면 탭·드래그를 직접 읽을지(모바일). PC 조작이 켜지면 꺼진다.</summary>
    public bool TouchInput { get; set; } = true;
    /// <summary>작업 모드로 쓰는 작업 지점(PC). 있으면 걷지 않고 선 자리에서 이 지점의 작업만 받는다. 터치 흐름·자유 이동이면 null.</summary>
    public Transform Station { get; set; }
    public bool Busy => _session.Busy || _moving || player.Walking;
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
    /// <summary>실제 타격으로 1차 형태 가공을 마친 순간(테스트 단축키로는 안 남).</summary>
    public event System.Action Shaped;
    /// <summary>진열대에 놓아 가공이 최종 완료된 순간.</summary>
    public event System.Action Completed;
    public int MaxQuenches => maxQuenches;
    /// <summary>마지막 타격까지 끝나 칼날 형태가 됨(모루에서 망치가 더 필요 없음).</summary>
    public bool IsShaped => _session.IsShaped;
    /// <summary>집게로 문 재료가 화로 불 영역에 들어가 있음(이번 프레임).</summary>
    public bool InFire { get; private set; }
    /// <summary>모루에서 망치가 필요함(형태 가공 중이거나 담금질 회차 추가 타격이 남음).</summary>
    public bool NeedsHammer => !_session.IsShaped || (_session.Tempering && !_session.QuenchReady);
    /// <summary>담금질 회차 중(재가열 뒤 모루 추가 타격 ~ 담금질 전).</summary>
    public bool Tempering => _session.Tempering;
    /// <summary>아직 달구거나 두드리지 않은 원석(처음 자리로 되돌릴 수 있음).</summary>
    public bool Pristine => _session.Pristine;
    /// <summary>지금 광석을 아직 한 번도 치지 않음(도안을 바꿀 수 있음).</summary>
    public bool Unstruck => _session.Hits == 0;
    /// <summary>연마까지 마쳐 진열대에 놓으면 완료됨.</summary>
    public bool CanComplete => _session.CanComplete;
    public bool CanAssemble => _session.CanAssemble;

    readonly System.Random _rng = new System.Random();
    ForgingSession NewSession() => new ForgingSession(minLengthHits, maxLengthHits, minShapeHits, maxShapeHits, coolSeconds, minHeat, heatSeconds, finalCoolSeconds, _rng, temperHits, maxQuenches);

    /// <summary>i번 광석의 진행을 처음(원석)으로(판매 뒤 새로 구매).</summary>
    public void Renew(int i)
    {
        _sessions[i] = NewSession();
        if (_toolsTaken) _sessions[i].ToolsReady();
    }
    /// <summary>other 광석이 뜨거움(맨손으로 못 집음).</summary>
    public bool IsHotOre(OreView other) => _sessions[ores.IndexOf(other)].Heat > 0f;
    /// <summary>other 광석의 작업이 끝남(진열대 완성 칼날).</summary>
    public bool IsDoneOre(OreView other) => _sessions[ores.IndexOf(other)].IsDone;

    /// <summary>other 광석으로 바꿔 다룬다(지금 광석과 other가 모두 작업대·보관대에 놓였을 때만). 같은 광석이면 true.</summary>
    public bool Select(OreView other)
    {
        if (other == ore) return true;
        if (!ores.Select(other)) return false;
        if (_toolsTaken) _session.ToolsReady();
        _focusKey = FocusKey();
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
        _gesture = new PointerGesture(dragThreshold);
        _focusKey = FocusKey();
    }

    void Update()
    {
        bool inFire = InFire = motions.Tongs.Holding && fire.Touches(ore);
        for (int i = 0; i < _sessions.Length; i++)   // 내려놓은 광석도 각자 식는다
        {
            var s = _sessions[i];
            s.Tick(Time.deltaTime, i == ores.Index && inFire, ores[i].IsFinished);
            ores[i].SetSurface(s.Heat, s.TemperLevel);
        }
        if (guide)
        {
            if ((TouchInput || Station) && _session.Next == ForgeTarget.Ore && _session.OreOnAnvil && !_session.IsShaped)   // 담금질 회차 추가 타격엔 보너스 위치 없음
                guide.Show(_session.FormAt(_session.Hits + 0.5f));
            else guide.Hide();
        }
        int key = FocusKey();
        bool heating = inFire && _session.Heat < 1f;   // 달구는 중에 시선을 돌리면 재료가 불에서 빠짐
        if (!heating && !_session.Busy && !player.Walking && key != _focusKey) { _focusKey = key; if (TouchInput) FocusNext(); }
        if (TouchInput && !GamePause.BlocksInput)
        {
            _gesture.Poll(out bool tap, out Vector2 drag);
            if (tap) Tap(_gesture.Position);
            else if (drag != Vector2.zero) player.Look(drag);
        }
    }

    /// <summary>화면의 한 점을 탭(클릭)해 그 대상의 작업을 한다. 손이 닿지 않으면 그 작업 지점으로 걸어가기만 한다.</summary>
    public void Tap(Vector2 screen) => Tap(RayAt(screen));

    /// <summary>화면 점을 지나는 눈에서 쏜 광선(바짝 붙으면 near 평면이 판정 상자 안이라 못 맞히므로 조준(AimSelector)처럼 눈에서 쏨).</summary>
    public Ray RayAt(Vector2 screen)
    {
        var ray = view.ScreenPointToRay(screen);
        ray.origin = view.transform.position;
        return ray;
    }

    /// <summary>월드 광선으로 탭한다(둘러본 시점에서 누른 입력을 시점 복귀 뒤에 그대로 쓸 때).</summary>
    public void Tap(Ray ray)
    {
        if (Busy) return;
        if (CanStrike) { Strike(ray); return; }
        var action = Pick(ray, out var stand);
        if (stand == null || (Station && stand != Station)) return;
        if (_session.IsDone && stand == benchStand && !_hammerHome && reach.ToTools) { StartCoroutine(ReturnHammer()); return; }   // 완료 후 작업대: 망치만 원래 자리로(집게는 계속 듦)
        bool pinned = _session.OreOnAnvil && !_session.IsDone;   // 집게로 모루에 누르고 있는 동안은 떠나지 않음
        bool release = pinned && (stand == forgeStand ? _session.NeedsFire : action == ForgeTarget.Complete && (_session.CanComplete || _session.Next == action));   // 다음 일이 다른 곳이면 들고 떠남
        if (pinned && stand != anvilStand && !release) return;
        if (action != ForgeTarget.None && Reaches(action) && _session.TryBegin(action))
        {
            StartCoroutine(Run(action));
            return;
        }
        if (Station || stand == player.At) return;
        if (release) StartCoroutine(LeaveAnvil(stand));
        else if (!pinned) StartCoroutine(player.WalkTo(stand, LookTarget(stand)));
    }

    bool CanStrike => _session.Next == ForgeTarget.Ore && !(_session.IsShaped && _session.QuenchReady) && _session.OreOnAnvil && (Station ? Station == anvilStand : TouchInput) && reach.ToAnvil;

    void Strike(Ray ray)
    {
        bool onOre = ore.TryHit(ray, out _strikeLocal);
        if (!onOre) _strikeLocal = ore.transform.InverseTransformPoint(ore.TopCenter);
        _bonus = onOre && guide && !_session.IsShaped && guide.ClaimBonus(ore.transform.TransformPoint(_strikeLocal));
        if (_session.TryBegin(ForgeTarget.Ore)) StartCoroutine(Run(ForgeTarget.Ore));
    }

    bool Reaches(ForgeTarget action)
    {
        switch (action)
        {
            case ForgeTarget.Tongs: return reach.ToTools;
            case ForgeTarget.Ore: return _session.OreOnAnvil ? reach.ToAnvil : reach.ToOre;
            case ForgeTarget.Anvil: return reach.ToAnvil;
            case ForgeTarget.Quench: return reach.ToBarrel;
            case ForgeTarget.Grind: return reach.ToGrind;
            default: return reach.ToBench;
        }
    }

    /// <summary>탭 위치에서 가장 가까운 대상과 그 작업 지점. 손에 든 도구·원석은 대상에서 뺀다.</summary>
    ForgeTarget Pick(Ray ray, out Transform stand)
    {
        stand = null;
        var result = ForgeTarget.None;
        float best = float.MaxValue;
        bool onBench = _session.Step == ForgeStep.SelectTongs || _session.Step == ForgeStep.PickOre;
        int n = Physics.RaycastNonAlloc(ray, _hits, 50f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i].collider;
            ForgeTarget t;
            Transform s;
            if (c == ore.Touch && (onBench || _session.OreOnAnvil)) { t = ForgeTarget.Ore; s = _session.OreOnAnvil ? anvilStand : benchStand; }
            else if (c == benchTouch || (_session.Step == ForgeStep.SelectTongs && (c == motions.Tongs.Touch || c == motions.Hammer.Touch))) { t = c != benchTouch ? ForgeTarget.Tongs : _session.CanComplete || _session.Next == ForgeTarget.Complete ? ForgeTarget.Complete : ForgeTarget.None; s = benchStand; }
            else if (c == forgeTouch) { t = ForgeTarget.None; s = forgeStand; }
            else if (c == anvilTouch) { t = ForgeTarget.Anvil; s = anvilStand; }
            else if (c == motions.Barrel.Touch) { t = ForgeTarget.Quench; s = barrelStand; }
            else if (grind && c == grind.Touch) { t = ForgeTarget.Grind; s = grind.Stand; }
            else continue;
            if (_hits[i].distance >= best) continue;
            best = _hits[i].distance;
            result = t;
            stand = s;
        }
        return result;
    }

    IEnumerator Run(ForgeTarget action)
    {
        if (action == ForgeTarget.Complete && _session.OreOnAnvil) yield return motions.LiftFromAnvil();
        switch (action)
        {
            case ForgeTarget.Tongs: yield return motions.TakeTools(); _toolsTaken = true; break;
            case ForgeTarget.Ore when _session.Step == ForgeStep.PickOre:
                yield return motions.Grip(true);
                yield return motions.Raise();
                break;
            case ForgeTarget.Ore:
                _strikePoint = ore.SurfacePoint(_strikeLocal);
                yield return motions.Hammer.Strike(_strikePoint, OnContact);
                break;
            case ForgeTarget.Anvil:
                yield return motions.OntoAnvil();
                yield return motions.ReadyHammer();
                break;
            case ForgeTarget.Quench: yield return motions.Quench(_session.BeginQuench, () => _session.IsQuenched); break;
            case ForgeTarget.Grind: yield return motions.OntoGrind(); break;
            case ForgeTarget.Complete: yield return motions.OntoBench(); break;
        }
        _session.Finish();
    }

    /// <summary>모루에 누르고 있던 원석을 든 채 다른 작업 지점으로 걸어간다(터치).</summary>
    IEnumerator LeaveAnvil(Transform stand)
    {
        _moving = true;
        _session.Lift();
        yield return motions.LiftFromAnvil();
        yield return player.WalkTo(stand, LookTarget(stand));
        _moving = false;
    }

    IEnumerator ReturnHammer()
    {
        _moving = true;
        yield return motions.PutHammerDown();
        _hammerHome = true;
        _moving = false;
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

    /// <summary>재료를 진열대에 내려놓는다(place = 손·집게 동작). 담금질(연마)까지 마친 칼날이면 완료가 된다.</summary>
    public IEnumerator PutOnBench(IEnumerator place)
    {
        bool complete = _session.TryBegin(ForgeTarget.Complete);
        yield return place;
        if (!complete) yield break;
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
        if (!_session.RegisterHit(_bonus ? bonusHits : 1)) return;
        float clarity = tempering ? (temperHits > 1 ? (_session.TemperHits - 1f) / (temperHits - 1f) : 1f) : -1f;   // 준비 타격: 1타 일반음 → 10타 가장 맑은 음
        feedback.Play(ores.Index, _strikePoint, strength, _bonus, ore.Shake, clarity);
        if (!tempering) ore.MorphTo(_session.Form, (float)_session.Hits / _session.TargetHits, _bonus ? bonusHits : 1);   // 표면 혼합 = 보너스 포함 누적 타수 / 목표, 담금질 회차 타격은 길이·형태 그대로
        if (!tempering && _session.IsShaped) Shaped?.Invoke();
    }

    int FocusKey() => (int)_session.Step * 2 + (_session.NeedsReheat ? 1 : 0);

    public Vector3 LookTarget(Transform stand)
    {
        if (stand == forgeStand) return fire.transform.position;
        if (stand == anvilStand) return motions.AnvilPosition;
        if (stand == barrelStand) return motions.Barrel.Surface;
        if (grind && stand == grind.Stand) return motions.GrindPosition;
        if (stand == benchStand && _session.IsShaped) return motions.BenchPosition;
        return _session.Step == ForgeStep.SelectTongs ? motions.Tongs.transform.position : ore.transform.position;
    }

    /// <summary>단계가 바뀐 순간 한 번 다음 상호작용 대상을 바라보게 한다(방향만, 직접 드래그하면 해제).</summary>
    void FocusNext()
    {
        if (_session.NeedsReheat) { player.Focus(fire.transform.position); return; }
        switch (_session.Step)
        {
            case ForgeStep.PickOre: player.Focus(ore.transform.position); break;   // 집게를 들면 원석
            case ForgeStep.ToForge: player.Focus(fire.transform.position); break;        // 원석을 집으면 화로
            case ForgeStep.ToAnvil: player.Focus(motions.AnvilPosition); break;       // 다 달구면 모루
            case ForgeStep.Strike: player.Focus(ore.TopCenter); break;             // 모루에 고정하면(망치는 이미 듦) 칠 소재
            case ForgeStep.ToQuench: player.Focus(motions.Barrel.Surface); break;          // 완성 칼날을 다 달구면 기름통
            case ForgeStep.ToGrind: if (grind) player.Focus(motions.GrindPosition); break;   // 담금질 뒤 연마대
        }
    }
}
