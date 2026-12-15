using System.Collections;
using UnityEngine;

/// <summary>재련 씬 1인칭 원석 가열·타격 흐름. 짧은 탭은 카메라 레이캐스트로 대상(작업대 집게·망치, 원석, 화로, 모루)을 판별해
/// 그 작업 지점으로 걸어간 뒤 행동하고, 드래그는 시점을 돌린다(걷는 중에도). 행동은 작업 지점에 서 있을 때만 일어난다.
/// 단계가 바뀌면 한 번 다음 대상을 바라보게 하고, 원석을 탭한 실제 표면 점(원석 로컬)을 망치 타격점으로 쓴다.
/// 진행 상태·열량·타격 수·완료 판정은 ForgingSession(순수 로직)이 맡는다.</summary>
public class ForgingController : MonoBehaviour
{
    [Header("장면")]
    [SerializeField] Camera view;
    [SerializeField] PlayerRig player;
    [SerializeField] TongsRig tongs;
    [SerializeField] HammerRig hammer;
    [Tooltip("왼손(집게)·오른손(망치) 장갑. 비우면 도구만 움직임")]
    [SerializeField] HandReach leftHand;
    [SerializeField] HandReach rightHand;
    [SerializeField] OreView ore;
    [SerializeField] OreShake oreShake;
    [SerializeField] StrikeSparks sparks;
    [Tooltip("다음 타격 위치 표시(칼끝 → 몸통). 비우면 탭한 곳을 침")]
    [SerializeField] StrikeGuide guide;
    [SerializeField] ForgingHud hud;
    [Tooltip("작업대(집게·망치·원석이 놓인 곳) 터치 콜라이더")]
    [SerializeField] Collider benchTouch;
    [SerializeField] Collider forgeTouch;
    [SerializeField] Collider anvilTouch;
    [Tooltip("작업 지점마다 설 자리(위치 + 바라볼 방향)")]
    [SerializeField] Transform benchStand;
    [SerializeField] Transform forgeStand;
    [SerializeField] Transform anvilStand;
    [Tooltip("화로 안에서 원석을 달굴 지점(원석 피벗 위치·자세)")]
    [SerializeField] Transform heatSpot;
    [Tooltip("모루 상판 위 원석을 놓을 지점(원석 바닥 가운데, +z = 칼끝 방향)")]
    [SerializeField] Transform anvilSpot;
    [Tooltip("기름 담금질 통(CoalBarrel)과 그 앞 설 자리")]
    [SerializeField] QuenchBarrel barrel;
    [SerializeField] Transform barrelStand;
    [Tooltip("완료 때 칼날을 내려놓을 작업대 위 지점(칼날 피벗 위치·자세)")]
    [SerializeField] Transform benchSpot;
    [Tooltip("플레이할 때 숨길 오브젝트(에디터에서 값 조정용으로 놓아 둔 검 등)")]
    [SerializeField] GameObject[] hideInPlay;

    [Header("타격")]
    [Tooltip("목표 타격 수 범위(양 끝 포함, 작업 시작 때 한 번 뽑음, 화면에는 안 보임)")]
    [SerializeField, Min(1)] int minHits = 10;
    [SerializeField, Min(1)] int maxHits = 30;
    [Tooltip("형태 완성 뒤 후속 가공(가열 → 담금질 → 모루 타격) 한 사이클의 타격 수, 완료를 고를 수 있는 사이클·최대 사이클")]
    [SerializeField, Min(1)] int cycleHits = 3;
    [SerializeField, Min(1)] int minCycles = 3;
    [SerializeField, Min(1)] int maxCycles = 5;
    [SerializeField] AudioSource sfx;
    [Tooltip("망치가 닿을 때 하나를 골라 재생")]
    [SerializeField] AudioClip[] clangs;

    [Header("열")]
    [Tooltip("새빨간 상태에서 원래 색까지 식는 시간(초, 선형)")]
    [SerializeField, Min(0.1f)] float coolSeconds = 30f;
    [Tooltip("타격 가능 열량 하한(0~1). 이 이하로 식으면 재가열해야 함")]
    [SerializeField, Range(0f, 1f)] float minHeat = 0.25f;
    [Tooltip("화로에서 새빨갛게 달구는 시간(초)")]
    [SerializeField, Min(0.1f)] float heatSeconds = 3f;
    [Tooltip("담금질: 칼날이 기름 속에서 다 식는 시간(초)")]
    [SerializeField, Min(0.1f)] float finalCoolSeconds = 3f;
    [Tooltip("원석을 화로에 넣거나 모루에 올리는 시간(초)")]
    [SerializeField, Min(0.05f)] float placeSeconds = 0.5f;

