using UnityEngine;

/// <summary>조수의 도구 정리: 바닥이나 설비 위에 놓인 채 leftSeconds 동안 그대로인 집게·망치를 하나씩 집어 도구 거치대의 원래 자리에 걸어 둔다. 시키는 일이 아니라 한가할 때 스스로만 한다.
/// 손이 닿기 전에 플레이어가 집으면 그만두고, 나르는 중에 다른 지시가 오거나 거치대에 갈 수 없으면 발치의 빈 자리에 내려놓는다(시간은 처음부터 다시 셈).
/// 도구는 손이 닿는 순간에만 옮긴다(IHandTool). 드는 동안 실제 도구는 숨기고 AssistantParts가 그림으로 보인다.</summary>
[DefaultExecutionOrder(110)]   // 도구 리그(100)가 자세를 정한 뒤에 가만히 있는지 봄
public class AssistantTools : AssistantJob
{
    [SerializeField] ForgingMotions motions;
    [Tooltip("플레이어가 작업 전에 설비 위를 치우는 중인지 확인")]
    [SerializeField] StationClear clearing;
    [Tooltip("도로 내려놓을 빈 자리 찾기")]
    [SerializeField] SetDownSpot setDown;
    [Tooltip("거치대·바닥에 닿는 소리")]
    [SerializeField] DropImpact drops;
    [Tooltip("도구 거치대 앞 설 자리(거치대 자식, 앞에서부터 갈 수 있는 곳)")]
    [SerializeField] Transform[] spots;
    [Tooltip("손에 든 도구 표시")]
    [SerializeField] AssistantParts hands;
    [Tooltip("손에 든 도구 그림(조수 그림과 같은 배율)")]
    [SerializeField] Texture2D tongsPicture, hammerPicture;
    [Tooltip("이만큼(초) 그대로 놓여 있으면 치움(도구마다 따로 셈)")]
    [SerializeField, Min(1f)] float leftSeconds = 20f;
    [Tooltip("바닥의 도구에서 이만큼(m) 떨어져 섬")]
    [SerializeField, Min(0f)] float pickReach = 0.15f;
    [Tooltip("거치대에 거는 소리 크기(떨어뜨리는 소리 대비)")]
    [SerializeField, Range(0f, 1f)] float stowVolume = 0.5f;

    const float Moved = 0.05f;   // 거치대가 이만큼 옮겨졌으면 다시 찾아감

    enum State { Wait, ToTool, Pick, ToRack, Place }

    sealed class Tool
    {
        public IHandTool rig;
        public DropKind kind;
        public Texture2D picture;
        public LeftTimer left;
    }

    Tool[] _tools;
    Tool _target;
    bool _carrying;
    State _state;
    Transform _spot;
    Vector3 _spotAt;   // 거치대로 떠날 때 설 자리

    public override bool Running => _state != State.Wait;
    public override bool CanOrder => false;

    void Start() => _tools = new[]
    {
        new Tool { rig = motions.Tongs, kind = DropKind.Tongs, picture = tongsPicture },
        new Tool { rig = motions.Hammer, kind = DropKind.Hammer, picture = hammerPicture },
    };

    void Update()
    {
        foreach (var t in _tools) t.left.Tick(t.rig.Dropped && !motions.Reaching(t.rig) && !clearing.Moving(t.rig.transform), t.rig.transform.position, Time.deltaTime);
        if (Running && Taken) { LayDown(); _state = State.Wait; return; }
        switch (_state)
        {
            case State.Wait:
                if (!MayStart) return;
                foreach (var t in _tools) if (Neglected(t) && ToTool(t)) return;
                return;
            case State.ToTool:
                if (!Neglected(_target) || Yielding) Finish();   // 플레이어가 먼저 집었거나 자리가 바뀜
                else if (walker.Holding) Begin(State.Pick, Footprint.OnFloor(_target.rig.Touch.bounds.center.y));
                else if (Stuck()) { _target.left.Restart(); Finish(); }
                return;
            case State.Pick:
                if (Touching() && Neglected(_target)) Lift();
                ShowHandling();
                if (timeline.Done && (!_carrying || !ToRack())) Finish();
                return;
            case State.ToRack:
                if (Yielding || Stuck()) Finish();
                else if (RackMoved) { if (!ToRack()) Finish(); }
                else if (walker.Holding) Begin(State.Place, false);
                return;
            case State.Place:
                if (_carrying && RackMoved) { if (!ToRack()) Finish(); return; }
                if (Touching()) Stow();
                ShowHandling();
                if (timeline.Done) Finish();
                return;
        }
    }

    bool Neglected(Tool tool) => tool.rig.Dropped && tool.left.Seconds >= leftSeconds;
    bool RackMoved => (_spot.position - _spotAt).sqrMagnitude > Moved * Moved;

    /// <summary>거치대까지 갈 수 있을 때만 집으러 떠난다. 못 가면 시간을 다시 센다.</summary>
    bool ToTool(Tool tool)
    {
        bool open = false;
        foreach (var s in spots) open |= walker.CanReach(s.position);
        if (!open || !GoBeside(tool.rig.Touch.bounds.center, pickReach)) { tool.left.Restart(); return false; }
        _target = tool;
        _state = State.ToTool;
        return true;
    }

    bool ToRack()
    {
        foreach (var s in spots)
        {
            if (!Go(s.position, _target.rig.RestPosition)) continue;
            _spot = s;
            _spotAt = s.position;
            _state = State.ToRack;
            return true;
        }
        return false;
    }

    void Begin(State state, bool floor)
    {
        _state = state;
        Handle(floor);
    }

    void Lift()
    {
        _target.rig.Lend();
        _target.rig.transform.gameObject.SetActive(false);
        Carry(true);
        sound.PickTool();
    }

    void Stow()
    {
        Carry(false);
        _target.rig.transform.gameObject.SetActive(true);
        _target.rig.Stow();
        drops.Knock(_target.kind, _target.rig.RestPosition, stowVolume);
    }

    void Carry(bool on)
    {
        _carrying = on;
        hands.Show(on ? _target.picture : null);
    }

    void Finish()
    {
        LayDown();
        _state = State.Wait;
        walker.Resume();
    }

    /// <summary>든 도구를 발치의 빈 자리에 내려놓는다(플레이어가 다시 집을 수 있음).</summary>
    void LayDown()
    {
        if (!_carrying) return;
        Carry(false);
        var body = _target.rig.transform;
        body.gameObject.SetActive(true);
        if (!setDown.RestNear(body, walker.Feet, out var pose)) pose = SetDownSpot.Lie(body, walker.Feet, body.eulerAngles.y, out _, out _);
        _target.rig.Drop();
        body.SetPositionAndRotation(pose.position, pose.rotation);
        Physics.SyncTransforms();
        drops.Knock(_target.kind, body.position);
    }
}
