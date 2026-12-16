using System.Collections;
using UnityEngine;

/// <summary>왼손 집게(이 오브젝트 = 이동 피벗, 자식: 시각 모델·왼손·터치 콜라이더·집는 점 grip).
/// 작업대에 놓임(Rest) → 카메라 왼쪽 아래에 들림(Carry, 집은 원석이 집게 방향으로 끝을 물린 채 따라옴) → 원석의 잡는 점을 따라가며 누름(Follow).
/// 자세가 바뀔 땐 moveSeconds 동안 부드럽게 옮긴다. 원석 진동(OreShake)보다 늦게 갱신해 집게 끝이 원석에서 떨어지지 않는다.</summary>
[DefaultExecutionOrder(100)]
public class TongsRig : MonoBehaviour
{
    enum Mode { Rest, Carry, Follow }

    [Tooltip("원석을 집는 점(집게 끝)")]
    [SerializeField] Transform grip;
    [SerializeField] Collider touch;
    [Tooltip("집게 두 팔 개폐(없으면 고정)")]
    [SerializeField] TongsJaw jaw;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("들고 있을 때 카메라 기준 위치(m)")]
    [SerializeField] Vector3 carryPosition = new Vector3(-0.13f, -0.26f, 0.42f);
    [Tooltip("들고 있을 때 카메라 기준 회전(도)")]
    [SerializeField] Vector3 carryEuler = new Vector3(25f, 12f, 0f);
    [Tooltip("가로 화면(PC)에서 들고 있을 때 카메라 기준 위치(m)·회전(도). 위 값은 세로 화면용")]
    [SerializeField] Vector3 wideCarryPosition = new Vector3(-0.116f, -0.15f, 0.803f);
    [SerializeField] Vector3 wideCarryEuler;
    [Tooltip("원석을 누를 때 집게가 시선보다 오른쪽으로 향하는 각도(도). 손잡이는 왼쪽 아래로 빠진다")]
    [SerializeField, Range(-90f, 90f)] float pressYaw = 30f;
    [Tooltip("원석을 누를 때 아래로 숙인 각도(도)")]
    [SerializeField, Range(0f, 80f)] float pressPitch = 40f;
    [Tooltip("화로에 넣을 때 집게가 시선보다 오른쪽으로 향하는 각도(x)·아래로 숙인 각도(y)(도). 눕혀서 손이 불 밖에 남게")]
    [SerializeField] Vector2 forgeAim = new Vector2(20f, 5f);
    [Tooltip("완성 칼날을 들고 다닐 때 길이 축으로 세우는 각도(도). 90 = 날이 위")]
    [SerializeField, Range(-180f, 180f)] float bladeCarryRoll = 90f;
    [Tooltip("완성 칼날을 들 때 몸(수평 방향) 기준 위치(m). 고개를 숙여도 그대로라 통·모루를 찌르지 않는다")]
    [SerializeField] Vector3 bladeCarryPosition = new Vector3(-0.3f, -0.3f, 0.55f);
    [Tooltip("완성 칼날을 들 때 몸 기준 회전(도). y 90 = 칼날이 몸 앞을 가로질러 오른쪽으로(앞 소품으로 튀어나오지 않게)")]
    [SerializeField] Vector3 bladeCarryEuler = new Vector3(0f, 90f, 0f);
    [SerializeField, Min(0.05f)] float moveSeconds = 0.45f;

    Mode _mode;
    OreView _ore;
    Quaternion _oreFrom;   // Carry 시작 때 원석 자세(집게 방향으로 서서히 돌림)
    float _carryFloor = float.NegativeInfinity;
    bool _inForge;         // Follow: 화로용으로 눕힌 각도
    bool _attached;        // Follow: 이미 잡고 있던 원석(옮기는 동안 집게 끝을 붙인 채 돌기만)
    Pose _from, _rest;
    float _blend = 1f, _gripped = -1f, _biteRoll;

    public Collider Touch => touch;
    /// <summary>손에 들려 있음(작업대에 놓이지 않음).</summary>
    public bool InHand => _mode != Mode.Rest;
    /// <summary>원석·칼날을 물고 있음.</summary>
    public bool Holding => _ore;

    void Awake() { _rest = new Pose(transform.position, transform.rotation); }

    /// <summary>손에 든다. 원석을 잡고 있으면 잡는 점을 집게 끝에 둔 채 함께 든다.</summary>
    public IEnumerator Carry(float floor = float.NegativeInfinity)
    {
        _carryFloor = floor;
        if (_ore) _oreFrom = _ore.transform.rotation;
        if (jaw) jaw.SetHeld(true);
        return Blend(Mode.Carry);
    }

    /// <summary>원석의 잡는 점을 따라가며 누른다(원석은 다른 쪽에서 움직인다).</summary>
    public IEnumerator Follow(OreView ore, bool inForge = false)
    {
        _inForge = inForge;
        _attached = ore == _ore;
        _ore = ore;
        if (jaw)
        {
            jaw.SetHeld(true);
            if (!_attached) { Bite(ore.HoldThickness); jaw.Open(ore.HoldThickness); _gripped = -1f; _biteRoll = -45f; }   // 물기 직전에 두께만큼만 벌림
        }
        return Blend(Mode.Follow);
    }

    /// <summary>원석을 놓는다(Follow 중이면 그 자리에 그대로 둔다).</summary>
    public void Release()
    {
        _ore = null;
        if (jaw) jaw.Open();
    }

    /// <summary>작업대 원래 자리로 내려놓는다.</summary>
    public IEnumerator PutDown()
    {
        _ore = null;
        if (jaw) { jaw.SetHeld(false); jaw.Close(); }
        return Blend(Mode.Rest);
    }

    IEnumerator Blend(Mode mode)
    {
        _from = new Pose(transform.position, transform.rotation);
        _mode = mode;
        _blend = 0f;
        while (_blend < 1f) yield return null;
        if (_mode == Mode.Follow) _attached = true;   // 닿음 → 이제부터 문 채로 따라감
    }

    void LateUpdate()
    {
        var to = Target();
        float s = 1f;
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / moveSeconds);
            s = _blend * _blend * (3f - 2f * _blend);
            var rot = Quaternion.Slerp(_from.rotation, to.rotation, s);
            to = new Pose(_mode == Mode.Follow && _attached ? _ore.HoldPoint - rot * GripOffset : Vector3.Lerp(_from.position, to.position, s), rot);
        }
        transform.SetPositionAndRotation(to.position, to.rotation);
        if (jaw && _ore && (_attached || _mode == Mode.Carry) && _ore.HoldThickness != _gripped)   // 닿으면 닫고, 두드려 얇아지면 따라 조임
        {
            _gripped = _ore.HoldThickness;
            Bite(_gripped);
            jaw.Grip(_gripped);
        }
        if (jaw && _ore) jaw.SetRollOffset(_biteRoll = BiteRoll());
        if (_mode != Mode.Carry || !_ore) return;
        var carried = _ore.IsFinished ? grip.rotation * Quaternion.AngleAxis(bladeCarryRoll, Vector3.forward) : grip.rotation;   // 칼날은 날이 위
        _ore.transform.rotation = Quaternion.Slerp(_oreFrom, carried, s);
        _ore.transform.position += grip.position - _ore.HoldPoint;
        float lift = Mathf.Max(0f, _carryFloor - _ore.WorldBottom);
        transform.position += Vector3.up * lift;
        _ore.transform.position += Vector3.up * lift;
    }

    Pose CarryPose()
    {
        bool wide = Screen.width > Screen.height;
        return new Pose(viewer.TransformPoint(wide ? wideCarryPosition : carryPosition), viewer.rotation * Quaternion.Euler(wide ? wideCarryEuler : carryEuler));
    }

    Pose Target()
    {
        switch (_mode)
        {
            case Mode.Carry when _ore && _ore.IsFinished:   // 긴 칼날은 몸 기준으로 가로질러 듦
                var body = Quaternion.Euler(0f, viewer.eulerAngles.y, 0f);
                return new Pose(viewer.position + body * bladeCarryPosition, body * Quaternion.Euler(bladeCarryEuler));
            case Mode.Carry: return CarryPose();
            case Mode.Follow when _ore: return Aim(_ore.HoldPoint);
            default: return _rest;
        }
    }

    /// <summary>집는 점이 point에 오고, 카메라 왼쪽 아래에서 뻗어 나온 자세.</summary>
    Pose Aim(Vector3 point)
    {
        var flat = point - viewer.position;
        flat.y = 0f;
        flat = Quaternion.AngleAxis(_inForge ? forgeAim.x : pressYaw, Vector3.up) * (flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward);
        float rad = (_inForge ? forgeAim.y : pressPitch) * Mathf.Deg2Rad;
        var rot = Quaternion.LookRotation(flat * Mathf.Cos(rad) + Vector3.down * Mathf.Sin(rad), Vector3.up);
        return new Pose(point - rot * GripOffset, rot);
    }

    /// <summary>무는 자리(grip)를 소재 두께에 맞는 턱 안쪽으로 옮긴다.</summary>
    void Bite(float thickness) => grip.localPosition = Vector3.forward * jaw.BiteDistance(thickness);

    /// <summary>소재 두께 방향(로컬 y)이 집게 위쪽에서 길이 축으로 돌아간 각도(도). 턱은 180도 돌려 물어도 같으므로 지금 각도에 가장 가까운 쪽을 골라 손이 뒤집히지 않게 한다.
    /// 처음 물 때 기준은 -45(손등이 위·바깥을 보는 범위의 가운데).</summary>
    float BiteRoll()
    {
        var axis = grip.forward;
        float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.up, axis), Vector3.ProjectOnPlane(_ore.transform.up, axis), axis);
        return Mathf.Round(a + 180f * Mathf.Round((_biteRoll - a) / 180f));   // 매 프레임 미세 변화로 턱이 계속 깨어나지 않게
    }

    Vector3 GripOffset => Vector3.Scale(grip.localPosition, transform.lossyScale);
}
