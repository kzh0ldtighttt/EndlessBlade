using UnityEngine;
using UnityEngine.AI;

/// <summary>대장간 구석의 2D 조수(이 오브젝트 = 이동 구역 가운데, +z = 방 안쪽). 두께 1cm 흰 판(등신대) 앞면에 그림, 뒷면에 뒷모습을 붙여
/// 구역 안에서 걷기·대기를 무작위 시간으로 되풀이한다(8방향, 길 전체가 내비메시 위인 곳만). 플레이어가 가까우면 멈춰 대기한다(WanderSchedule).
/// 판은 걸음을 시작할 때만 걷는 방향에 맞춰 짧게 돌고 걷는 동안·멈춘 동안은 그대로다(보는 쪽을 따라 돌지 않음).</summary>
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
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;

    [Header("이동")]
    [Tooltip("이동 구역의 절반 크기(m: 좌우, 앞뒤)")]
    [SerializeField] Vector2 halfSize = new Vector2(0.7f, 0.7f);
    [Tooltip("한 번에 걷는 거리(m, 최소·최대)")]
    [SerializeField] Vector2 stepRange = new Vector2(0.4f, 1f);
    [SerializeField, Min(0.05f)] float speed = 0.5f;
    [Tooltip("걸음을 시작할 때 판이 도는 속도(도/초)")]
    [SerializeField, Min(10f)] float turnSpeed = 540f;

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

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    readonly System.Random _rng = new System.Random();
    MaterialPropertyBlock _block;
    System.Func<Vector2, bool> _clear;
    WanderSchedule _schedule;
    Vector2 _at, _to;
    Texture2D[] _frames, _masks;
    Texture2D _shownFront, _shownBack;
    Quaternion _facing;
    float _walked;

    public bool Walking => _schedule.Walking;
    public bool PlayerNear => _schedule.PlayerNear;

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        _clear = to => !NavMesh.Raycast(World(_at), World(to), out _, NavMesh.AllAreas);
        _schedule = new WanderSchedule(walkSeconds, idleSeconds, nearDistance, farDistance, _rng);
        _frames = front;
        _masks = frontMask;
        _facing = card.rotation;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var toViewer = viewer.position - World(_at);
        toViewer.y = 0f;
        _schedule.Tick(dt, toViewer.magnitude);
        if (!_schedule.Walking) _to = _at;   // 가까이 오면 걷던 중에도 그 자리에서 멈춤
        else if (_at == _to && !NextStep()) _schedule.Rest();
        var before = _at;
        _at = Vector2.MoveTowards(_at, _to, speed * dt);
        _walked += (_at - before).magnitude;
        card.SetPositionAndRotation(World(_at), Quaternion.RotateTowards(card.rotation, _facing, turnSpeed * dt));
        if (_at != before)
        {
            float cycle = _walked / strideMeters;
            int i = (int)(cycle * _frames.Length) % _frames.Length;
            Show(_frames[i], _masks[i], back[(int)(cycle * back.Length) % back.Length]);
            face.Show(-1);
        }
        else
        {
            int i = (int)(Time.time / idleFrameSeconds) % idle.Length;
            Show(idle[i], idleMask[i], back[0]);
            face.Show(i);
        }
    }

    bool NextStep()
    {
        if (!WalkPlan.TryNext(_at, halfSize, Mathf.Lerp(stepRange.x, stepRange.y, (float)_rng.NextDouble()), _rng, _clear, out _to)) return false;
        var step = World(_to) - World(_at);
        var toViewer = viewer.position - World(_at);
        var move = new Vector2(step.x, step.z);
        var seen = new Vector2(toViewer.x, toViewer.z);
        var side = WalkPlan.SideSeen(move, seen);
        switch (side)
        {
            case WalkSide.Left: _frames = left; _masks = leftMask; break;
            case WalkSide.Right: _frames = right; _masks = rightMask; break;
            default: _frames = front; _masks = frontMask; break;   // 뒤로 걸으면 판 앞면이 걷는 쪽 → 보는 쪽엔 뒷모습
        }
        var faceTo = WalkPlan.FrontFacing(move, seen, side);
        _facing = Quaternion.LookRotation(new Vector3(-faceTo.x, 0f, -faceTo.y));   // 앞면 그림은 판의 -z 쪽
        return true;
    }

    void Show(Texture2D frontFrame, Texture2D mask, Texture2D backFrame)
    {
        if (frontFrame == _shownFront && backFrame == _shownBack) return;
        if (frontFrame != _shownFront)
        {
            _block.SetTexture(BaseMap, frontFrame);
            picture.SetPropertyBlock(_block);
            _block.SetTexture(BaseMap, mask);
            foreach (var edge in edges) edge.SetPropertyBlock(_block);
        }
        if (backFrame != _shownBack)
        {
            _block.SetTexture(BaseMap, backFrame);
            backPicture.SetPropertyBlock(_block);
        }
        _shownFront = frontFrame;
        _shownBack = backFrame;
    }

    Vector3 World(Vector2 local) => transform.TransformPoint(new Vector3(local.x, 0f, local.y));

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(halfSize.x * 2f, 0.02f, halfSize.y * 2f));
    }
}
