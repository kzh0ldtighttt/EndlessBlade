using UnityEngine;
using UnityEngine.AI;

/// <summary>대장간 구석의 2D 조수(이 오브젝트 = 이동 구역 가운데, +z = 방 안쪽). 두께 1cm 흰 판(등신대) 앞면에 그림, 뒷면에 뒷모습을 붙여
/// 구역 안에서 걷기·대기를 무작위 시간으로 되풀이한다(8방향, 길 전체가 내비메시 위인 곳만). 플레이어가 가까우면 멈춰 대기한다(WanderSchedule).
/// 판은 걷는 방향에 맞춰 짧게 돌고 멈춘 동안은 그대로다. 걷는 동안엔 실제 이동 방향(몸 충돌로 비켜 가는 방향 포함)과 플레이어 쪽을 매 프레임 다시 보고,
/// 앞뒤 ↔ 옆 그림이 경계를 sideKeep 넘게 바뀔 때만 판을 돌린다(구간 도중 상대 각도가 바뀌어도 판 모서리만 보이며 걷지 않음).
/// 줍기·들기·놓기 그림(AssistantCarrySet)은 Work로 부르거나 파츠를 든 동안 쓴다.
/// 다른 행동(구경·메롱·볼 꼬집기)은 TravelTo(구역 밖도 NavMesh 경로로, 속도 배율)·Hold(그 자리에 서서 한 점을 봄)·Resume(배회로, 구역 밖이면 먼저 돌아옴)으로 부린다.</summary>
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
    [Tooltip("이동 구역의 절반 크기(m: 좌우, 앞뒤)")]
    [SerializeField] Vector2 halfSize = new Vector2(0.7f, 0.7f);
    [Tooltip("한 번에 걷는 거리(m, 최소·최대)")]
    [SerializeField] Vector2 stepRange = new Vector2(0.4f, 1f);
    [SerializeField, Min(0.05f)] float speed = 0.65f;
    [Tooltip("걸음을 시작할 때 판이 도는 속도(도/초)")]
    [SerializeField, Min(10f)] float turnSpeed = 540f;
    [Tooltip("걷는 도중 앞뒤 ↔ 옆 그림을 바꾸기 전에 경계(45°)를 더 넘어야 하는 각도(도). 클수록 덜 바뀌고 판이 더 비스듬히 보임")]
    [SerializeField, Range(0f, 30f)] float sideKeep = 10f;

    [Header("걷기·대기")]
    [Tooltip("한 번 걷는 시간(초, 최소·최대)")]
    [SerializeField] Vector2 walkSeconds = new Vector2(2f, 5f);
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
    NavMeshPath _path;
    Mode _mode;
    int _cornerCount, _corner;
    float _speedScale = 1f;
    bool _homing, _hasLook, _faceViewer, _watchArrive;   // _faceViewer: 서 있는 동안 계속 플레이어 쪽으로 몸만 돌림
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
    public bool Idle => _mode == Mode.Wander && !_schedule.Walking && _at == _to;
    public bool Traveling => _mode == Mode.Travel;
    public bool Holding => _mode == Mode.Hold;
    /// <summary>지금 이동 속도(m/s, 검증용).</summary>
    public float CurrentSpeed => speed * (_mode == Mode.Travel ? _speedScale : 1f);
    public float BaseSpeed => speed;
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
        Draw(false);
    }

    void NewTrip()
    {
        Trip++;
        _work = null;
    }

    /// <summary>NavMesh 경로로 world까지 speedScale배 속도로 걸어가 멈춘다(도착하면 Hold, lookAt이 있으면 앞면이 그 점을 봄). 끝까지 가는 경로가 없으면 false(지금 행동 그대로).</summary>
    public bool TravelTo(Vector3 world, float speedScale, Vector3? lookAt) => TravelTo(world, speedScale, lookAt, false);

    /// <summary>faceViewer = 도착한 뒤 발은 그대로 두고 몸만 돌려 계속 플레이어에게 앞면을 보임(구경).</summary>
    public bool TravelTo(Vector3 world, float speedScale, Vector3? lookAt, bool faceViewer)
    {
        if (!NavMesh.SamplePosition(world, out var hit, 0.3f, NavMesh.AllAreas)) return false;
        if (!NavMesh.CalculatePath(Feet, hit.position, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete) return false;
        _cornerCount = _path.GetCornersNonAlloc(_corners);
        if (_cornerCount < 1) return false;
        _corner = 0;
        NewTrip();
        _speedScale = speedScale;
        _hasLook = lookAt.HasValue;
        if (_hasLook) _look = lookAt.Value;
        _homing = false;
        _faceViewer = false;
        _watchArrive = faceViewer;
        _mode = Mode.Travel;
        BeginSegment();
        return true;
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

    /// <summary>배회로 돌아간다. 구역 밖이면 구역 가운데까지 먼저 걸어온다.</summary>
    public void Resume()
    {
        NewTrip();
        _speedScale = 1f;
        _faceViewer = false;
        if (Inside(_at) || !TravelTo(transform.position, 1f, null)) { _mode = Mode.Wander; _to = _at; _schedule.Rest(); return; }
        _homing = true;
    }

    void Awake()
    {
        _sprites = new AssistantSprites(picture, backPicture, edges);
        _path = new NavMeshPath();
        _clear = to => !NavMesh.Raycast(World(_at), World(to), out _, NavMesh.AllAreas);
        _schedule = new WanderSchedule(walkSeconds, idleSeconds, nearDistance, farDistance, _rng);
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
        return true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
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
        if (_at != before) Face(World(_at) - World(before));   // 실제 이동 방향·지금 보는 쪽으로 그림·판 방향 다시 고름
        Draw(_at != before);
    }

    void Draw(bool moved)
    {
        bool backSeen = Vector3.Dot(card.forward, viewer.position - card.position) > 0f;   // 앞면 그림 = 판 -z 쪽 → 카메라가 +z 쪽이면 뒷모습이 보임
        float cycle = _walked / strideMeters;
        bool loaded = parts && parts.Count > 0;
        if (carry && !IsJwg && (loaded || _work.HasValue))
        {
            if (_work.HasValue) Face(_workAt - World(_at));
            var step = _work ?? HandleStep.Stand;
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
        _schedule.Tick(dt, toViewer.magnitude);
        if (!_schedule.Walking) _to = _at;   // 가까이 오면 걷던 중에도 그 자리에서 멈춤
        else if (_at == _to && !NextStep()) _schedule.Rest();
    }

    void BeginSegment()
    {
        _to = Local(_corners[_corner]);
        if (_to != _at) Face(World(_to) - World(_at));
    }

    void Arrive()
    {
        if (_homing) { _homing = false; _mode = Mode.Wander; _schedule.Rest(); return; }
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

    bool Inside(Vector2 local) => Mathf.Abs(local.x) <= halfSize.x && Mathf.Abs(local.y) <= halfSize.y;

    Vector2 Local(Vector3 world)
    {
        var p = transform.InverseTransformPoint(world);
        return new Vector2(p.x, p.z);
    }

    bool NextStep()
    {
        if (!WalkPlan.TryNext(_at, halfSize, Mathf.Lerp(stepRange.x, stepRange.y, (float)_rng.NextDouble()), _rng, _clear, out _to)) return false;
        Face(World(_to) - World(_at));
        return true;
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

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(halfSize.x * 2f, 0.02f, halfSize.y * 2f));
    }
}
