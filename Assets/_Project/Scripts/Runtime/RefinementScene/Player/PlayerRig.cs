using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>1인칭 플레이어. 이 오브젝트 = 발 위치·좌우 회전, head = 눈높이 카메라·위아래 회전.
/// 작업 지점(stand)으로 NavMesh 경로를 따라가며 목적지를 바라보는 자세까지 함께 보간한다.
/// 자동 바라보기는 방향만 부드럽게 따라가며(걷는 중에도 대상 유지), 직접 드래그하면 바로 해제된다.</summary>
public class PlayerRig : MonoBehaviour
{
    const int MaxCorners = 16, MaxPoints = MaxCorners * 8;

    [SerializeField] Transform head;
    [SerializeField, Min(0.1f)] float walkSpeed = 1.6f;
    [Tooltip("WASD 자유 이동 속도(m/초)")]
    [SerializeField, Min(0.1f)] float freeSpeed = 2.2f;
    [Tooltip("화면 높이만큼 드래그했을 때 도는 각도(도)")]
    [SerializeField] float lookDegrees = 150f;
    [Tooltip("위아래 시점 한계(도, 아래가 +)")]
    [SerializeField] Vector2 pitchLimits = new Vector2(-25f, 75f);
    [Tooltip("자동으로 대상을 바라볼 때 방향이 따라붙는 시간(초)")]
    [SerializeField, Min(0.05f)] float focusSeconds = 0.45f;
    [Tooltip("걷는 길의 꺾인 곳을 둥글게 펴는 횟수")]
    [SerializeField, Range(0, 3)] int pathSmoothing = 2;
    [Header("둘러보기(작업 중 우클릭 드래그)")]
    [Tooltip("손·도구가 따르는 작업 시점(head와 같은 자리). 둘러보기로 카메라만 돌려도 이 기준은 그대로라 손·도구가 제자리에 있다")]
    [SerializeField] Transform handFrame;
    [Tooltip("둘러보기 한계(도): x 좌우, y 위아래")]
    [SerializeField] Vector2 lookLimits = new Vector2(75f, 50f);
    [Tooltip("통과하지 못하는 조수(몸 사이 거리는 AssistantWalker.BlockDistance)")]
    [SerializeField] AssistantWalker assistant;
    [Tooltip("둘러본 시점이 작업 시점으로 돌아오는 시간(초)")]
    [SerializeField, Min(0.05f)] float lookReturnSeconds = 0.25f;

    readonly Vector3[] _corners = new Vector3[MaxCorners];
    readonly Vector3[] _path = new Vector3[MaxPoints], _swap = new Vector3[MaxPoints];
    NavMeshPath _nav;
    float _yaw, _pitch, _yawVel, _pitchVel;
    bool _focusing, _turnWhileWalking, _lookReturn;
    Vector3 _focus;
    Vector2 _look, _lookVel;   // 둘러보기: 작업 시점에서 카메라만 더 돈 각도(도: x 오른쪽, y 아래)
    Vector2 _excess, _excessVel;   // _look 가운데 LookWithin 영역을 벗어난 몫(0으로 줄어듦)

    /// <summary>지금 서 있는 작업 지점(걷는 중이거나 처음엔 null).</summary>
    public Transform At { get; private set; }

    /// <summary>발이 from → to로 옮겨 가는 구간이 조수 몸에 막힘.</summary>
    public bool Blocked(Vector3 from, Vector3 to) =>
        assistant && BodyBlock.Blocks(BodyBlock.Flat(from), BodyBlock.Flat(to), BodyBlock.Flat(assistant.Feet), assistant.BlockDistance);
    public bool Walking { get; private set; }

    void Awake()
    {
        _nav = new NavMeshPath();
        _yaw = transform.eulerAngles.y;
        _pitch = Mathf.DeltaAngle(0f, head.localEulerAngles.x);
        if (handFrame) handFrame.SetLocalPositionAndRotation(head.localPosition, head.localRotation);
    }

    /// <summary>손·도구 기준(작업 시점)은 그대로 두고 카메라만 돌려 둘러본다(드래그 픽셀).</summary>
    public void LookAround(Vector2 deltaPixels)
    {
        _lookReturn = false;
        _excess = _excessVel = Vector2.zero;
        var d = deltaPixels * (lookDegrees / Mathf.Max(1, Screen.height));
        _look = new Vector2(Mathf.Clamp(_look.x + d.x, -lookLimits.x, lookLimits.x), Mathf.Clamp(_look.y - d.y, -lookLimits.y, lookLimits.y));
        Apply();
    }

