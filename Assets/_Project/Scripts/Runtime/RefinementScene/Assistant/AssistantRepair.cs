using UnityEngine;

/// <summary>조수의 난이도 1 수리(시킬 때만): 조수 거치대에서 전용 집게·망치를 들고 → 접수 창구에서 의뢰를 받아 손님 검을 들고 → 연마대에서 요구 연마율까지 갈고 → 도구를 걸고 → 납품 창구에 돌려준다.
/// 도구는 플레이어 것과 별개다. 연마대는 가는 동안부터 비울 때까지 차지하고(WorkStation.Occupied), 플레이어가 쓰는 중이면 기다린다.
/// 체력이 떨어지면 도구와 검을 조수 거치대에 두고 쉰 뒤 이어서 한다. '자유롭게'로 거두면 도구를 걸고 검을 접수 창구에 돌려준다(보수 없음).
/// 다음에 할 일은 늘 지금 상태(도구·검이 어디 있는지, 연마율)에서 다시 고르므로, 길이 막히거나 끊겨도 검과 진행도는 그대로 남는다.</summary>
[DefaultExecutionOrder(10)]   // 도착한 프레임에 바로 자세를 잡도록 AssistantWalker 다음에
public class AssistantRepair : AssistantJob
{
    [Header("의뢰")]
    [SerializeField] RepairDesk desk;
    [SerializeField] TradeCounter trade;
    [SerializeField] OreSet ores;
    [SerializeField] ForgingController forging;
    [Tooltip("접수 창구·납품 창구 앞 설 자리")]
    [SerializeField] Transform orderSpot, deliverySpot;
    [Header("연마대")]
    [SerializeField] GrindingStation grinder;
    [SerializeField] WheelWidthEdit widthEdit;
    [SerializeField] PlaceableProp grinderProp;
    [SerializeField] WorkMode work;
    [Tooltip("조수가 올리는 연마율(초당 %). 플레이어는 최고 속도로 초당 2%")]
    [SerializeField, Min(0.01f)] float grindPercentPerSecond = 0.25f;
    [Header("조수 거치대")]
    [SerializeField] PlaceableProp rack;
    [Tooltip("거치대 앞 설 자리(앞에서부터 갈 수 있는 곳)")]
    [SerializeField] Transform[] rackSpots;
    [Tooltip("거치대에 걸린 조수의 집게·망치(드는 동안 숨김)")]
    [SerializeField] GameObject tongs, hammer;
    [Tooltip("쉬는 동안 검을 눕혀 두는 자리")]
    [SerializeField] Transform swordRest;
    [Header("손에 든 모습")]
    [SerializeField] AssistantParts hands;
    [Tooltip("조수의 집게·망치 그림(조수 그림과 같은 배율)")]
    [SerializeField] Texture2D tongsPicture, hammerPicture;
    [SerializeField] DropImpact drops;
    [Tooltip("검을 들고 놓는 소리 크기")]
    [SerializeField, Range(0f, 1f)] float swordVolume = 0.4f;
    [SerializeField] AssistantStamina stamina;
    [Tooltip("길이 막혔거나 연마대·창구가 쓰이는 중일 때 다시 해 보는 간격(초)")]
    [SerializeField, Min(0.1f)] float retrySeconds = 2f;

    const float PixelsPerMeter = 512f / 1.1947f;   // 조수 그림의 배율(AssistantPartSprites와 같음)
    const float Moved = 0.05f;                     // 설 자리가 이만큼 옮겨졌으면 다시 찾아감

    enum State { Wait, Travel, Handle, Grind, Rest, Pause }
    enum Place { Rack, Desk, Wheel, Delivery }
    enum Sword { None, Desk, Hand, Wheel, Rack }

    State _state;
    Place _goal;
    Sword _sword;
    bool _tools, _leaving;   // _tools = 도구를 들고 있음, _leaving = 납품했거나 거두어서 정리만 남음
    float _wait;
    Transform _spot;
    Vector3 _spotAt;
    RenderTexture _picture;

    public override bool Running => _state != State.Wait;
    public override bool CanOrder => !Ordered && !Running && Possible;
    protected override bool Binding => Running;

