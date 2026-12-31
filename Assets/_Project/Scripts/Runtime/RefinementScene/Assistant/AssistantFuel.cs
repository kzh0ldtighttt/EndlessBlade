using UnityEngine;

/// <summary>조수의 장작 보충: 장작을 하나씩 집어 화로 옆 투입구(SidePort)까지 들고 가, 던져 넣는다. 덮개는 첫 장작 때 한 번 열어 두고, 보관대에서 더 넣을 것이 없을 때 한 번 닫는다.
/// 시키면 먼저 화로를 가득 채우고(보관대 → 매대에 나와 있는 장작 → 필요한 만큼 구매), 화로가 차면 같은 방법으로 상점에서 가져와 보관대를 채운다. 스스로 할 때는 사지 않고 보관대의 장작으로 가득의 autoShare까지만 넣는다.
/// 구매는 매대에 손이 닿는 순간 하나씩 값을 치르고 바로 손에 든다(ShopCounter와 같은 가격·한도). 골드나 보유 한도가 모자라면 있는 만큼만 하고 끝낸다.
/// 재고(Woodpile)·화로 용량(ForgeFuel)·던지는 길은 플레이어와 같은 것을 쓴다(LogCarry). 장작은 손이 닿는 순간에만 옮기고, 드는 동안은 AssistantParts가 그림으로 보인다.
/// 그 사이 화로가 가득 차거나 양쪽 투입구가 다 막히면 보관대에 놓고, 다른 행동이 끼어들면 덮개는 저절로 닫히고 장작은 발치에 내려놓는다(이어서 할 때 그것부터 집음).</summary>
[DefaultExecutionOrder(10)]   // 도착한 프레임에 바로 자세를 잡도록 AssistantWalker 다음에
public class AssistantFuel : AssistantJob
{
    [Tooltip("장작 재고·던지기(플레이어와 함께 씀)")]
    [SerializeField] LogCarry logs;
    [SerializeField] ForgeFuel fuel;
    [Tooltip("장작을 사는 상점(시킨 일일 때만)")]
    [SerializeField] ShopCounter shop;
    [Tooltip("보관대의 열린 쪽 설 자리(앞에서부터, 갈 수 없으면 가까운 곁)")]
    [SerializeField] Transform[] pileSpots;
    [Tooltip("내려놓을 빈 자리 찾기")]
    [SerializeField] SetDownSpot setDown;
    [Tooltip("손에 든 장작 표시")]
    [SerializeField] AssistantParts hands;
    [Tooltip("손에 든 장작 그림(조수 그림과 같은 배율)")]
    [SerializeField] Texture2D picture;
    [Tooltip("화로 양옆 투입구(가까운 쪽부터, 플레이어가 없고 갈 수 있는 곳)")]
    [SerializeField] SidePort[] ports;
    [Tooltip("바닥의 장작에서 이만큼(m) 떨어져 섬")]
    [SerializeField, Min(0f)] float pickReach = 0.15f;
    [Tooltip("스스로 넣는 한도(화로 가득의 비율). 0 = 시킬 때만")]
    [SerializeField, Range(0f, 1f)] float autoShare = 0.5f;
    [Tooltip("그만둔 뒤 스스로 다시 살피는 간격(초)")]
    [SerializeField, Min(0.1f)] float retrySeconds = 3f;

    const float Moved = 0.05f;     // 투입구가 이만큼 옮겨졌으면 다시 찾아감

    enum State { Wait, ToLog, Pick, ToForge, Open, Throw, Shut, ToPile, PutBack, ToShop, Buy }

    State _state;
    float _wait;
    bool _carrying;
    SidePort _port;   // 지금 쓰는 투입구
    bool _switched;   // 이번 장작을 들고 가다 막혀 이미 한 번 투입구를 바꿈
    Vector3 _portAt;  // 그쪽으로 떠날 때 설 자리
    Transform _fallen, _target;   // _fallen = 끼어든 행동 때문에 내려놓은 장작, _target = 집으러 가는 바닥 장작(없으면 보관대)

    public override bool Running => _state != State.Wait;
    public override bool CanOrder => !Ordered && Possible;

    bool Possible => _carrying || (fuel.CanAdd && logs.Stocked) || ((fuel.CanAdd || logs.PileRoom) && (Fallen || shop.WaitingLog || shop.CanBuyLog));
    /// <summary>지금 하나 더 넣어도 됨(시킨 일이면 가득까지, 스스로면 한도까지).</summary>
    bool Room => fuel.CanAddWithin(Ordered ? 1f : autoShare);
    /// <summary>장작을 더 가져올 일이 남음: 화로에 넣거나, 시킨 일이면 보관대를 채움.</summary>
    bool Wanted => Room || (Ordered && logs.PileRoom);
    Transform Fallen => _fallen && logs.Floor.Has(_fallen) ? _fallen : null;

