using UnityEngine;

/// <summary>조수의 파츠 보충: 조립대 재고가 비고 소지금으로 채울 수 있으면, 배회 중 서 있을 때 조립대 옆으로 걸어가 도착한 뒤 값을 치르고 채운다.
/// 가는 길에 다른 행동(구경·볼 꼬집기)이 끼어들거나 막히면 아무것도 치르지 않고 그만두고, retrySeconds 뒤 다시 살핀다.
/// 플레이어가 시키면(Order) 채울 때까지 구경·메롱보다 먼저 고른다. 하던 행동은 끊지 않고 마친 뒤에 간다.
/// 값은 손이 트레이에 닿는 순간 한 번만 치르고 채운다.</summary>
[DefaultExecutionOrder(10)]   // 도착한 프레임에 바로 자세를 잡도록 AssistantWalker 다음에
public class AssistantRestock : MonoBehaviour
{
    [SerializeField] AssistantWalker walker;
    [SerializeField] AssistantSound sound;
    [SerializeField] AssemblyBench bench;
    [Tooltip("소지금")]
    [SerializeField] TradeCounter trade;
    [Tooltip("조립대 정리(시킨 정리가 남은 동안은 저절로 보충하지 않음)")]
    [SerializeField] AssistantTidy tidy;
    [Tooltip("조립대 옆 설 자리(앞에서부터 갈 수 있는 곳)")]
    [SerializeField] Transform[] spots;
    [SerializeField] HandleTimeline timeline = new HandleTimeline();
    [Tooltip("그만둔 뒤 다시 살피는 간격(초)")]
    [SerializeField, Min(0.1f)] float retrySeconds = 3f;
    [Tooltip("이만큼(초) 제자리면 막힌 것으로 보고 그만둠")]
    [SerializeField, Min(0.5f)] float stuckSeconds = 5f;

    enum State { Watch, Go, Place }

    State _state;
    int _trip;
    float _wait, _stuck;
    bool _filled;   // 이번 걸음에서 손이 트레이에 닿음
    Vector3 _last;

    /// <summary>보충하러 가는 중이거나 채우는 중.</summary>
    public bool Running => _state != State.Watch;
    /// <summary>플레이어가 시킨 보충이 남아 있음.</summary>
    public bool Ordered { get; private set; }
    /// <summary>플레이어가 시킨 일(보충·정리)이 남아 있음.</summary>
    public bool AnyOrder => Ordered || tidy.Ordered;
    /// <summary>시킬 수 있음: 채울 것과 돈이 있고, 이미 시켰거나 하는 중이 아님.</summary>
    public bool CanOrder => !Ordered && !Running && bench.Shelf.CanRefill(trade.Purse.Money);

    /// <summary>시킨다. 지금 시킬 수 없으면 false.</summary>
    public bool Order()
    {
        if (!CanOrder) return false;
        Ordered = true;
        _wait = 0f;
        return true;
    }

    void Update()
    {
        if (Running && walker.Trip != _trip) { Stop(); return; }   // 다른 행동이 조수를 데려감: 이동은 그쪽이 맡음
        if (Running && !_filled && !Ordered && tidy.Ordered) { Stop(); walker.Resume(); return; }   // 저절로 하던 유료 보충보다 시킨 정리가 먼저
        switch (_state)
        {
            case State.Watch:
                if (Ordered && !bench.Shelf.CanRefill(trade.Purse.Money)) Ordered = false;   // 기다리는 사이 채울 것이나 돈이 없어짐
                if (tidy.Ordered && !Ordered) return;
                if ((_wait -= Time.deltaTime) > 0f || !walker.Idle || !bench.Shelf.CanRefill(trade.Purse.Money, !Ordered)) return;
                if (!Go()) _wait = retrySeconds;
                return;
            case State.Go:
                if (walker.Holding) { _state = State.Place; timeline.Begin(false); walker.Work(timeline.Step, bench.Cradle.position); return; }
                _stuck = (walker.Feet - _last).sqrMagnitude > 1e-6f ? 0f : _stuck + Time.deltaTime;
                _last = walker.Feet;
                if (_stuck < stuckSeconds) return;
                Stop();
                walker.Resume();
                return;
            case State.Place:
                if (timeline.Tick(Time.deltaTime))
                {
                    if (bench.Shelf.Refill(trade.Purse, !Ordered) > 0) sound.Pay();   // 저절로 할 때는 플레이어가 들고 나간 파츠를 다시 사지 않음
                    Ordered = false;
                    _filled = true;
                }
                walker.Work(timeline.Step, bench.Cradle.position);
                if (!timeline.Done) return;
                Stop();
                walker.Resume();
                return;
        }
    }

    bool Go()
    {
        foreach (var s in spots)
        {
            if (!walker.TravelTo(s.position, 1f, null)) continue;
            _trip = walker.Trip;
            _state = State.Go;
            _filled = false;
            _stuck = 0f;
            _last = walker.Feet;
            return true;
        }
        return false;
    }

    void Stop()
    {
        _state = State.Watch;
        _wait = retrySeconds;
    }
}
