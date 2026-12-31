using UnityEngine;
using UnityEngine.AI;

/// <summary>대장간의 2D 조수(이 오브젝트 = 처음 서 있는 자리). 두께 1cm 흰 판(등신대) 앞면에 그림, 뒷면에 뒷모습을 붙여
/// 작업실 곳곳의 갈 수 있는 곳을 무작위로 골라 NavMesh 경로로 다녀오고, 도착하면 잠시 쉰다. 플레이어가 가까우면 멈춰 대기한다(WanderSchedule).
/// 작업대 앞(keepClear 둘레)은 목적지로 고르지 않고, 거기 서게 되면 쉬지 않고 비켜난다(플레이어의 작업을 막지 않게).
/// 판은 걷는 방향에 맞춰 짧게 돌고 멈춘 동안은 그대로다. 걷는 동안엔 실제 이동 방향(몸 충돌로 비켜 가는 방향 포함)과 플레이어 쪽을 매 프레임 다시 보고,
/// 앞뒤 ↔ 옆 그림이 경계를 sideKeep 넘게 바뀔 때만 판을 돌린다(구간 도중 상대 각도가 바뀌어도 판 모서리만 보이며 걷지 않음).
/// 줍기·들기·놓기 그림(AssistantCarrySet)은 Work로 부르거나 파츠를 든 동안 쓴다.
/// 다른 행동(구경·메롱·볼 꼬집기)은 TravelTo(NavMesh 경로로, 속도 배율)·Hold(그 자리에 서서 한 점을 봄)·Resume(그 자리에서 배회로)으로 부린다.</summary>
public class AssistantWalker : MonoBehaviour
{
    [Tooltip("움직이는 판(이 오브젝트 자식, 원점 = 발바닥, 앞면 = -z 쪽)")]
    [SerializeField] Transform card;
    [Tooltip("앞면 그림(판의 -z 쪽을 향함)")]
    [SerializeField] MeshRenderer picture;
    [Tooltip("뒷면 그림(+z 쪽을 향함)")]
    [SerializeField] MeshRenderer backPicture;
    [Tooltip("앞뒤 그림 사이의 흰 판 층(두께 단면)")]
    [SerializeField] MeshRenderer[] edges;
    [SerializeField] AssistantFace face;
    [Tooltip("줍기·들기·놓기 그림. 비우면 걷기·대기 그림만 씀")]
    [SerializeField] AssistantCarrySet carry;
    [Tooltip("손에 든 파츠 표시")]
    [SerializeField] AssistantParts parts;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;

    [Header("이동")]
    [Tooltip("기본 속도(m/s): 배회·스스로 하는 일·구경")]
    [SerializeField, Min(0.05f)] float speed = 0.845f;
    [Tooltip("플레이어가 시킨 일을 하러 다니는 속도(m/s)")]
    [SerializeField, Min(0.05f)] float orderSpeed = 0.975f;
    [Tooltip("배회할 때 한 번에 가는 가장 짧은 직선 거리(m)")]
    [SerializeField, Min(0f)] float minTrip = 2f;
    [Tooltip("배회 중 머물지 않을 곳(작업대·창구·화로·보관대의 판정 상자)")]
    [SerializeField] Collider[] keepClear = new Collider[0];
    [Tooltip("keepClear에서 떨어질 거리(m)")]
    [SerializeField, Min(0f)] float clearMargin = 1f;
    [Tooltip("걸음을 시작할 때 판이 도는 속도(도/초)")]
    [SerializeField, Min(10f)] float turnSpeed = 540f;
    [Tooltip("걷는 도중 앞뒤 ↔ 옆 그림을 바꾸기 전에 경계(45°)를 더 넘어야 하는 각도(도). 클수록 덜 바뀌고 판이 더 비스듬히 보임")]
    [SerializeField, Range(0f, 30f)] float sideKeep = 10f;

    [Header("걷기·대기")]
    [Tooltip("한 번 멈춰 있는 시간(초, 최소·최대)")]
    [SerializeField] Vector2 idleSeconds = new Vector2(2f, 6f);
    [Tooltip("플레이어가 이 거리(m, 수평) 안으로 오면 멈춰 대기")]
    [SerializeField, Min(0f)] float nearDistance = 1.3f;
    [Tooltip("플레이어가 이 거리(m) 밖으로 나가면 다시 걷기(near보다 크게)")]
    [SerializeField, Min(0f)] float farDistance = 1.7f;