    bool Possible => desk.Open && desk.HasSimple;
    ForgingSession Session => forging.SessionOf(ores.Loan);
    bool Ground => GrindMap.Percent(Session.Grind) >= desk.HelperOrder.job.minGrind;
    /// <summary>플레이어가 연마대를 쓰거나 숫돌 폭을 바꾸는 중.</summary>
    bool WheelBusy => work.Grinding || widthEdit.Editing;

    void Update()
    {
        if (!Running)
        {
            if (Ordered && !Possible) Ordered = false;   // 기다리는 사이 플레이어가 수리 의뢰를 받음
            if (!Ordered || !MayStart) return;
            _leaving = false;
            rack.InUse = true;
            Advance();
            return;
        }
        if (!Ordered && !_leaving)   // 거둠
        {
            _leaving = true;
            if (_state == State.Grind) LiftFromWheel();
            if (_state != State.Rest && !Taken) { Advance(); return; }
        }
        if (Taken)   // 볼 꼬집기 등: 끝나고 풀려나면 이어서 함
        {
            if (_state == State.Grind) LiftFromWheel();
            if (!walker.Wandering) return;
            if (_state == State.Rest && stamina.Resting) Rest(); else Advance();
            return;
        }
        switch (_state)
        {
            case State.Travel:
                if ((_spot.position - _spotAt).sqrMagnitude > Moved * Moved) Advance();
                else if (Stuck()) Pause();
                else if (walker.Holding) { _state = State.Handle; Handle(false); }
                return;
            case State.Handle:
                if (Touching()) Touch();
                ShowHandling();
                if (timeline.Done) Next();
                return;
            case State.Grind:
                Grind();
                return;
            case State.Rest:
                if (!stamina.Resting) Advance();
                return;
            case State.Pause:
                if (!walker.Attending && (_wait -= Time.deltaTime) <= 0f) Advance();
                return;
        }
    }

    /// <summary>지금 상태에서 다음에 갈 곳을 골라 떠난다. 갈 곳이 없으면 끝낸다.</summary>
    void Advance()
    {
        if (stamina.Resting && !_tools && _sword != Sword.Hand) { Rest(); return; }
        if (!Choose()) { Finish(); return; }
        bool wheel = _goal == Place.Wheel;
        if (wheel && WheelBusy) { Pause(); return; }
        Occupy(wheel);
        if (Head()) return;
        if (_tools || desk.HelperOrder != null) Pause();
        else Finish();   // 아직 아무것도 들지 않았으면 그만둠
    }

    bool Choose()
    {
        bool order = desk.HelperOrder != null;
        if (stamina.Resting) _goal = Place.Rack;
        else if (_leaving)
        {
            if (_tools || _sword == Sword.Rack) _goal = Place.Rack;
            else if (order) _goal = Place.Desk;
            else return false;
        }
        else if (!order) _goal = _tools ? Place.Desk : Place.Rack;
        else if (_sword == Sword.Desk) _goal = Place.Desk;
        else if (_sword == Sword.Rack) _goal = Place.Rack;
        else if (Ground) _goal = _tools ? Place.Rack : Place.Delivery;
        else _goal = _tools ? Place.Wheel : Place.Rack;
        return true;
    }

    bool Head()
    {
        switch (_goal)
        {
            case Place.Rack:
                foreach (var s in rackSpots) if (Head(s, rack.transform.position)) return true;
                return false;
            case Place.Desk: return Head(orderSpot, desk.RestPoint);
            case Place.Wheel: return Head(grinder.Station.Stand, grinder.AxlePoint);
            default: return Head(deliverySpot, trade.DeliveryPoint);
        }
    }

    bool Head(Transform spot, Vector3 at)
    {
        if (!Go(spot.position, at)) return false;
        _spot = spot;
        _spotAt = spot.position;
        _state = State.Travel;
        return true;
    }