    [Tooltip("화로 입구에서 불쪽으로 밀어 넣는 거리(m, 원석 칼끝 기준 — 긴 칼날도 칼끝 쪽만 이만큼 들어감)")]
    [SerializeField, Min(0f)] float forgeDepth = 0.35f;
    [Tooltip("화로에 넣기 전·꺼낸 뒤 칼끝을 입구 앞에 둘 거리(m). 여기서 곧게 밀어 넣고 빼 화로 벽을 피함")]
    [SerializeField, Min(0f)] float forgeApproach = 0.12f;
    [Tooltip("모루 위에서 회전하기 전에 소재를 띄울 간격(m)")]
    [SerializeField, Min(0.02f)] float anvilClearance = 0.17f;

    [Header("입력")]
    [Tooltip("이만큼(화면 높이 비율) 움직이면 탭이 아니라 시점 드래그")]
    [SerializeField, Range(0.001f, 0.1f)] float dragThreshold = 0.015f;

    readonly RaycastHit[] _hits = new RaycastHit[16];
    ForgingSession _session;
    PointerGesture _gesture;
    Vector3 _strikeLocal, _strikePoint;
    int _focusKey;
    float _rawTip;   // 처음 원석의 칼끝(로컬 z). 칼날이 길어진 만큼 화로 앞쪽에 둠
    bool _returning, _hammerHome;

    void OnValidate()
    {
        maxHits = Mathf.Max(minHits, maxHits);
        maxCycles = Mathf.Max(minCycles, maxCycles);
    }

    void Awake()
    {
        foreach (var go in hideInPlay) if (go) go.SetActive(false);
        _session = new ForgingSession(minHits, maxHits, coolSeconds, minHeat, heatSeconds, finalCoolSeconds, new System.Random(), cycleHits, minCycles, maxCycles);
        _gesture = new PointerGesture(dragThreshold);
        _focusKey = FocusKey();
    }

    void Start() => _rawTip = ore.TipLocal.z;   // OreView.Awake(형태 계산) 뒤

    /// <summary>화로 안 원석 피벗 위치(depth = 입구에서 들어간 칼끝 거리, 음수면 입구 앞). 길어진 칼날은 칼끝만 같은 깊이로.</summary>
    Vector3 HeatPoint(float depth) => heatSpot.position + heatSpot.forward * (depth - (ore.TipLocal.z - _rawTip));

    void Update()
    {
        if (_session.Tick(Time.deltaTime, ore.IsFinished)) StartCoroutine(PullOut());
        ore.SetFade(_session.FinalCoolProgress);   // 최종 냉각 동안 원석 외형이 사라지고 칼날이 드러남
        ore.SetHeat(_session.Heat);
        if (guide)
        {
            if (_session.Next == ForgeTarget.Ore && _session.OreOnAnvil)   // 후속 가공은 몸통을 앞에서 뒤로
                guide.Show(_session.IsShaped ? 0.62f + 0.36f * (_session.CycleHits + 0.5f) / cycleHits : (_session.Hits + 0.5f) / _session.TargetHits);
            else guide.Hide();
        }
        int key = FocusKey();
        if (!_session.Busy && !player.Walking && key != _focusKey) { _focusKey = key; FocusNext(); }
        if (!GamePause.BlocksInput)
        {
            _gesture.Poll(out bool tap, out Vector2 drag);
            if (tap) OnTap(_gesture.Position);
            else if (drag != Vector2.zero) player.Look(drag);
        }
        hud.Show(_session);
    }

