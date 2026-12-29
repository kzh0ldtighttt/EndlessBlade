using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>조수의 조립대 정리: 플레이어가 시키면(Order) 바닥이나 설비 위에 놓인 가드·핸들·보석을 가까운 것부터 주워 조립대 트레이에 되돌려 놓는다. 값은 치르지 않는다(유료 보충은 AssistantRestock).
/// 하던 행동은 끊지 않고 마친 뒤에 간다. 플레이어가 먼저 집었거나, 갈 수 없거나, 트레이에 자리가 없는 파츠는 건너뛴다. 도중에 그만두거나 자리가 없어지면 든 것을 발치에 도로 내려놓는다.
/// 파츠는 손이 닿는 순간에만 옮긴다(바닥 → 손은 Floor.Claim, 손 → 트레이는 Shelf.Return). 드는 동안 실제 파츠는 숨기고 AssistantParts가 그림으로 보인다.</summary>
[DefaultExecutionOrder(10)]   // 도착한 프레임에 바로 자세를 잡도록 AssistantWalker 다음에
public class AssistantTidy : MonoBehaviour
{
    [SerializeField] AssistantWalker walker;
    [SerializeField] AssistantSound sound;
    [SerializeField] AssemblyBench bench;
    [Tooltip("바닥의 파츠(플레이어와 함께 씀)")]
    [SerializeField] PartCarry parts;
    [Tooltip("도로 내려놓을 빈 자리 찾기")]
    [SerializeField] SetDownSpot setDown;
    [Tooltip("조립대 옆 설 자리(앞에서부터 갈 수 있는 곳)")]
    [SerializeField] Transform[] spots;
    [Tooltip("손에 든 파츠 표시")]
    [SerializeField] AssistantParts hands;
    [SerializeField] HandleTimeline timeline = new HandleTimeline();
    [Tooltip("바닥의 파츠에서 이만큼(m) 떨어져 섬")]
    [SerializeField, Min(0f)] float pickReach = 0.15f;
    [Tooltip("이만큼(초) 제자리면 막힌 것으로 봄")]
    [SerializeField, Min(0.5f)] float stuckSeconds = 5f;

    const float ReachSlack = 1f;   // 파츠와 걸을 수 있는 바닥 사이(설비 위의 것은 곁에 서서 집음)

    enum State { Wait, ToPart, Pick, ToBench, Place }

    readonly List<LoosePart> _carried = new List<LoosePart>();
    readonly HashSet<LoosePart> _skipped = new HashSet<LoosePart>();
    State _state;
    LoosePart _target;
    int _trip;
    float _stuck;
    Vector3 _last, _at;   // _at = 다루는 물건 쪽

    /// <summary>시킨 정리가 남아 있음(다른 행동은 새로 시작하지 않음).</summary>
    public bool Ordered { get; private set; }

    /// <summary>시킬 수 있음: 바닥에 트레이가 받을 수 있는 파츠가 있고, 이미 시키지 않았음.</summary>
    public bool CanOrder
    {
        get
        {
            if (Ordered) return false;
            for (int i = 0; i < parts.Floor.Count; i++) if (HasRoom(parts.Floor[i])) return true;
            return false;
        }
    }

    /// <summary>시킨다. 지금 시킬 수 없으면 false.</summary>
    public bool Order()
    {
        if (!CanOrder) return false;
        _skipped.Clear();
        Ordered = true;
        return true;
    }

    void Update()
    {
        if (!Ordered) return;
        if (_state != State.Wait && walker.Trip != _trip)   // 다른 행동이 조수를 데려감: 다시 한가해지면 이어서
        {
            PutBackAll();
            _state = State.Wait;
            return;
        }
        switch (_state)
        {
            case State.Wait:
                if (walker.Idle) Next();
                return;
            case State.ToPart:
                if (!parts.Floor.Has(_target)) Next();   // 플레이어가 먼저 집음
                else if (walker.Holding) Handle(State.Pick, Footprint.OnFloor(_target.Body.position.y));
                else if (Stuck()) { _skipped.Add(_target); Next(); }
                return;
            case State.Pick:
                if (timeline.Tick(Time.deltaTime) && parts.Floor.Claim(_target)) Lift(_target);
                walker.Work(timeline.Step, _at);
                if (timeline.Done) Next();
                return;
            case State.ToBench:
                if (walker.Holding) Handle(State.Place, false);
                else if (Stuck()) Finish();
                return;
            case State.Place:
                if (timeline.Tick(Time.deltaTime)) Shelve();
                walker.Work(timeline.Step, _at);
                if (timeline.Done) Next();
                return;
        }
    }