    /// <summary>손이 닿은 순간: 도구·검·의뢰는 여기서만 옮긴다.</summary>
    void Touch()
    {
        switch (_goal)
        {
            case Place.Rack:
                bool put = _leaving || stamina.Resting || (desk.HelperOrder != null && Ground);
                if (_tools == put)
                {
                    _tools = !put;
                    if (put) { sound.StowTongs(); sound.StowHammer(); } else sound.PickTool();
                }
                if (stamina.Resting && _sword == Sword.Hand) PutSword(Sword.Rack);
                else if (!stamina.Resting && _sword == Sword.Rack) PutSword(Sword.Hand);
                break;
            case Place.Desk:
                if (_leaving) { _sword = Sword.None; if (desk.HelperOrder != null) desk.CompleteHelp(); }
                else if (_sword == Sword.Desk) PutSword(Sword.Hand);
                else if (desk.AcceptForHelper()) { _sword = Sword.Desk; Portray(); }
                else if (!desk.Open) Ordered = false;   // 오는 사이 플레이어가 수리 의뢰를 받음
                break;
            case Place.Wheel:
                if (!WheelBusy && grinder.BeginHelp(ores.Loan)) PutSword(Sword.Wheel);
                break;
            case Place.Delivery:
                if (!trade.DeliverHelp()) break;
                _sword = Sword.None;
                Ordered = false;
                _leaving = true;
                break;
        }
        ShowHands();
    }

    /// <summary>손동작을 마친 뒤.</summary>
    void Next()
    {
        if (_sword == Sword.Wheel) _state = State.Grind;
        else if (_goal == Place.Desk && !_leaving && _sword == Sword.None) Pause();   // 플레이어가 게시판을 보는 중
        else Advance();
    }

    void Grind()
    {
        bool on = !walker.Attending;
        grinder.Help(on ? grindPercentPerSecond / 100f : 0f);
        if (!on) return;
        walker.Work(HandleStep.BenchGrab, grinder.AxlePoint);
        bool spent = stamina.Spend(Time.deltaTime);
        if (!spent && !Ground) return;
        LiftFromWheel();
        Advance();
    }

    void LiftFromWheel()
    {
        grinder.EndHelp();
        _state = State.Pause;
        PutSword(Sword.Hand);
        Occupy(false);
        ShowHands();
    }

    /// <summary>검이 있는 곳을 바꾼다. 손에 든 동안은 실제 검을 숨기고 그림으로 보인다.</summary>
    void PutSword(Sword at)
    {
        _sword = at;
        var body = ores.Loan.transform;
        if (at == Sword.Rack) body.SetPositionAndRotation(swordRest.position, swordRest.rotation);
        body.gameObject.SetActive(at != Sword.Hand);
        drops.Knock(DropKind.Blade, at == Sword.Hand ? walker.Feet + Vector3.up : body.position, swordVolume);
    }

    void ShowHands()
    {
        tongs.SetActive(!_tools);
        hammer.SetActive(!_tools);
        hands.Show(_sword == Sword.Hand ? _picture : null, _tools ? hammerPicture : null, _tools ? tongsPicture : null);
    }

    /// <summary>받침에 나온 손님 검을 조수 그림과 같은 배율로 찍어 손에 든 그림으로 쓴다.</summary>
    void Portray()
    {
        var body = ores.Loan.transform;
        if (!PreviewMath.LocalBounds(body, body, out var size)) return;
        if (_picture) { _picture.Release(); Destroy(_picture); }
        _picture = new RenderTexture(Mathf.CeilToInt(size.size.z * PixelsPerMeter), Mathf.CeilToInt(size.size.x * 1.1f * PixelsPerMeter), 24, RenderTextureFormat.ARGB32) { name = "AssistantSword", filterMode = FilterMode.Point };
        SwordPortrait.Render(desk.HelperOrder.sword, _picture);
    }

    /// <summary>연마대를 차지하거나 비운다.</summary>
    void Occupy(bool on) => grinder.Station.Occupied = grinderProp.InUse = on;

    void Rest()
    {
        stamina.Settle();
        walker.Hold(walker.Viewer.position);   // 얼굴이 보이게 플레이어 쪽으로
        MarkTrip();
        _state = State.Rest;
    }

    void Pause()
    {
        Occupy(false);
        if (stamina.Resting) stamina.Settle();   // 거치대까지 못 가면 그 자리에서 쉼
        walker.Hold(null);
        MarkTrip();
        _wait = retrySeconds;
        _state = State.Pause;
    }

    void Finish()
    {
        Occupy(false);
        rack.InUse = false;
        Ordered = false;
        _state = State.Wait;
        walker.Resume();
    }

    void OnDestroy() { if (_picture) { _picture.Release(); Destroy(_picture); } }
}