    void Update()
    {
        if (Running && Taken) { Leave(); LayDown(); _state = State.Wait; _wait = retrySeconds; return; }
        if (_port && _port.Held && PortMoved) _port.Close();   // 열어 둔 사이 화로가 옮겨짐: 닫고 새 자리에서 다시 엶
        switch (_state)
        {
            case State.Wait:
                if (Ordered && !Possible) Ordered = false;   // 기다리는 사이 할 일이나 장작·골드가 없어짐
                if (!Ordered && ((_wait -= Time.deltaTime) > 0f || !Room || !Possible)) return;
                if (MayStart && !((!Room || Reachable) && ToLog())) Finish();   // 넣을 곳이 없으면 집지도 않음
                return;
            case State.ToLog:
                if (Yielding || !Wanted || Stuck()) Finish();
                else if (ReferenceEquals(_target, null) ? !logs.Stocked || !Room : !logs.Floor.Has(_target)) { if (!ToLog()) Finish(); }   // 플레이어가 먼저 집었거나, 보관대로 가는 사이 화로가 참: 다시 고름
                else if (walker.Holding) Begin(State.Pick, _target && Footprint.OnFloor(_target.position.y));
                return;
            case State.Pick:
                if (Touching() && logs.Lend(_target)) Carry(true);
                ShowHandling();
                if (timeline.Done) Bring();
                return;
            case State.ToShop:
                if (Yielding || Stuck()) Finish();
                else if (!Wanted || !shop.CanBuyLog || (Room && logs.Stocked)) { if (!ToLog()) Finish(); }   // 가는 사이 골드가 줄었거나 보관대에 장작이 생김
                else if (walker.Holding) Begin(State.Buy, false);
                return;
            case State.Buy:
                if (Touching() && Wanted && shop.BuyLog()) { Carry(true); sound.Pay(); }
                ShowHandling();
                if (timeline.Done) Bring();
                return;
            case State.ToForge:
                if (!Room) ToPile(Ordered);
                else if (PortMoved) { if (!ToForge()) ToPile(); }
                else if (Stuck())   // 이쪽이 막힘: 반대쪽으로, 거기도 막히면 보관대로
                {
                    if (_switched || !ToForge(_port)) ToPile();
                    else _switched = true;
                }
                else if (walker.Holding) Begin(_port.Held ? State.Throw : State.Open, false);
                return;
            case State.Open:
                if (Touching()) _port.Open();
                ShowHandling();
                if (PortMoved) { if (!ToForge()) ToPile(); }
                else if (timeline.Done && _port.IsOpen) Begin(Room ? State.Throw : State.Shut, false);   // 여는 사이 가득 찼으면 도로 닫음
                return;
            case State.Throw:
                if (Touching() && !PortMoved && Room && fuel.Reserve())
                {
                    logs.ThrowIn(new Pose(hands.HeldPoint, Quaternion.LookRotation(walker.Card.right)), _port, fuel.Land);
                    Carry(false);
                }
                ShowHandling();
                if (!timeline.Done) return;
                if (PortMoved && _carrying) { if (!ToForge()) ToPile(); }
                else if (_carrying || !Room || Yielding || !logs.Stocked || !ToLog()) Begin(State.Shut, false);   // 보관대에 더 있으면 열어 둔 채 다음 장작으로(상점까지 갈 때는 닫음)
                return;
            case State.Shut:
                if (Touching()) _port.Close();
                ShowHandling();
                if (!timeline.Done) return;
                if (_carrying) ToPile(Ordered);   // 손을 뻗는 사이 가득 참
                else if (!Ordered || !ToLog()) Finish();
                return;
            case State.ToPile:
                if (walker.Holding) Begin(State.PutBack, false);
                else if (Stuck()) Finish();
                return;
            case State.PutBack:
                if (Touching()) { logs.TakeBack(); Carry(false); }
                ShowHandling();
                if (timeline.Done && (!Ordered || !ToLog())) Finish();
                return;
        }
    }

    void Begin(State state, bool floor)
    {
        _state = state;
        Handle(floor);
    }