    [Header("프레임")]
    [Tooltip("걷기 프레임을 한 바퀴 도는 동안 걷는 거리(m)")]
    [SerializeField, Min(0.1f)] float strideMeters = 0.9f;
    [Tooltip("대기 프레임 하나를 보여 주는 시간(초)")]
    [SerializeField, Min(0.05f)] float idleFrameSeconds = 0.6f;
    [SerializeField] Texture2D[] front, back, left, right, idle;
    [Tooltip("흰 판 층에 쓸 실루엣(앞면 프레임과 같은 순서)")]
    [SerializeField] Texture2D[] frontMask, leftMask, rightMask, idleMask;
    [Tooltip("뒤에서 볼 때 흰 판 층에 쓸 뒷모습 실루엣(back과 같은 순서, Mask/WalkRear_*). 비어 있으면 뒤에서 볼 때 흰 판 층을 숨김")]
    [SerializeField] Texture2D[] backMask = new Texture2D[0];
    [Tooltip("멈춰 있을 때 뒷면 그림(대기 뒷모습, idleFrameSeconds마다 번갈아). 비어 있으면 뒷면 걷기 0번 프레임")]
    [SerializeField] Texture2D[] idleBack = new Texture2D[0];
    [Tooltip("뒤에서 볼 때 흰 판 층에 쓸 대기 뒷모습 실루엣(idleBack과 같은 순서, Mask/IdleRear_*)")]
    [SerializeField] Texture2D[] idleBackMask = new Texture2D[0];
    [Tooltip("플레이어와 조수 몸 중심 사이 최소 거리(m) = 조수 몸 반폭 + 플레이어 반폭. 그림 판 두께(1cm)와 별개, 서로 통과하지 않는 범위")]
    [SerializeField, Min(0.1f)] float blockDistance = 0.45f;
    [Tooltip("플레이어(발 위치·좌우 회전 오브젝트)")]
    [SerializeField] Transform player;

    enum Mode { Wander, Travel, Hold }

    readonly System.Random _rng = new System.Random();
    readonly Vector3[] _corners = new Vector3[32];
    NavMeshPath _path, _probe;
    Mode _mode;
    int _cornerCount, _corner;
    float _speedScale = 1f;
    Bounds _room;   // 걸을 수 있는 바닥 전체(배회 목적지를 고르는 범위)
    bool _roaming, _moved, _hasLook, _faceViewer, _watchArrive;   // _faceViewer: 서 있는 동안 계속 플레이어 쪽으로 몸만 돌림
    Vector3 _look;
    AssistantSprites _sprites;
    System.Func<Vector2, bool> _clear;
    WanderSchedule _schedule;
    Vector2 _at, _to;
    Texture2D[] _frames, _masks;
    Quaternion _facing;
    WalkSide _side;
    float _walked;
    HandleStep? _work;   // 물건을 다루는 자세(없으면 걷기·대기)
    Vector3 _workAt;

    public bool IsJwg { get; private set; }

    public bool Walking => _schedule.Walking;
    public bool PlayerNear => _schedule.PlayerNear;
    /// <summary>배회 중 제자리에 서 있음(다른 행동을 시작해도 되는 때).</summary>
    public bool Idle => Wandering && !_schedule.Walking && _at == _to;
    /// <summary>배회 중(걷거나 쉬거나).</summary>
    public bool Wandering => _mode == Mode.Wander && !Attending;
    /// <summary>플레이어가 말을 거는 중: 하던 행동을 그대로 멈추고 선 자리에서 플레이어를 본다. 풀면 이어서 한다.</summary>
    public bool Attending { get; private set; }
    public void Attend(bool on) => Attending = on;
    public bool Traveling => _mode == Mode.Travel;
    public bool Holding => _mode == Mode.Hold;
    /// <summary>지금 이동 속도(m/s, 검증용).</summary>
    public float CurrentSpeed => speed * (_mode == Mode.Travel ? _speedScale : 1f);
    /// <summary>시킨 일을 하러 다닐 때 TravelTo에 줄 속도 배율.</summary>
    public float OrderPace => orderSpeed / speed;
    /// <summary>가던 길의 속도 배율만 바꾼다.</summary>
    public void SetPace(float speedScale) => _speedScale = speedScale;
    public Vector3 Feet => World(_at);
    public Transform Card => card;
    /// <summary>1인칭 카메라(플레이어 위치).</summary>
    public Transform Viewer => viewer;
    public float BlockDistance => blockDistance;

    /// <summary>TravelTo·Hold·Resume이 불릴 때마다 바뀌는 번호(부린 쪽이 자기 이동이 아직 이어지는지 확인).</summary>
    public int Trip { get; private set; }