    /// <summary>다음 파츠로, 더 들 것이 없으면 조립대로, 든 것도 없으면 끝.</summary>
    void Next()
    {
        while (_carried.Count < PartCarry.Max && Nearest() is LoosePart part)
        {
            var under = part.Body.position;
            under.y = walker.Feet.y;
            if (Footprint.OnFloor(part.Body.position.y)) under = Vector3.MoveTowards(under, walker.Feet, pickReach);
            if (NavMesh.SamplePosition(under, out var hit, ReachSlack, NavMesh.AllAreas) && Go(hit.position, part.Body.position, State.ToPart)) { _target = part; return; }
            _skipped.Add(part);
        }
        if (_carried.Count > 0)
            foreach (var s in spots) if (Go(s.position, bench.Cradle.position, State.ToBench)) return;
        Finish();
    }

    LoosePart Nearest()
    {
        LoosePart best = null;
        float distance = float.MaxValue;
        for (int i = 0; i < parts.Floor.Count; i++)
        {
            var p = parts.Floor[i];
            float d = (p.Body.position - walker.Feet).sqrMagnitude;
            if (d >= distance || _skipped.Contains(p) || !HasRoom(p)) continue;
            best = p;
            distance = d;
        }
        return best;
    }

    /// <summary>이미 든 것까지 놓아도 트레이에 자리가 남음.</summary>
    bool HasRoom(LoosePart part)
    {
        int room = bench.Shelf.Room(part.Part);
        foreach (var c in _carried) if (c.Part == part.Part) room--;
        return room > 0;
    }

    bool Go(Vector3 to, Vector3 at, State state)
    {
        if (!walker.TravelTo(to, 1f, null)) return false;
        _at = at;
        _trip = walker.Trip;
        _state = state;
        _stuck = 0f;
        _last = walker.Feet;
        return true;
    }

    void Handle(State state, bool floor)
    {
        _state = state;
        timeline.Begin(floor);
        walker.Work(timeline.Step, _at);
    }

    bool Stuck()
    {
        _stuck = (walker.Feet - _last).sqrMagnitude > 1e-6f ? 0f : _stuck + Time.deltaTime;
        _last = walker.Feet;
        return _stuck >= stuckSeconds;
    }

    void Lift(LoosePart part)
    {
        part.Body.gameObject.SetActive(false);
        _carried.Add(part);
        hands.Show(_carried);
        sound.Pick(part.Part);
    }

    void Shelve()
    {
        PartDefinition placed = null;
        foreach (var c in _carried)
        {
            if (bench.Shelf.Return(c.Part)) { placed = c.Part; c.Destroy(); }
            else PutBack(c);   // 오는 사이 자리가 참
        }
        _carried.Clear();
        hands.Show(_carried);
        if (placed) sound.Place(placed);   // 한꺼번에 내려놓으므로 한 번
    }

    void Finish()
    {
        PutBackAll();
        Ordered = false;
        _state = State.Wait;
        walker.Resume();
    }

    void PutBackAll()
    {
        if (_carried.Count == 0) return;
        foreach (var c in _carried) PutBack(c);
        _carried.Clear();
        hands.Show(_carried);
    }

    void PutBack(LoosePart part)
    {
        part.Body.gameObject.SetActive(true);
        if (!setDown.RestNear(part.Body, walker.Feet, out var pose)) pose = new Pose(walker.Feet + Vector3.up * part.Size.y * 0.5f, Quaternion.Euler(0f, part.Body.eulerAngles.y, 0f));
        part.Body.SetPositionAndRotation(pose.position, pose.rotation);
        parts.Floor.Add(part);
    }
}