    /// <summary>다음 장작을 가지러 떠난다: 내려놓았던 것 → (화로에 넣을 때) 보관대 → (시킨 일) 매대에 나와 있는 것 → 구매. 할 일이나 장작이 없으면 false.</summary>
    bool ToLog()
    {
        if (!Wanted) return false;
        _target = Fallen;
        if (!_target && Room && logs.Stocked) return ToStack(State.ToLog);
        if (!_target && Ordered) _target = shop.WaitingLog;
        if (_target) return GoBeside(_target.position, State.ToLog);
        return Ordered && shop.CanBuyLog && GoBeside(shop.LogPoint, State.ToShop);
    }

    /// <summary>집은 장작을 화로로, 화로가 찼거나 갈 수 없으면 보관대로 나른다. 빈손이면(다른 쪽이 먼저 가져감) 다시 고른다.</summary>
    void Bring()
    {
        _switched = false;
        if (!_carrying) { if (!Ordered || !ToLog()) Finish(); }
        else if (!Room) ToPile(Ordered);
        else if (!ToForge()) ToPile();
    }

    /// <summary>보관대의 열린 쪽으로 떠난다.</summary>
    bool ToStack(State state)
    {
        foreach (var s in pileSpots)
        {
            if (!Go(s.position, logs.PilePoint)) continue;
            _state = state;
            return true;
        }
        return GoBeside(logs.PilePoint, state);
    }

    /// <summary>열어 둔 투입구로, 없으면 가까운 쪽으로 떠난다. 막혔거나(플레이어, 설비) 방금 막힌 쪽(except)이면 다른 쪽으로. 갈 곳이 없으면 false.</summary>
    bool ToForge(SidePort except = null)
    {
        SidePort near = null, far = null;
        foreach (var p in ports)
        {
            if (p == except || Occupied(p)) continue;
            if (!near || (p.Held != near.Held ? p.Held : Flat(p.Stand - walker.Feet) < Flat(near.Stand - walker.Feet))) (near, far) = (p, near);
            else far = p;
        }
        return Head(near) || Head(far);
    }

    /// <summary>플레이어가 그 앞에 서 있음.</summary>
    bool Occupied(SidePort port) => Flat(port.Stand - walker.Viewer.position) < walker.BlockDistance + 0.1f;

    /// <summary>지금 걸어갈 수 있는 투입구가 하나라도 있음(일을 시작할 때만 봄).</summary>
    bool Reachable
    {
        get
        {
            foreach (var p in ports) if (!Occupied(p) && walker.CanReach(p.Stand)) return true;
            return false;
        }
    }

    bool Head(SidePort port)
    {
        if (!port || !Go(port.Stand, port.LidPoint)) return false;
        if (_port != port) Leave();   // 반대쪽으로 바꾸면 쓰던 쪽은 닫음
        _port = port;
        _portAt = port.Stand;
        _state = State.ToForge;
        return true;
    }

    static float Flat(Vector3 gap) => new Vector2(gap.x, gap.z).magnitude;
    bool PortMoved => (_port.Stand - _portAt).sqrMagnitude > Moved * Moved;

    /// <summary>쓰던 투입구를 놔둔다: 열려 있었으면 저절로 닫힌다(던진 장작이 지나간 뒤).</summary>
    void Leave() { if (_port) _port.Close(); }

    /// <summary>든 장작을 보관대에 놓으러 간다. more = 시킨 일을 이어 감(화로가 차서 보관대를 채움), 아니면 이것만 놓고 끝낸다.</summary>
    void ToPile(bool more = false)
    {
        Ordered = more;
        Leave();
        if (!ToStack(State.ToPile)) Finish();
    }

    /// <summary>장작을 돌려놓으러 가는 길에 시키면 그대로 화로로 간다.</summary>
    protected override void OnOrdered() { if (_state == State.ToPile && !Taken && Room) ToForge(); }

    bool GoBeside(Vector3 at, State state)
    {
        if (!GoBeside(at, pickReach)) return false;
        _state = state;
        return true;
    }

    void Carry(bool on)
    {
        _carrying = on;
        hands.Show(on ? picture : null);
    }

    void Finish()
    {
        Leave();
        LayDown();
        Ordered = false;
        _wait = retrySeconds;
        if (!Running) return;
        _state = State.Wait;
        walker.Resume();
    }

    /// <summary>든 장작을 발치의 빈 자리에 내려놓는다(다시 집을 수 있음).</summary>
    void LayDown()
    {
        if (!_carrying) return;
        Carry(false);
        _fallen = logs.LayDown(new Pose(walker.Feet, Quaternion.LookRotation(walker.Card.right)), setDown);
    }
}