    void OnTap(Vector2 screen)
    {
        if (_session.Busy || player.Walking || _returning) return;
        var ray = view.ScreenPointToRay(screen);
        var action = Pick(ray, out var point, out var stand);
        if (stand == null) return;
        if (_session.IsDone && stand == benchStand && !_hammerHome) { StartCoroutine(ReturnHammer()); return; }   // 완료 후 작업대: 망치만 원래 자리로(집게는 계속 듦)
        bool pinned = _session.OreOnAnvil && !_session.IsDone;   // 집게로 모루에 누르고 있는 동안은 떠나지 않음
        if (pinned && stand != anvilStand && action != ForgeTarget.Forge && action != ForgeTarget.Complete) return;
        bool strike = action == ForgeTarget.Ore && _session.OreOnAnvil;
        if (strike && guide && !guide.Accepts(ore.transform.TransformPoint(ore.SurfaceLocal(ray, point)))) return;   // 표시 근처만 타격
        if (action != ForgeTarget.None && _session.TryBegin(action))
        {
            if (strike) _strikeLocal = guide ? guide.StrikeLocal : ore.SurfaceLocal(ray, point);
            StartCoroutine(Run(action, stand));
            return;
        }
        if (stand != player.At && !pinned) StartCoroutine(player.WalkTo(stand, LookTarget(stand)));   // 할 일이 없으면 걸어가기만
    }