    /// <summary>선 자리에서 point의 물건을 다루는 자세를 보인다. TravelTo·Hold·Resume 때 저절로 풀린다.</summary>
    public void Work(HandleStep step, Vector3 point)
    {
        _work = step;
        _workAt = point;
        if (IsJwg || !carry) FaceToward(point);
        if (Time.deltaTime > 0f) Draw(false);   // 멈춘 동안은 자세만 기억하고 그림은 재개한 뒤에
    }

    void NewTrip()
    {
        Trip++;
        _work = null;
        _roaming = false;
    }

    /// <summary>NavMesh 경로로 world까지 speedScale배 속도로 걸어가 멈춘다(도착하면 Hold, lookAt이 있으면 앞면이 그 점을 봄). 끝까지 가는 경로가 없으면 false(지금 행동 그대로).</summary>
    public bool TravelTo(Vector3 world, float speedScale, Vector3? lookAt) => TravelTo(world, speedScale, lookAt, false);

    /// <summary>faceViewer = 도착한 뒤 발은 그대로 두고 몸만 돌려 계속 플레이어에게 앞면을 보임(구경).</summary>
    public bool TravelTo(Vector3 world, float speedScale, Vector3? lookAt, bool faceViewer)
    {
        if (!NavMesh.SamplePosition(world, out var hit, 0.3f, NavMesh.AllAreas) || !Plan(hit.position)) return false;
        NewTrip();
        _speedScale = speedScale;
        _hasLook = lookAt.HasValue;
        if (_hasLook) _look = lookAt.Value;
        _faceViewer = false;
        _watchArrive = faceViewer;
        _mode = Mode.Travel;
        BeginSegment();
        return true;
    }

