using System.Collections;
using UnityEngine;

/// <summary>재련 씬 원석 가열·타격 흐름. 누른 순간에만 카메라 레이캐스트로 대상 콜라이더를 판별해 ForgingSession을 진행하고,
/// 집게·망치·원석 연출과 안내 표시를 잇는다. 진행 상태·열량·타격 수·완료 판정은 ForgingSession(순수 로직)이 맡는다.</summary>
public class ForgingController : MonoBehaviour
{
    [Header("장면")]
    [SerializeField] Camera view;
    [SerializeField] TongsRig tongs;
    [SerializeField] HammerRig hammer;
    [SerializeField] OreView ore;
    [SerializeField] ForgingHud hud;
    [SerializeField] Collider forgeTouch;
    [SerializeField] Collider anvilTouch;
    [Tooltip("화로 안에서 원석을 달굴 지점(원석 피벗 위치·자세)")]
    [SerializeField] Transform heatSpot;
    [Tooltip("달군 원석을 꺼내 들고 기다릴 지점")]
    [SerializeField] Transform outSpot;
    [Tooltip("모루 상판 위 원석을 놓을 지점(원석 바닥 가운데, +z = 칼끝 방향)")]
    [SerializeField] Transform anvilSpot;
    [Tooltip("플레이할 때 숨길 오브젝트(에디터에서 값 조정용으로 놓아 둔 검 등)")]
    [SerializeField] GameObject[] hideInPlay;

    [Header("타격")]
    [Tooltip("목표 타격 수 범위(양 끝 포함, 작업 시작 때 한 번 뽑음)")]
    [SerializeField, Min(1)] int minHits = 10;
    [SerializeField, Min(1)] int maxHits = 30;
    [SerializeField] AudioSource sfx;
    [Tooltip("망치가 닿을 때 하나를 골라 재생")]
    [SerializeField] AudioClip[] clangs;

    [Header("열")]
    [Tooltip("새빨간 상태에서 원래 색까지 식는 시간(초, 선형)")]
    [SerializeField, Min(0.1f)] float coolSeconds = 60f;
    [Tooltip("타격 가능 열량 하한(0~1). 이 이하로 식으면 재가열해야 함")]
    [SerializeField, Range(0f, 1f)] float minHeat = 0.25f;
    [Tooltip("화로에서 새빨갛게 달구는 시간(초)")]
    [SerializeField, Min(0.1f)] float heatSeconds = 1.5f;
    [Tooltip("원석을 집은 뒤 들어 올리는 높이(m)")]
    [SerializeField, Min(0f)] float liftHeight = 0.15f;

    readonly RaycastHit[] _hits = new RaycastHit[16];
    ForgingSession _session;
    bool _hammerParked;

    void OnValidate() => maxHits = Mathf.Max(minHits, maxHits);

    void Awake()
    {
        foreach (var go in hideInPlay) if (go) go.SetActive(false);
        _session = new ForgingSession(minHits, maxHits, coolSeconds, minHeat, heatSeconds, new System.Random());
    }

    void Update()
    {
        if (_session.Tick(Time.deltaTime)) StartCoroutine(PullOut());
        ore.SetHeat(_session.Heat);
        if (PointerPress.TryGet(out var screen)) OnPress(screen);
        if (ore.IsFinished && !_session.Busy && !_hammerParked) { _hammerParked = true; StartCoroutine(hammer.GoRest()); }
        hud.Show(Hint(), _session.Hits, _session.TargetHits);
    }

    void OnPress(Vector2 screen)
    {
        var next = _session.Next;
        var wanted = ColliderFor(next);
        if (wanted == null) return;   // 움직이는 중·가열 중·완료: 입력 버림
        int n = Physics.RaycastNonAlloc(view.ScreenPointToRay(screen), _hits, 100f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
            if (_hits[i].collider == wanted && _session.TryBegin(next)) { StartCoroutine(Run(next, _hits[i].point)); return; }
    }

    Collider ColliderFor(ForgeTarget t)
    {
        switch (t)
        {
            case ForgeTarget.Tongs: return tongs.Touch;
            case ForgeTarget.Ore: return ore.Touch;
            case ForgeTarget.Forge: return forgeTouch;
            case ForgeTarget.Anvil: return anvilTouch;
            case ForgeTarget.Hammer: return hammer.Touch;
            default: return null;
        }
    }

    IEnumerator Run(ForgeTarget target, Vector3 point)
    {
        switch (target)
        {
            case ForgeTarget.Tongs: yield return tongs.Select(); break;
            case ForgeTarget.Ore when _session.Step == ForgeStep.PickOre: yield return PickUp(); break;
            case ForgeTarget.Ore: yield return hammer.Strike(ore.HitPoint(point), OnContact); break;
            case ForgeTarget.Forge:
                if (_session.OreOnAnvil) { StartCoroutine(hammer.GoRest()); yield return PickUp(); }
                yield return tongs.MoveTo(heatSpot.position, heatSpot.rotation);
                break;
            case ForgeTarget.Anvil:
                yield return tongs.MoveTo(anvilSpot.position, anvilSpot.rotation);
                tongs.Release();
                StartCoroutine(tongs.GoRest());
                break;
            case ForgeTarget.Hammer: yield return hammer.GoReady(ore.TopCenter); break;
        }
        _session.Finish();
    }

    IEnumerator PickUp()
    {
        var o = ore.transform;
        yield return tongs.MoveTo(o.position, o.rotation);
        tongs.Hold(o);
        yield return tongs.MoveTo(o.position + Vector3.up * liftHeight, o.rotation);
    }

    IEnumerator PullOut()
    {
        yield return tongs.MoveTo(outSpot.position, outSpot.rotation);
        _session.Finish();
    }

    void OnContact()
    {
        if (!_session.RegisterHit()) return;
        if (clangs.Length > 0) sfx.PlayOneShot(clangs[Random.Range(0, clangs.Length)]);
        ore.MorphTo(_session.Progress);
    }

    ForgeHint Hint()
    {
        if (ore.IsFinished) return ForgeHint.Done;
        if (_session.NeedsReheat) return ForgeHint.Reheat;
        switch (_session.Step)
        {
            case ForgeStep.SelectTongs: return ForgeHint.Tongs;
            case ForgeStep.PickOre: return ForgeHint.Ore;
            case ForgeStep.ToForge: return ForgeHint.Forge;
            case ForgeStep.Heating: return ForgeHint.Heating;
            case ForgeStep.ToAnvil: return _session.Busy ? ForgeHint.Heating : ForgeHint.Anvil;
            case ForgeStep.CallHammer: return ForgeHint.Hammer;
            default: return ForgeHint.Strike;   // 타격 중, 마지막 변형 중
        }
    }
}