    /// <summary>카메라만 각도(도: x 오른쪽, y 위)만큼 돌리되 area 안에서만. 이미 밖이면 튀지 않게 벗어난 몫만 부드럽게 줄여 안으로 돌아온다.</summary>
    public void LookWithin(Vector2 degrees, GazeArea area)
    {
        _lookReturn = false;
        var at = Gaze + _look - _excess;
        var inside = area.Clamp(at);
        if ((inside - at).sqrMagnitude > 0.01f) { _excess += at - inside; at = inside; }
        var step = Vector2.ClampMagnitude(new Vector2(degrees.x, -degrees.y), 90f);   // 프레임이 끊겨 한꺼번에 들어와도 반대쪽 끝으로 넘어가지 않게
        _look = area.Clamp(at + step) - Gaze + _excess;
        Apply();
    }

    /// <summary>둘러본 시점을 작업 시점으로 부드럽게 되돌린다.</summary>
    public void RecenterLook()
    {
        _excess = _excessVel = Vector2.zero;
        _lookReturn = _look != Vector2.zero;
    }

    /// <summary>둘러보기로 카메라가 작업 시점에서 벗어나 있음.</summary>
    public bool LookingAround => _look != Vector2.zero;

    /// <summary>드래그로 시점을 돌린다(걷는 중에도). 자동 바라보기는 해제.</summary>
    public void Look(Vector2 deltaPixels) => Turn(deltaPixels * (lookDegrees / Mathf.Max(1, Screen.height)));

    /// <summary>시점을 각도(도: x 오른쪽, y 위)만큼 바로 돌린다.</summary>
    public void Turn(Vector2 degrees)
    {
        _focusing = false;
        _turnWhileWalking = false;
        _yaw += degrees.x;
        _pitch = Mathf.Clamp(_pitch - degrees.y, pitchLimits.x, pitchLimits.y);
        Apply();
    }

    /// <summary>지금 시선(도: x 좌우, y 위아래, 아래가 +).</summary>
    public Vector2 Gaze => new Vector2(_yaw, _pitch);

    /// <summary>발에서 눈까지(월드).</summary>
    public Vector3 EyeOffset => head.position - transform.position;

    /// <summary>발이 feet에 있을 때 point를 바라보는 시선.</summary>
    public Vector2 GazeFrom(Vector3 feet, Vector3 point)
    {
        var (yaw, pitch) = ViewAngles(point - feet - EyeOffset);
        return new Vector2(yaw, pitch);
    }

    /// <summary>선 자리에서 point를 바라보는 시선.</summary>
    public Vector2 GazeAt(Vector3 point)
    {
        var (yaw, pitch) = ViewAngles(point - head.position);
        return new Vector2(yaw, pitch);
    }

    public void Face(Vector2 gaze)
    {
        _focusing = false;
        (_yaw, _pitch) = (gaze.x, gaze.y);
        Apply();
    }

