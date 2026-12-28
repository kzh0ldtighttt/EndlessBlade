using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>재련실 배치: 옮길 수 있는 설비 목록, 놓을 수 있는지 판정, 확정(이동·NavMesh·저장), 시작할 때 저장한 배치 복원.
/// 놓을 수 있음 = 벽·기둥·창구·다른 설비·사람과 겹치지 않고, 옮긴 뒤에도 모든 작업 자리와 창구 앞까지 걸어갈 수 있음.</summary>
[DefaultExecutionOrder(-90)]
public class RoomLayout : MonoBehaviour
{
    [SerializeField] PlaceableProp[] props;
    [Tooltip("움직이지 않는 장애물(벽·기둥·창구 몸체)")]
    [SerializeField] MeshRenderer[] obstacles;
    [Tooltip("늘 걸어갈 수 있어야 하는 자리(창구 앞)")]
    [SerializeField] Transform[] keepReachable;
    [SerializeField] PropCargo cargo;
    [SerializeField] NavMeshSurface surface;
    [SerializeField] PlayerRig player;
    [SerializeField] AssistantWalker assistant;
    [Tooltip("방 바닥 범위(x, z, m)")]
    [SerializeField] Rect floor = new Rect(-7.5f, -7f, 15f, 11.2f);
    [Tooltip("걷는 데 필요한 반폭(m, NavMesh 에이전트 반지름과 같게)")]
    [SerializeField, Min(0.05f)] float walkRadius = 0.2f;
    [Tooltip("설비가 사람 몸 가운데에서 떨어질 거리(m)")]
    [SerializeField, Min(0.05f)] float personRadius = 0.32f;
    [Tooltip("작업 자리와 걸을 수 있는 바닥 사이 허용 거리(m)")]
    [SerializeField, Min(0.05f)] float slack = 0.15f;

    WalkGrid _grid;
    Footprint[] _walls;
    NavMeshPath _path;

    void Awake()
    {
        _path = new NavMeshPath();
        _grid = new WalkGrid(floor, 0.1f);
        _walls = new Footprint[obstacles.Length];
        for (int i = 0; i < obstacles.Length; i++) _grid.BlockFixed(_walls[i] = Outline(obstacles[i]), walkRadius);
    }

    // shortcut: 저장값은 확정할 때 검사한 것이라 다시 검사하지 않음. 씬 기본 배치나 벽을 바꾸는 업데이트를 내면 여기서 CanPlace로 거를 것
    void Start()
    {
        bool moved = false;
        foreach (var p in props)
        {
            if (!PropLayoutStore.TryLoad(p.Id, out var at, out float yaw)) continue;
            var pose = new Pose(new Vector3(at.x, p.Pose.position.y, at.y), Quaternion.Euler(0f, yaw, 0f));
            if (OnUnmoved(p, pose)) continue;   // 저장한 뒤 업데이트로 새 설비가 생긴 자리: 이 설비는 기본 자리에 둠
            Move(p, pose);
            moved = true;
        }
        if (moved) surface.BuildNavMesh();
    }

    /// <summary>prop을 pose에 두면 옮긴 적 없는(기본 자리) 다른 설비와 겹침.</summary>
    bool OnUnmoved(PlaceableProp prop, Pose pose)
    {
        var body = prop.FootprintAt(pose);
        foreach (var p in props) if (p != prop && !PropLayoutStore.TryLoad(p.Id, out _, out _) && body.Overlaps(p.FootprintAt(p.Pose))) return true;
        return false;
    }

    /// <summary>판정 콜라이더의 설비(없으면 null).</summary>
    public PlaceableProp Find(Collider touch)
    {
        if (touch) foreach (var p in props) if (p.Touch == touch) return p;
        return null;
    }

    /// <summary>prop을 pose에 놓을 수 있음(할당 없음, 미리보기 중 계속 부름).</summary>
    public bool CanPlace(PlaceableProp prop, Pose pose)
    {
        var body = prop.FootprintAt(pose);
        var feet = BodyBlock.Flat(player.transform.position);
        if (body.Near(feet, personRadius) || (assistant && assistant.isActiveAndEnabled && body.Near(BodyBlock.Flat(assistant.Feet), personRadius))) return false;
        foreach (var w in _walls) if (body.Overlaps(w)) return false;
        if (cargo.Blocked(body)) return false;
        _grid.Begin();
        _grid.Block(body, walkRadius);
        foreach (var p in props)
        {
            if (p == prop) continue;
            var other = p.FootprintAt(p.Pose);
            if (body.Overlaps(other)) return false;
            _grid.Block(other, walkRadius);
        }
        _grid.Flood(feet, personRadius * 2f);
        foreach (var t in keepReachable) if (!_grid.Reached(BodyBlock.Flat(t.position), slack)) return false;
        var move = new RigidMove(prop.Pose, pose);
        foreach (var p in props) if (!Reachable(p, p == prop ? move : (RigidMove?)null)) return false;
        return true;
    }

    /// <summary>놓을 수 있으면 실제로 옮기고 NavMesh를 다시 만든 뒤 저장한다. 안 되면 배치·저장값 모두 그대로 두고 false.</summary>
    public bool Place(PlaceableProp prop, Pose pose)
    {
        if (!CanPlace(prop, pose)) return false;
        var before = prop.Pose;
        Move(prop, pose);
        surface.BuildNavMesh();
        if (!Walkable())   // 칸 계산과 실제 NavMesh가 다르면 되돌림
        {
            Move(prop, before);
            surface.BuildNavMesh();
            return false;
        }
        PropLayoutStore.Save(prop.Id, new Vector2(pose.position.x, pose.position.z), pose.rotation.eulerAngles.y);
        return true;
    }

    void Move(PlaceableProp prop, Pose pose) => cargo.Carry(prop.Station, prop.MoveTo(pose));

    bool Reachable(PlaceableProp prop, RigidMove? move)
    {
        bool any = false;
        foreach (var t in prop.Access)
        {
            bool ok = _grid.Reached(BodyBlock.Flat(move is RigidMove m ? m.Point(t.position) : t.position), slack);
            if (!ok && !prop.AnyAccess) return false;
            any |= ok;
        }
        return any || prop.Access.Length == 0;
    }

    /// <summary>지금 NavMesh로 모든 작업 자리와 창구 앞까지 갈 수 있음.</summary>
    public bool Walkable()
    {
        foreach (var t in keepReachable) if (!PathTo(t)) return false;
        foreach (var p in props)
        {
            bool any = p.Access.Length == 0;
            foreach (var t in p.Access)
            {
                bool ok = PathTo(t);
                if (!ok && !p.AnyAccess) return false;
                any |= ok;
            }
            if (!any) return false;
        }
        return true;
    }

    bool PathTo(Transform t) =>
        NavMesh.SamplePosition(player.transform.position, out var from, personRadius * 2f, NavMesh.AllAreas) &&
        NavMesh.SamplePosition(t.position, out var to, slack, NavMesh.AllAreas) &&
        NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;

    static Footprint Outline(MeshRenderer r)
    {
        var t = r.transform;
        var b = r.localBounds;
        var size = Vector3.Scale(b.size, t.lossyScale);
        var c = t.TransformPoint(b.center);
        return new Footprint(new Vector2(c.x, c.z), new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.z)) * 0.5f, t.eulerAngles.y);
    }
}
