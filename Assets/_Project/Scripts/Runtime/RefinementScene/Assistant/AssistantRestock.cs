using UnityEngine;

/// <summary>조수의 유료 파츠 보충: 조립대 옆으로 걸어가 손이 트레이에 닿는 순간 한 번만 값을 치르고 채운다.
/// 시키면(Order) 품목마다 최대치의 가운데까지, 한가할 때 스스로는 하나도 없는 품목만(바닥·설비 위·누군가의 손에도 없을 때) 하나씩 채운다.
/// 가는 길에 다른 행동(구경·볼 꼬집기)이 끼어들거나 막히면 아무것도 치르지 않고 그만두고, retrySeconds 뒤 다시 살핀다.</summary>
[DefaultExecutionOrder(10)]   // 도착한 프레임에 바로 자세를 잡도록 AssistantWalker 다음에
public class AssistantRestock : AssistantJob
{
    [SerializeField] AssemblyBench bench;
    [Tooltip("소지금")]
    [SerializeField] TradeCounter trade;
    [Tooltip("조립대 옆 설 자리(앞에서부터 갈 수 있는 곳)")]
    [SerializeField] Transform[] spots;
    [Tooltip("그만둔 뒤 다시 살피는 간격(초)")]
    [SerializeField, Min(0.1f)] float retrySeconds = 3f;

    enum State { Watch, Go, Place }

    State _state;
    float _wait;
    bool _filled;   // 이번 걸음에서 손이 트레이에 닿음

    public override bool Running => _state != State.Watch;
    /// <summary>시킬 수 있음: 채울 것과 돈이 있고, 이미 시켰거나 채운 직후가 아님.</summary>
    public override bool CanOrder => !Ordered && !(Running && _filled) && bench.Shelf.CanStock(trade.Purse.Money);

    bool CanFill => Ordered ? bench.Shelf.CanStock(trade.Purse.Money) : bench.Shelf.CanRefill(trade.Purse.Money);

    protected override void OnOrdered() => _wait = 0f;

    void Update()
    {
        if (Running && Taken) { Stop(); return; }
        if (Running && !_filled && (Yielding || !CanFill)) { Stop(); walker.Resume(); return; }   // 다른 지시가 먼저, 또는 가는 사이 채울 것이나 돈이 없어짐
        switch (_state)
        {
            case State.Watch:
                if (Ordered && !CanFill) Ordered = false;
                if ((_wait -= Time.deltaTime) > 0f || !MayStart || !CanFill) return;
                if (!Go()) _wait = retrySeconds;
                return;
            case State.Go:
                if (walker.Holding) { _state = State.Place; Handle(false); return; }
                if (!Stuck()) return;
                Stop();
                walker.Resume();
                return;
            case State.Place:
                if (Touching())
                {
                    if ((Ordered ? bench.Shelf.Stock(trade.Purse) : bench.Shelf.Refill(trade.Purse)) > 0) sound.Pay();
                    Ordered = false;
                    _filled = true;
                }
                ShowHandling();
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
            if (!Go(s.position, bench.Cradle.position)) continue;
            _state = State.Go;
            _filled = false;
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