    /// <summary>자유 이동(x 오른쪽, y 앞). 몸은 좌우로만 돌아 있어 위아래를 봐도 바닥과 평행하게 움직이고, NavMesh 밖으로는 가장자리를 따라 미끄러진다.</summary>
    public void Move(Vector2 input)
    {
        if (input == Vector2.zero) return;
        At = null;
        var from = transform.position;
        var to = from + transform.rotation * Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f) * (freeSpeed * Time.deltaTime);
        if (Blocked(from, to))   // 조수 둘레를 따라 비켜 감(그것도 막히면 제자리)
        {
            var slid = BodyBlock.Slide(BodyBlock.Flat(from), BodyBlock.Flat(to), BodyBlock.Flat(assistant.Feet), assistant.BlockDistance);
            to = new Vector3(slid.x, from.y, slid.y);
        }
        if (!NavMesh.SamplePosition(to, out var hit, 0.5f, NavMesh.AllAreas)) return;
        to = new Vector3(hit.position.x, from.y, hit.position.z);
        if (!Blocked(from, to)) transform.position = to;
    }

    /// <summary>point 쪽으로 시선만 부드럽게 돌린다. 다음 Focus나 드래그 전까지 그 점을 계속 바라본다.</summary>
    public void Focus(Vector3 point)
    {
        _focus = point;
        _focusing = true;
        _yawVel = _pitchVel = 0f;
    }

    void Update()
    {
        if (_lookReturn)
        {
            _look = Vector2.SmoothDamp(_look, Vector2.zero, ref _lookVel, lookReturnSeconds * 0.5f);
            if (_look.sqrMagnitude < 0.01f) { _look = _lookVel = Vector2.zero; _lookReturn = false; }
            Apply();
        }
        if (_excess != Vector2.zero)
        {
            var left = Vector2.SmoothDamp(_excess, Vector2.zero, ref _excessVel, lookReturnSeconds * 0.5f);
            if (left.sqrMagnitude < 0.0001f) left = _excessVel = Vector2.zero;
            _look += left - _excess;
            _excess = left;
            Apply();
        }
        if (!_focusing) return;
        var (yaw, pitch) = ViewAngles(_focus - head.position);
        _yaw = Mathf.SmoothDampAngle(_yaw, yaw, ref _yawVel, focusSeconds);
        _pitch = Mathf.SmoothDampAngle(_pitch, pitch, ref _pitchVel, focusSeconds);
        Apply();
    }

    /// <summary>도착 자세까지 같은 진행도로 이동하고 회전한다. 직접 드래그하면 회전만 넘겨준다.</summary>
    public IEnumerator WalkTo(Transform stand, Vector3 target)
    {
        Walking = true;
        At = null;
        _focusing = false;
        _turnWhileWalking = true;
        float startYaw = _yaw, startPitch = _pitch;
        var goal = stand.position;
        goal.y = transform.position.y;
        var eye = goal + Vector3.up * (head.position.y - transform.position.y);
        var (goalYaw, goalPitch) = ViewAngles(target - eye);
        int n = 0;
        if (NavMesh.CalculatePath(transform.position, goal, NavMesh.AllAreas, _nav) && _nav.status == NavMeshPathStatus.PathComplete)
            n = _nav.GetCornersNonAlloc(_corners);
        if (n < 2) n = 2;   // 길을 못 찾으면 곧장
        _corners[0] = transform.position;
        _corners[n - 1] = goal;
        for (int i = 0; i < n; i++) { _corners[i].y = goal.y; _path[i] = _corners[i]; }   // NavMesh 높이 오차로 출렁이지 않게
        for (int k = 0; k < pathSmoothing && n * 2 <= MaxPoints; k++) n = Round(n);
        float total = 0f;
        for (int i = 1; i < n; i++) total += Vector3.Distance(_path[i - 1], _path[i]);
        float seconds = Mathf.Max(0.35f, total / walkSpeed);
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            float s = t * t * (3f - 2f * t);
            var next = Along(n, s * total);
            if (Blocked(transform.position, next)) break;   // 조수가 길을 막으면 그 자리에 멈춤
            transform.position = next;
            if (_turnWhileWalking)
            {
                _yaw = Mathf.LerpAngle(startYaw, goalYaw, s);
                _pitch = Mathf.Lerp(startPitch, goalPitch, s);
                Apply();
            }
            if (t < 1f) yield return null;
        }
        At = transform.position == goal ? stand : null;
        Walking = false;
    }

    (float yaw, float pitch) ViewAngles(Vector3 direction)
    {
        float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        float horizontal = new Vector2(direction.x, direction.z).magnitude;
        float pitch = -Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg;
        return (yaw, Mathf.Clamp(pitch, pitchLimits.x, pitchLimits.y));
    }

    /// <summary>꺾인 점마다 1/4·3/4 지점 두 개로 바꿔 모서리를 깎는다(양 끝은 그대로).</summary>
    int Round(int n)
    {
        int m = 0;
        _swap[m++] = _path[0];
        for (int i = 0; i < n - 1; i++)
        {
            _swap[m++] = Vector3.Lerp(_path[i], _path[i + 1], 0.25f);
            _swap[m++] = Vector3.Lerp(_path[i], _path[i + 1], 0.75f);
        }
        _swap[m++] = _path[n - 1];
        System.Array.Copy(_swap, _path, m);
        return m;
    }

    Vector3 Along(int n, float distance)
    {
        for (int i = 1; i < n; i++)
        {
            float d = Vector3.Distance(_path[i - 1], _path[i]);
            if (distance <= d) return Vector3.Lerp(_path[i - 1], _path[i], d > 1e-5f ? distance / d : 1f);
            distance -= d;
        }
        return _path[n - 1];
    }

    void Apply()
    {
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        var work = Quaternion.Euler(_pitch, 0f, 0f);
        head.localRotation = _look == Vector2.zero ? work : Quaternion.Euler(0f, _look.x, 0f) * Quaternion.Euler(Mathf.Clamp(_pitch + _look.y, -89f, 89f), 0f, 0f);
        if (handFrame) handFrame.localRotation = work;
    }
}
