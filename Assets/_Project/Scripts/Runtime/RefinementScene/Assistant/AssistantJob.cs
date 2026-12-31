using UnityEngine;
using UnityEngine.AI;

/// <summary>조수가 물건을 다루는 일(보충·정리·장작)의 공통 부분: 지시와 자율의 우선순위, 걸어가기, 막힘 판정, 손동작 시작.
/// 조수는 평소 자유롭게 지내며(배회) 틈틈이 스스로 일을 찾고, 플레이어가 시키면(Order) 그 일을 먼저 더 빠른 걸음으로 한 뒤 다시 자유로 돌아간다.
/// 시킨 일은 배회만 끊고, 구경·메롱·볼 꼬집기는 끝난 뒤에 간다. 스스로 하던 일은 다른 지시가 오면 든 것만 마저 놓고 비켜 준다.</summary>
public abstract class AssistantJob : MonoBehaviour
{
    [SerializeField] protected AssistantWalker walker;
    [SerializeField] protected AssistantSound sound;
    [SerializeField] protected HandleTimeline timeline = new HandleTimeline();
    [Tooltip("이만큼(초) 제자리면 막힌 것으로 봄")]
    [SerializeField, Min(0.5f)] float stuckSeconds = 5f;

    AssistantJob[] _jobs;
    AssistantStamina _stamina;
    int _trip;
    float _stuck;
    Vector3 _last, _at;   // _at = 다루는 물건 쪽

    public AssistantWalker Walker => walker;

    /// <summary>플레이어가 시킨 이 일이 남아 있음.</summary>
    public bool Ordered { get; protected set; }
    /// <summary>플레이어가 시킨 일이 무엇이든 남아 있음(구경·메롱은 새로 시작하지 않음).</summary>
    public bool AnyOrder
    {
        get
        {
            foreach (var j in _jobs) if (j.Ordered) return true;
            return false;
        }
    }
    /// <summary>체력이 떨어져 쉬는 중(어떤 일도 새로 시작하지 않음).</summary>
    protected bool Resting => _stamina.Resting;
    /// <summary>지금 메뉴에서 시킬 수 있음.</summary>
    public bool Orderable => CanOrder && !Resting;
    /// <summary>끝날 때까지 다른 행동이 데려가면 안 되는 일.</summary>
    protected virtual bool Binding => false;
    /// <summary>쉬는 중이거나 끼어들면 안 되는 일을 하는 중(구경을 새로 시작하지 않음).</summary>
    public bool Bound
    {
        get
        {
            foreach (var j in _jobs) if (j.Binding) return true;
            return Resting;
        }
    }
    /// <summary>시킬 수 있음: 할 것이 있고 이미 시키지 않았음.</summary>
    public abstract bool CanOrder { get; }
    /// <summary>하러 가는 중이거나 하는 중.</summary>
    public abstract bool Running { get; }

    void Awake()
    {
        _jobs = GetComponents<AssistantJob>();
        _stamina = GetComponent<AssistantStamina>();
    }

    /// <summary>시킨다. 지금 시킬 수 없으면 false. 스스로 하던 같은 일이면 이어서 한다.</summary>
    public bool Order()
    {
        if (!Orderable) return false;
        Ordered = true;
        Hurry();
        OnOrdered();
        return true;
    }

    protected virtual void OnOrdered() { }

    /// <summary>시킨 일을 모두 거두고 자유롭게 둔다. 하던 일은 스스로 하는 일로 이어진다.</summary>
    public void FreeAll()
    {
        foreach (var j in _jobs)
        {
            j.Ordered = false;
            j.Hurry();
        }
    }

    float Pace => Ordered ? walker.OrderPace : 1f;
    void Hurry() { if (Running && !Taken) walker.SetPace(Pace); }

    /// <summary>지금 일을 시작해도 됨.</summary>
    protected bool MayStart => !Resting && (Ordered ? walker.Wandering : walker.Idle && !AnyOrder);
    /// <summary>스스로 하던 일인데 다른 지시가 들어옴.</summary>
    protected bool Yielding => !Ordered && AnyOrder;
    /// <summary>다른 행동이 조수를 데려감(이동은 그쪽이 맡음).</summary>
    protected bool Taken => walker.Trip != _trip;

    protected bool Go(Vector3 to, Vector3 at)
    {
        if (!walker.TravelTo(to, Pace, null)) return false;
        _at = at;
        _trip = walker.Trip;
        _stuck = 0f;
        _last = walker.Feet;
        return true;
    }

    /// <summary>walker.Hold를 직접 부른 뒤: 그 자리에 선 것도 이 일의 행동으로 본다(Taken이 아님).</summary>
    protected void MarkTrip() => _trip = walker.Trip;

    const float ReachSlack = 1f;   // 물건과 걸을 수 있는 바닥 사이(설비 위의 것은 곁에 서서 집음)

    /// <summary>at에 놓인 물건 곁(바닥의 것이면 gap만큼 앞)으로 떠난다. 갈 수 없으면 false.</summary>
    protected bool GoBeside(Vector3 at, float gap)
    {
        var under = new Vector3(at.x, walker.Feet.y, at.z);
        if (Footprint.OnFloor(at.y)) under = Vector3.MoveTowards(under, walker.Feet, gap);
        return NavMesh.SamplePosition(under, out var hit, ReachSlack, NavMesh.AllAreas) && Go(hit.position, at);
    }

    protected void Handle(bool floor)
    {
        timeline.Begin(floor);
        walker.Work(timeline.Step, _at);
    }

    /// <summary>손동작을 이어 간다. 이번에 손이 물건에 닿았으면 true.</summary>
    protected bool Touching() => timeline.Tick(walker.Attending ? 0f : Time.deltaTime);   // 말을 거는 동안은 손동작도 멈춤

    protected void ShowHandling() => walker.Work(timeline.Step, _at);

    protected bool Stuck()
    {
        if (walker.Attending) return false;
        _stuck = (walker.Feet - _last).sqrMagnitude > 1e-6f ? 0f : _stuck + Time.deltaTime;
        _last = walker.Feet;
        return _stuck >= stuckSeconds;
    }
}