    /// <summary>탭 위치에서 가장 가까운 대상과 그 작업 지점. 손에 든 도구·원석은 대상에서 뺀다.</summary>
    ForgeTarget Pick(Ray ray, out Vector3 point, out Transform stand)
    {
        point = default;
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
            else if (c == benchTouch || (_session.Step == ForgeStep.SelectTongs && (c == tongs.Touch || c == hammer.Touch))) { t = c != benchTouch ? ForgeTarget.Tongs : _session.CanComplete || _session.Next == ForgeTarget.Complete ? ForgeTarget.Complete : ForgeTarget.None; s = benchStand; }
            else if (c == forgeTouch) { t = ForgeTarget.Forge; s = forgeStand; }
            else if (c == anvilTouch) { t = ForgeTarget.Anvil; s = anvilStand; }
            else if (barrel && c == barrel.Touch) { t = ForgeTarget.Quench; s = barrelStand; }
            else continue;
            if (_hits[i].distance >= best) continue;
            best = _hits[i].distance;
            result = t;
            stand = s;
            point = _hits[i].point;
        }
        return result;
    }

    IEnumerator Run(ForgeTarget action, Transform stand)
    {
        if ((action == ForgeTarget.Forge || action == ForgeTarget.Complete) && _session.OreOnAnvil)   // 모루에서 충분히 들어 올린 뒤 들고 감
        {
            yield return PoseTween.Move(ore.transform, ore.transform.position + Vector3.up * anvilClearance, ore.transform.rotation, placeSeconds, 0f);
            yield return Both(tongs.Carry(anvilSpot.position.y + 0.02f), hammer.Carry());
        }
        if (player.At != stand) yield return player.WalkTo(stand, LookTarget(stand));
        switch (action)
        {
            case ForgeTarget.Tongs: yield return Both(Take(leftHand, () => tongs.Carry()), Take(rightHand, () => hammer.Carry())); break;   // 왼손 집게, 오른손 망치(각자 자기 쪽)
            case ForgeTarget.Ore when _session.Step == ForgeStep.PickOre:
                yield return tongs.Follow(ore);
                yield return tongs.Carry();
                break;
            case ForgeTarget.Ore:
                _strikePoint = ore.SurfacePoint(_strikeLocal);
                yield return hammer.Strike(_strikePoint, OnContact);
                break;
            case ForgeTarget.Forge:
                yield return Both(tongs.Follow(ore), PoseTween.Move(ore.transform, HeatPoint(-forgeApproach), heatSpot.rotation, placeSeconds, 0.05f));   // 입구 앞에 정렬
                yield return PoseTween.Move(ore.transform, HeatPoint(forgeDepth), heatSpot.rotation, placeSeconds, 0f);                                   // 곧게 밀어 넣음
                break;
            case ForgeTarget.Anvil:
                var aboveAnvil = anvilSpot.position + Vector3.up * anvilClearance;
                yield return Both(tongs.Follow(ore), PoseTween.Move(ore.transform, aboveAnvil, anvilSpot.rotation, placeSeconds, 0.08f,
                    clearOre: ore, floor: anvilSpot.position.y + 0.02f));
                yield return PoseTween.Move(ore.transform, anvilSpot.position, anvilSpot.rotation, placeSeconds, 0f);
                yield return hammer.Ready(ore.TopCenter);
                break;
            case ForgeTarget.Quench:   // 통 입구 위로 옮겨 칼끝부터 수직으로 담그고, 다 식으면 입구 위까지 수직으로 꺼낸 뒤 듦
                yield return Both(tongs.Follow(ore), barrel.Dip(ore, view.transform, _session.BeginQuench, () => _session.IsQuenched));
                yield return tongs.Carry();
                break;
            case ForgeTarget.Complete:   // 작업대 위에 칼날을 내려놓고 집게를 뗌
                yield return Both(tongs.Follow(ore), PoseTween.Move(ore.transform, benchSpot.position + Vector3.up * anvilClearance, benchSpot.rotation, placeSeconds, 0.05f));
                yield return PoseTween.Move(ore.transform, benchSpot.position, benchSpot.rotation, placeSeconds, 0f);
                tongs.Release();
                yield return tongs.Carry();
                break;
        }
        _session.Finish();
    }

    IEnumerator PullOut()
    {
        yield return PoseTween.Move(ore.transform, HeatPoint(-forgeApproach), heatSpot.rotation, placeSeconds, 0f);   // 칼끝이 입구를 빠져나올 때까지 곧게 뺌
        yield return tongs.Carry();
        _session.Finish();
    }

    /// <summary>손을 뻗어 쥔 뒤 도구를 든다.</summary>
    static IEnumerator Take(HandReach hand, System.Func<IEnumerator> carry)
    {
        if (hand) yield return hand.Grab();
        yield return carry();
    }

    IEnumerator ReturnHammer()
    {
        _returning = true;
        if (player.At != benchStand) yield return player.WalkTo(benchStand, hammer.RestPosition);
        yield return hammer.PutDown();
        if (rightHand) yield return rightHand.Release();
        _hammerHome = true;
        _returning = false;
    }

    IEnumerator Both(IEnumerator a, IEnumerator b)
    {
        var other = StartCoroutine(b);
        yield return a;
        yield return other;
    }

    void OnContact(float strength)
    {
        if (!_session.RegisterHit()) return;
        hud.Show(_session); // 마지막 타격 프레임에 이전 안내문이 남지 않게
        if (clangs.Length > 0) sfx.PlayOneShot(clangs[Random.Range(0, clangs.Length)], Mathf.Lerp(0.6f, 1f, strength));
        sparks.Play(_strikePoint, strength);
        oreShake.Kick(strength);
        if (!ore.IsFinished) ore.MorphTo(_session.Progress);   // 후속 가공은 완성 형태 그대로
    }

    int FocusKey() => (int)_session.Step * 2 + (_session.NeedsReheat ? 1 : 0);

    Vector3 LookTarget(Transform stand)
    {
        if (stand == forgeStand) return heatSpot.position;
        if (stand == anvilStand) return anvilSpot.position;
        if (stand == barrelStand) return barrel.Surface;
        if (stand == benchStand && _session.IsShaped) return benchSpot.position;
        return _session.Step == ForgeStep.SelectTongs ? tongs.transform.position : ore.transform.position;
    }

    /// <summary>단계가 바뀐 순간 한 번 다음 상호작용 대상을 바라보게 한다(방향만, 직접 드래그하면 해제).</summary>
    void FocusNext()
    {
        if (_session.NeedsReheat) { player.Focus(heatSpot.position); return; }
        switch (_session.Step)
        {
            case ForgeStep.PickOre: player.Focus(ore.transform.position); break;   // 집게를 들면 원석
            case ForgeStep.ToForge: player.Focus(heatSpot.position); break;        // 원석을 집으면 화로
            case ForgeStep.ToAnvil: player.Focus(anvilSpot.position); break;       // 다 달구면 모루
            case ForgeStep.Strike: player.Focus(ore.TopCenter); break;             // 모루에 고정하면(망치는 이미 듦) 칠 소재
            case ForgeStep.ToQuench: player.Focus(barrel.Surface); break;          // 후속 가공 가열 뒤 기름통
            case ForgeStep.NextCycle: player.Focus(_session.Next == ForgeTarget.Complete ? benchSpot.position : heatSpot.position); break;
        }
    }
}
