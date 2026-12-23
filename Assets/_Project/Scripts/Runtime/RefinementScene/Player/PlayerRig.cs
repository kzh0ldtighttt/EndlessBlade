using UnityEngine;
using UnityEngine.AI;

/// <summary>1인칭 플레이어. 이 오브젝트 = 발 위치·좌우 회전, head = 눈높이 카메라·위아래 회전.
/// 자유 이동은 NavMesh 안에서만 하고, 둘러보기는 손·도구 기준(handFrame)을 두고 카메라만 돌린다.</summary>
public class PlayerRig : MonoBehaviour
{
    [SerializeField] Transform head;
    [Tooltip("WASD 자유 이동 속도(m/초)")]
    [SerializeField, Min(0.1f)] float freeSpeed = 2.2f;
    [Tooltip("화면 높이만큼 드래그했을 때 도는 각도(도)")]
    [SerializeField] float lookDegrees = 150f;
    [Tooltip("위아래 시점 한계(도, 아래가 +)")]
    [SerializeField] Vector2 pitchLimits = new Vector2(-25f, 75f);
    [Header("둘러보기(작업 중 우클릭 드래그)")]
    [Tooltip("손·도구가 따르는 작업 시점(head와 같은 자리). 둘러보기로 카메라만 돌려도 이 기준은 그대로라 손·도구가 제자리에 있다")]
    [SerializeField] Transform handFrame;
    [Tooltip("둘러보기 한계(도): x 좌우, y 위아래")]
    [SerializeField] Vector2 lookLimits = new Vector2(75f, 50f);
    [Tooltip("통과하지 못하는 조수(몸 사이 거리는 AssistantWalker.BlockDistance)")]
    [SerializeField] AssistantWalker assistant;
    [Tooltip("둘러본 시점이 작업 시점으로 돌아오는 시간(초)")]
    [SerializeField, Min(0.05f)] float lookReturnSeconds = 0.25f;

    float _yaw, _pitch;
    bool _lookReturn;
    Vector2 _look, _lookVel;   // 둘러보기: 작업 시점에서 카메라만 더 돈 각도(도: x 오른쪽, y 아래)

    /// <summary>발이 from → to로 옮겨 가는 구간이 조수 몸에 막힘.</summary>
    public bool Blocked(Vector3 from, Vector3 to) =>
        assistant && assistant.isActiveAndEnabled && BodyBlock.Blocks(BodyBlock.Flat(from), BodyBlock.Flat(to), BodyBlock.Flat(assistant.Feet), assistant.BlockDistance);

    void Awake()
    {
        _yaw = transform.eulerAngles.y;
        _pitch = Mathf.DeltaAngle(0f, head.localEulerAngles.x);
        if (handFrame) handFrame.SetLocalPositionAndRotation(head.localPosition, head.localRotation);
    }

    /// <summary>손·도구 기준(작업 시점)은 그대로 두고 카메라만 돌려 둘러본다(드래그 픽셀).</summary>
    public void LookAround(Vector2 deltaPixels) => LookAroundBy(deltaPixels * (lookDegrees / Mathf.Max(1, Screen.height)));

    /// <summary>둘러보기를 각도(도: x 오른쪽, y 위)만큼 바로 돌린다.</summary>
    public void LookAroundBy(Vector2 d)
    {
        _lookReturn = false;
        _look = new Vector2(Mathf.Clamp(_look.x + d.x, -lookLimits.x, lookLimits.x), Mathf.Clamp(_look.y - d.y, -lookLimits.y, lookLimits.y));
        Apply();
    }

    /// <summary>둘러본 시점을 작업 시점으로 부드럽게 되돌린다.</summary>
    public void RecenterLook() => _lookReturn = _look != Vector2.zero;

    /// <summary>둘러보기로 카메라가 작업 시점에서 벗어나 있음.</summary>
    public bool LookingAround => _look != Vector2.zero;

    /// <summary>시점을 각도(도: x 오른쪽, y 위)만큼 바로 돌린다.</summary>
    public void Turn(Vector2 degrees)
    {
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
        (_yaw, _pitch) = (gaze.x, gaze.y);
        Apply();
    }

    /// <summary>자유 이동(x 오른쪽, y 앞). 몸은 좌우로만 돌아 있어 위아래를 봐도 바닥과 평행하게 움직이고, NavMesh 밖으로는 가장자리를 따라 미끄러진다.</summary>
    public void Move(Vector2 input)
    {
        if (input == Vector2.zero) return;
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

    void Update()
    {
        if (!_lookReturn) return;
        _look = Vector2.SmoothDamp(_look, Vector2.zero, ref _lookVel, lookReturnSeconds * 0.5f);
        if (_look.sqrMagnitude < 0.01f) { _look = _lookVel = Vector2.zero; _lookReturn = false; }
        Apply();
    }

    (float yaw, float pitch) ViewAngles(Vector3 direction)
    {
        float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        float horizontal = new Vector2(direction.x, direction.z).magnitude;
        float pitch = -Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg;
        return (yaw, Mathf.Clamp(pitch, pitchLimits.x, pitchLimits.y));
    }

    void Apply()
    {
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        var work = Quaternion.Euler(_pitch, 0f, 0f);
        head.localRotation = _look == Vector2.zero ? work : Quaternion.Euler(0f, _look.x, 0f) * Quaternion.Euler(Mathf.Clamp(_pitch + _look.y, -89f, 89f), 0f, 0f);
        if (handFrame) handFrame.localRotation = work;
    }
}