    /// <summary>지금 world까지 끝까지 걸어갈 수 있음(움직이지 않고 확인만. 가던 길은 그대로).</summary>
    public bool CanReach(Vector3 world)
    {
        _probe ??= new NavMeshPath();
        return NavMesh.SamplePosition(world, out var hit, 0.3f, NavMesh.AllAreas) && NavMesh.CalculatePath(Feet, hit.position, NavMesh.AllAreas, _probe) && _probe.status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>바닥 위의 점 to까지 끝까지 가는 경로를 _corners에 담는다. 없으면 false.</summary>
    bool Plan(Vector3 to)
    {
        if (!NavMesh.CalculatePath(Feet, to, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete) return false;
        int count = _path.GetCornersNonAlloc(_corners);
        if (count < 1) return false;
        _cornerCount = count;
        _corner = 0;
        return true;
    }

    /// <summary>설비가 옮겨져 길이 바뀜: 가던 곳까지 다시 찾고, 못 가면 배회로(부린 쪽은 Trip이 바뀐 것을 보고 든 것을 내려놓음).</summary>
    public void Replan()
    {
        if (_mode == Mode.Wander) { _roaming = false; _to = _at; }
        else if (_mode == Mode.Travel) { if (Plan(_corners[_cornerCount - 1])) BeginSegment(); else Resume(); }
    }

    /// <summary>그 자리에 서서 기다린다(faceTo가 있으면 앞면이 그쪽을 봄). Resume 전까지 배회하지 않는다.</summary>
    public void Hold(Vector3? faceTo)
    {
        NewTrip();
        _mode = Mode.Hold;
        _to = _at;
        _faceViewer = false;
        if (faceTo.HasValue) FaceToward(faceTo.Value);
    }

    /// <summary>선 자리에서 배회로 돌아간다.</summary>
    public void Resume()
    {
        NewTrip();
        _speedScale = 1f;
        _faceViewer = false;
        _mode = Mode.Wander;
        _to = _at;
        _schedule.Rest();
    }

    void Awake()
    {
        _sprites = new AssistantSprites(picture, backPicture, edges);
        _path = new NavMeshPath();
        _clear = to => !NavMesh.Raycast(World(_at), World(to), out _, NavMesh.AllAreas);
        _schedule = new WanderSchedule(Vector2.one, idleSeconds, nearDistance, farDistance, _rng);
        _frames = front;
        _masks = frontMask;
        _facing = card.rotation;
    }

    public bool UseJwg(Texture2D[] frames, Texture2D[] masks)
    {
        if (IsJwg) return true;
        if (frames == null || masks == null || frames.Length != 10 || masks.Length != 10) return false;
        for (int i = 0; i < frames.Length; i++)
            if (!frames[i] || !masks[i]) return false;

        front = new[] { frames[0], frames[1] };
        back = new[] { frames[2], frames[3] };
        left = new[] { frames[4], frames[5] };
        right = new[] { frames[6], frames[7] };
        idle = new[] { frames[8] };
        idleBack = new[] { frames[9] };
        frontMask = new[] { masks[0], masks[1] };
        backMask = new[] { masks[2], masks[3] };
        leftMask = new[] { masks[4], masks[5] };
        rightMask = new[] { masks[6], masks[7] };
        idleMask = new[] { masks[8] };
        idleBackMask = new[] { masks[9] };
        _frames = front;
        _masks = frontMask;
        IsJwg = true;
        face.ClearOverride();
        face.Show(-1);
        face.enabled = false;
        Draw(_moved);   // 일시 정지 중에 바꿔도 바로 보이게
        return true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt == 0f) return;   // 일시 정지·감상: 그림·방향·걸음을 그대로 두고 재개하면 이어감
        if (Attending)
        {
            FaceToward(viewer.position);
            card.rotation = Quaternion.RotateTowards(card.rotation, _facing, turnSpeed * dt);
            Draw(false);
            return;
        }
        if (_mode == Mode.Wander) Wander(dt);
        else if (_mode == Mode.Travel && _at == _to)
        {
            if (++_corner < _cornerCount) BeginSegment();
            else Arrive();
        }
        if (_mode == Mode.Hold && _faceViewer) FaceToward(viewer.position);   // 구경 중: 제자리에서 몸만 플레이어 쪽으로(turnSpeed로 부드럽게)
        var before = _at;
        _at = Unblocked(Vector2.MoveTowards(_at, _to, CurrentSpeed * dt));
        _walked += (_at - before).magnitude;
        card.SetPositionAndRotation(World(_at), Quaternion.RotateTowards(card.rotation, _facing, turnSpeed * dt));
        _moved = _at != before;
        if (_moved) Face(World(_at) - World(before));   // 실제 이동 방향·지금 보는 쪽으로 그림·판 방향 다시 고름
        Draw(_moved);
    }

    void Draw(bool moved)
    {
        bool backSeen = Vector3.Dot(card.forward, viewer.position - card.position) > 0f;   // 앞면 그림 = 판 -z 쪽 → 카메라가 +z 쪽이면 뒷모습이 보임
        float cycle = _walked / strideMeters;
        bool loaded = parts && parts.Count > 0;
        if (carry && !IsJwg && (loaded || _work.HasValue))
        {
            bool working = _work.HasValue && !Attending;
            if (working) Face(_workAt - World(_at));
            var step = working ? _work.Value : HandleStep.Stand;
            var seen = carry.Facing(_side);
            var a = moved ? seen.Walk(cycle) : seen.At(step, loaded);
            var z = moved ? carry.rear.Walk(cycle) : carry.rear.At(step, loaded);
            Show(a.picture, a.mask, z.picture, z.mask, backSeen);
            if (loaded) parts.Follow(a.hand);
            face.Show(-1);
            return;
        }
        if (loaded) parts.FollowPlain();
        if (moved)
        {
            int i = (int)(cycle * _frames.Length) % _frames.Length;
            int b = (int)(cycle * back.Length) % back.Length;
            Show(_frames[i], _masks[i], back[b], At(backMask, b), backSeen);
            face.Show(-1);
        }
        else
        {
            int i = (int)(Time.time / idleFrameSeconds) % idle.Length;
            if (idleBack.Length > 0) { int b = (int)(Time.time / idleFrameSeconds) % idleBack.Length; Show(idle[i], idleMask[i], idleBack[b], At(idleBackMask, b), backSeen); }
            else Show(idle[i], idleMask[i], back[0], At(backMask, 0), backSeen);
            if (!IsJwg) face.Show(i);
        }
    }

    void Wander(float dt)
    {
        var toViewer = viewer.position - World(_at);
        toViewer.y = 0f;
        bool inTheWay = Crowds(World(_at));   // 작업대 앞: 쉬지 않고 비켜남
        if (inTheWay && !_schedule.Walking) _schedule.Walk();
        _schedule.Tick(_roaming && _moved ? 0f : dt, inTheWay ? float.MaxValue : toViewer.magnitude);   // 걷기는 시간이 아니라 도착으로 끝남. 1초쯤 막혀 있으면 그만두고 다른 곳으로
        if (!_schedule.Walking) { _roaming = false; _to = _at; return; }   // 가까이 오면 걷던 중에도 그 자리에서 멈춤
        if (!_roaming) { if (!Roam()) _schedule.Rest(); }
        else if (_at == _to)
        {
            if (++_corner < _cornerCount) BeginSegment();
            else { _roaming = false; _schedule.Rest(); }
        }
    }

    /// <summary>작업실 아무 곳이나 골라 걷기 시작한다. 마땅한 곳을 못 찾으면 false.</summary>
    bool Roam()
    {
        if (_room.size == Vector3.zero)
        {
            foreach (var v in NavMesh.CalculateTriangulation().vertices)
                if (_room.size == Vector3.zero && _room.center == Vector3.zero) _room = new Bounds(v, Vector3.one * 0.01f); else _room.Encapsulate(v);
        }
        for (int i = 0; i < 12; i++)
        {
            var p = new Vector3(Mathf.Lerp(_room.min.x, _room.max.x, (float)_rng.NextDouble()), Feet.y, Mathf.Lerp(_room.min.z, _room.max.z, (float)_rng.NextDouble()));
            if ((p - Feet).sqrMagnitude < minTrip * minTrip || Crowds(p) || !NavMesh.SamplePosition(p, out var hit, 0.2f, NavMesh.AllAreas) || !Plan(hit.position)) continue;
            _roaming = true;
            BeginSegment();
            return true;
        }
        return false;
    }

    /// <summary>작업대·창구 앞이라 서 있으면 방해가 되는 자리.</summary>
    bool Crowds(Vector3 p)
    {
        foreach (var c in keepClear)
        {
            var b = c.bounds;
            if (b.SqrDistance(new Vector3(p.x, b.center.y, p.z)) < clearMargin * clearMargin) return true;
        }
        return false;
    }

    void BeginSegment()
    {
        _to = Local(_corners[_corner]);
        if (_to != _at) Face(World(_to) - World(_at));
    }

    void Arrive()
    {
        _mode = Mode.Hold;
        _faceViewer = _watchArrive;
        if (_faceViewer) FaceToward(viewer.position);
        else if (_hasLook) FaceToward(_look);
    }

    /// <summary>이번 걸음이 플레이어 몸에 막히면 둘레를 따라 비켜 가고(NavMesh 위로만), 그것도 안 되면 제자리.</summary>
    Vector2 Unblocked(Vector2 next)
    {
        if (!player || next == _at) return next;
        var p = Local(player.position);
        if (!BodyBlock.Blocks(_at, next, p, blockDistance)) return next;
        var slid = BodyBlock.Slide(_at, next, p, blockDistance);
        return slid != _at && _clear(slid) ? slid : _at;
    }

    /// <summary>앞면이 point를 보게 판을 돌린다(서 있을 때).</summary>
    void FaceToward(Vector3 point)
    {
        var d = point - World(_at);
        d.y = 0f;
        if (d.sqrMagnitude > 1e-6f) _facing = Quaternion.LookRotation(-d);   // 앞면 그림은 판의 -z 쪽
        _frames = front;
        _masks = frontMask;
        _side = WalkSide.Front;
    }

    Vector2 Local(Vector3 world)
    {
        var p = transform.InverseTransformPoint(world);
        return new Vector2(p.x, p.z);
    }

    /// <summary>step 방향으로 걷는 그림(앞·좌·우)과 판 방향을 정한다.</summary>
    void Face(Vector3 step)
    {
        step.y = 0f;
        if (step.sqrMagnitude < 1e-10f) return;
        var toViewer = viewer.position - World(_at);
        var move = new Vector2(step.x, step.z);
        var seen = new Vector2(toViewer.x, toViewer.z);
        var side = _side = WalkPlan.SideSeen(move, seen, _side, sideKeep);
        switch (side)
        {
            case WalkSide.Left: _frames = left; _masks = leftMask; break;
            case WalkSide.Right: _frames = right; _masks = rightMask; break;
            default: _frames = front; _masks = frontMask; break;   // 뒤로 걸으면 판 앞면이 걷는 쪽 → 보는 쪽엔 뒷모습
        }
        var faceTo = WalkPlan.FrontFacing(move, seen, side);
        _facing = Quaternion.LookRotation(new Vector3(-faceTo.x, 0f, -faceTo.y));   // 앞면 그림은 판의 -z 쪽
    }

    /// <summary>흰 판 층(양면)은 보이는 쪽 그림의 실루엣을 쓴다: 앞에서 보면 앞면 프레임 실루엣, 뒤에서 보면 뒷모습 실루엣(없으면 숨김 — 앞모습 실루엣이 뒷모습 둘레로 비치지 않게).</summary>
    void Show(Texture2D frontFrame, Texture2D mask, Texture2D backFrame, Texture2D backEdge, bool backSeen) =>
        _sprites.Show(frontFrame, backFrame, backSeen ? backEdge : mask, backSeen);

    static Texture2D At(Texture2D[] list, int i) => list != null && i < list.Length ? list[i] : null;

    Vector3 World(Vector2 local) => transform.TransformPoint(new Vector3(local.x, 0f, local.y));
}
