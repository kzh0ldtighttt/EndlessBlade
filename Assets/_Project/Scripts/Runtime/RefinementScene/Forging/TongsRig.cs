using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>왼손 집게(이 오브젝트 = 이동 피벗, 자식: 시각 모델·왼손·터치 콜라이더·집는 점 grip).
/// 작업대에 놓임(Rest) → 카메라 왼쪽 아래에 들림(Carry, 재료는 문 각도 그대로 집게와 한 몸으로 움직이고, 왼손목의 좌우 자리는 무엇을 물든 같고, 재료를 물면 높이도 망치 든 손목과 같음) → 재료의 무는 점을 따라감(Follow).
/// 자세가 바뀔 땐 moveSeconds 동안 부드럽게 옮긴다. 원석 진동(OreShake)보다 늦게 갱신해 집게 끝이 원석에서 떨어지지 않는다.</summary>
[DefaultExecutionOrder(100)]
public class TongsRig : MonoBehaviour, IHandTool
{
    enum Mode { Rest, Carry, Follow, Parked, Dropped, Lent }

    [Tooltip("원석을 집는 점(집게 끝)")]
    [SerializeField] Transform grip;
    [SerializeField] Collider touch;
    [Tooltip("집게 두 팔 개폐(없으면 고정)")]
    [SerializeField] TongsJaw jaw;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("들고 있을 때 카메라 기준 위치(m)·회전(도)")]
    [SerializeField] Vector3 wideCarryPosition = new Vector3(-0.116f, -0.15f, 0.803f);
    [SerializeField] Vector3 wideCarryEuler;
    [Tooltip("원석을 누를 때 집게가 시선보다 오른쪽으로 향하는 각도(도). 손잡이는 왼쪽 아래로 빠진다")]
    [SerializeField, Range(-90f, 90f)] float pressYaw = 30f;
    [Tooltip("원석을 누를 때 아래로 숙인 각도(도)")]
    [SerializeField, Range(0f, 80f)] float pressPitch = 40f;
    [Tooltip("놓인 재료를 집어 들 때 집게가 시선보다 오른쪽으로 향하는 각도(x)·아래로 숙인 각도(y)(도). 왼쪽에서 다가가 재료가 집게의 오른쪽(몸 안쪽)에 물리고, 이 각도 그대로 들고 다님")]
    [SerializeField, FormerlySerializedAs("forgeAim")] Vector2 liftAim = new Vector2(40f, 5f);
    [Tooltip("재료를 들고 다닐 때 무는 점의 몸 기준 높이(y)·앞(z) 거리(m). 좌우는 손목 자리(wristLeft)가 정함")]
    [SerializeField] Vector3 oreHoldPosition = new Vector3(0f, -0.3f, 0.85f);
    [Tooltip("고개를 숙일 때 든 재료가 따라 내려가는 최대 각도(도). 더 숙여도 작업대·모루 위에 떠 있게")]
    [SerializeField, Range(0f, 75f)] float oreHoldPitch = 20f;
    [Tooltip("긴 소재·칼날을 들 때 칼끝이 향하는 몸 기준 각도(도, 0 = 정면, + = 오른쪽)")]
    [SerializeField, Range(-90f, 90f)] float longYaw = 15f;
    [Tooltip("긴 소재·칼날을 집을 때 집게가 시선보다 오른쪽으로 향하는 각도의 범위(도). 이 안에서 칼날 방향에 맞추고, 벗어나면 왼손목이 꺾인다")]
    [SerializeField] Vector2 longAim = new Vector2(20f, 60f);
    [Header("움직임")]
    [Tooltip("집게를 쥔 왼손")]
    [SerializeField] HandReach hand;
    [Tooltip("들고 다닐 때 왼손목이 몸 가운데에서 왼쪽으로 떨어진 거리(m). 빈 집게·광석·칼날 모두 같음")]
    [SerializeField] float wristLeft = 0.355f;
    [Tooltip("오른손 장갑. 덩어리 재료를 물고 들 때 왼손을 이 손의 좌우 반전 자세(손목 높이·앞뒤·각도)에 맞춤. 비우면 oreHoldPosition 기준")]
    [SerializeField] Transform mirrorHand;
    [Tooltip("망치. 있으면 덩어리를 들 때 망치를 들었든 안 들었든 '망치를 든 오른손'의 반전 자세를 써서 구도가 같음")]
    [SerializeField] HammerRig hammer;
    [SerializeField, Min(0.05f)] float moveSeconds = 0.45f;
    [Tooltip("도구·재료를 집고 놓을 때만 moveSeconds와 집게 개폐 시간에 곱하는 배율(1 = 그대로). 담금질에는 적용하지 않음")]
    [SerializeField, Range(0.3f, 1f)] float pickPace = 1f;
    [Tooltip("연마 중 칼날을 뒤집을 때 턱을 벌리고 다시 무는 빠르기 배율")]
    [SerializeField, Min(1f)] float clampHaste = 2f;
    [Tooltip("자유 이동 중 벽·설비에 닿지 않게 운반 자세를 당김(문 재료도 함께). 비우면 없음")]
    [SerializeField] CarryClearance clearance;

    Mode _mode;
    OreView _ore;
    Quaternion _grasp, _graspFrom;   // 집게 기준 재료 각도(문 동안 고정), Carry 시작 때의 값
    bool _keepRoll;                  // 이번 Carry로 옮기는 동안 턱 회전 고정
    bool _still;                     // 재료가 움직여도 집게 방향은 _stillAt 그대로(무는 점만 따라감)
    Quaternion _stillAt;             // 그 방향(월드)
    Quaternion _heading;             // 몸 방향 기준 집게 각도
    Vector3 _bite, _biteFrom;        // 무는 점(재료 로컬)
    float _thickness;                // 무는 점의 두께
    float _carryFloor = float.NegativeInfinity;
    bool _press;           // Follow: 누르는 각도로 맞춤(아니면 문 각도 그대로)
    bool _attached;        // Follow: 이미 잡고 있던 원석(옮기는 동안 집게 끝을 붙인 채 돌기만)
    Pose _from, _rest, _park;
    float _blend = 1f, _gripped = -1f, _biteRoll;
    float _pace = 1f;      // 지금 이동의 시간 배율
    Pose _handLocal;          // 집게 기준 왼손 자세(들기 시작할 때 한 번 읽음: 매 프레임 읽으면 손↔집게가 서로 따라가며 떨림)
    HandReach _mirrorReach;   // 오른손(쉬는 중이면 이번 프레임 자세를 직접 계산: 갱신 전 transform은 한 프레임 늦음)

    public Collider Touch => touch;
    /// <summary>손에 들려 있음(작업대에 놓이지 않음).</summary>
    public bool InHand => _mode != Mode.Rest && _mode != Mode.Parked && _mode != Mode.Dropped && _mode != Mode.Lent;
    /// <summary>작업대 원래 자리가 아닌 임시 자리에 세워 둠(조립대).</summary>
    public bool Parked => _mode == Mode.Parked;
    /// <summary>손에서 떨어져 바닥에 있음.</summary>
    public bool Dropped => _mode == Mode.Dropped;
    /// <summary>원석·칼날을 물고 있음.</summary>
    public bool Holding => _ore;

    void Awake()
    {
        _from = _rest = new Pose(transform.position, transform.rotation);
        if (mirrorHand) _mirrorReach = mirrorHand.GetComponent<HandReach>();
    }

    /// <summary>손에 든다. 재료를 물고 있으면 지금 문 각도 그대로 함께 든다.
    /// keepRoll = 옮기는 동안 턱의 물림 회전을 그대로 둠(뒤집힌 칼날이 턱 안에서 제자리로 돌 때 손까지 따라 뒤집히지 않게).
    /// 긴 소재는 물린 점을 축으로 집게 방향에 맞춰 돌려 든다(집게째 돌리면 왼손목이 꺾임). pick = 집기·놓기(배율 적용), 담금질은 false.</summary>
    public IEnumerator Carry(float floor = float.NegativeInfinity, bool pick = true, bool keepRoll = false)
    {
        _keepRoll = keepRoll;
        _carryFloor = floor;
        if (_ore)
        {
            _graspFrom = Quaternion.Inverse(transform.rotation) * _ore.transform.rotation;
            _grasp = _ore.IsLong ? Quaternion.Euler(-liftAim.y, 0f, 0f) : _graspFrom;
            _heading = _ore.IsLong ? Quaternion.Euler(liftAim.y, longYaw, 0f) : Quaternion.Inverse(Body) * transform.rotation;
        }
        if (jaw) jaw.SetHeld(true);
        if (hand)
        {
            var local = Quaternion.Inverse(transform.rotation);
            _handLocal = new Pose(local * (hand.transform.position - transform.position), local * hand.transform.rotation);
        }
        return Blend(Mode.Carry, pick);
    }

    /// <summary>놓인 재료를 왼쪽에서 다가가 문다. 재료는 그대로 두고 집게 각도와 무는 점을 맞춘다.</summary>
    public IEnumerator Grab(OreView ore)
    {
        var sight = ore.transform.TransformPoint(ore.HoldInner) - viewer.position;
        float yaw = ore.IsLong ? Mathf.Clamp(TongsAngles.Between(sight, ore.transform.forward), longAim.x, longAim.y) : liftAim.x;
        var rot = TongsAngles.Aim(sight, yaw, liftAim.y);
        _grasp = Quaternion.Inverse(rot) * ore.transform.rotation;
        _bite = ore.BiteLocal(ore.transform.InverseTransformDirection(rot * Vector3.forward), out _thickness);
        return Attach(ore, false);
    }

    /// <summary>원석의 잡는 점을 따라가며 누른다(원석은 다른 쪽에서 움직인다).</summary>
    public IEnumerator Follow(OreView ore, bool pick = true)
    {
        _biteFrom = ore == _ore ? _bite : ore.HoldInner;
        _thickness = ore.HoldThickness;
        return Attach(ore, true, pick);
    }

    /// <summary>문 각도 그대로 재료를 따라간다(재료는 다른 쪽에서 움직인다).</summary>
    public void Keep()
    {
        _grasp = Quaternion.Inverse(transform.rotation) * _ore.transform.rotation;
        _press = _still = false;
        _mode = Mode.Follow;
        _blend = 1f;
    }

    /// <summary>문 채로 집게 방향을 world(월드)로 옮겨 그대로 둔다. 재료가 움직이고 돌아도 무는 점만 따라가고, 재료는 그 점을 축으로 턱 안에서 돈다. FollowAgain까지.</summary>
    public void HoldStill(Quaternion world)
    {
        Blend(Mode.Follow, false).MoveNext();
        _press = false;
        _attached = true;
        _still = true;
        _stillAt = world;
    }

    /// <summary>지금 재료와 이루는 각도로 다시 단단히 문다.</summary>
    public void FollowAgain()
    {
        if (_still && _ore) _grasp = Quaternion.Inverse(_stillAt) * _ore.transform.rotation;   // 이번 프레임에 재료가 돈 만큼까지
        _still = false;
    }

    /// <summary>칼날이 턱 사이에서 돌 수 있게 집게는 제자리에 두고 턱만 벌린다. Clamp로 다시 묾.</summary>
    public void Unclamp()
    {
        HoldStill(transform.rotation);
        if (!jaw) return;
        jaw.Haste = clampHaste;
        jaw.Open();
    }

    public void Clamp()
    {
        FollowAgain();
        _gripped = -1f;   // LateUpdate가 두께에 맞춰 다시 조임
    }

    /// <summary>진열대를 옮김: 돌아갈 원래 자리도 함께.</summary>
    public void MoveRest(RigidMove move) => _rest = move.Of(_rest);
    /// <summary>세워 둔 작업대를 옮김.</summary>
    public void MovePark(RigidMove move) => _park = move.Of(_park);

    IEnumerator Attach(OreView ore, bool press, bool pick = true)
    {
        _press = press;
        _attached = ore == _ore;
        _ore = ore;
        if (jaw)
        {
            jaw.SetHeld(true);
            if (!_attached) { Bite(_thickness); jaw.Open(_thickness); _gripped = -1f; _biteRoll = -45f; }   // 물기 직전에 두께만큼만 벌림
        }
        return Blend(Mode.Follow, pick);
    }

    /// <summary>문 재료의 형상이 바뀌었을 때(테스트 단축키) 무는 점·두께를 새 형상에 맞추고, 긴 소재가 되면 들고 다니는 각도도 긴 소재용으로.</summary>
    public void Rebite()
    {
        if (!_ore) return;
        _bite = _biteFrom = _ore.BiteLocal(_ore.transform.InverseTransformDirection(transform.forward), out _thickness);
        _gripped = -1f;
        if (_mode != Mode.Carry) return;
        if (_ore.IsLong) { _grasp = _graspFrom = Quaternion.Euler(-liftAim.y, 0f, 0f); _heading = Quaternion.Euler(liftAim.y, longYaw, 0f); }
        else _graspFrom = _grasp;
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

    /// <summary>원래 자리와 별개인 임시 자리(pose = 집게 루트)에 세워 둔다. 다시 들 때는 Carry.</summary>
    public IEnumerator Park(Pose pose)
    {
        _park = pose;
        _ore = null;
        if (jaw) { jaw.SetHeld(false); jaw.Close(); }
        return Blend(Mode.Parked);
    }

    /// <summary>손에서 풀린다(문 재료도 놓음). 떨어지는 움직임은 DropImpact, 다시 들 때는 Carry.</summary>
    public void Drop()
    {
        _ore = null;
        if (jaw) { jaw.SetHeld(false); jaw.Close(); }
        _mode = Mode.Dropped;
    }

    public Vector3 RestPosition => _rest.position;

    /// <summary>놓여 있던 것을 조수가 가져간다.</summary>
    public void Lend() => _mode = Mode.Lent;

    /// <summary>조수가 작업대 원래 자리에 바로 되돌려 놓는다.</summary>
    public void Stow()
    {
        _mode = Mode.Rest;
        _blend = 1f;
        transform.SetPositionAndRotation(_rest.position, _rest.rotation);
    }

    IEnumerator Blend(Mode mode, bool pick = true)
    {
        _pace = pick ? pickPace : 1f;
        if (jaw) jaw.Haste = 1f / _pace;
        _from = new Pose(transform.position, transform.rotation);
        _mode = mode;
        _blend = 0f;
        _still = false;
        while (_blend < 1f) yield return null;
        if (jaw) jaw.Haste = 1f;
        if (_mode == Mode.Follow) _attached = true;   // 닿음 → 이제부터 문 채로 따라감
    }

    void LateUpdate()
    {
        if (_mode == Mode.Dropped || _mode == Mode.Lent) return;
        _blend = Mathf.Min(1f, _blend + Time.deltaTime / (moveSeconds * _pace));
        float s = _blend * _blend * (3f - 2f * _blend);
        if (_ore && _press && _mode == Mode.Follow)
        {
            _bite = Vector3.Lerp(_biteFrom, _ore.HoldInner, s);   // 두드리는 동안은 뿌리 쪽 끝을 묾
            _thickness = _ore.HoldThickness;
        }
        if (_still && _ore) _grasp = Quaternion.Inverse(_stillAt) * _ore.transform.rotation;
        var to = Target();
        var rot = Quaternion.Slerp(_from.rotation, to.rotation, s);
        bool follow = _mode == Mode.Follow && _attached && _ore;
        transform.SetPositionAndRotation(follow ? _ore.transform.TransformPoint(_bite) - rot * GripOffset : Vector3.Lerp(_from.position, to.position, s), rot);
        if (_mode == Mode.Carry && hand && !MirrorsHand) transform.position += s * WristShift(hand.HeldWrist);
        if (_mode == Mode.Carry && clearance) transform.position += s * clearance.Offset(Settling(to), Load());
        if (jaw && _ore && (_attached || _mode == Mode.Carry) && _thickness != _gripped)   // 닿으면 닫고, 두드려 얇아지면 따라 조임
        {
            _gripped = _thickness;
            Bite(_gripped);
            jaw.Grip(_gripped);
        }
        if (_blend >= 1f) _keepRoll = false;
        if (jaw && _ore && !_still && !_keepRoll) jaw.SetRollOffset(_biteRoll = TongsAngles.BiteRoll(transform.up, _ore.transform.up, grip.forward, _biteRoll));
        if (_mode != Mode.Carry || !_ore) return;
        _ore.transform.rotation = transform.rotation * Quaternion.Slerp(_graspFrom, _grasp, s);
        _ore.transform.position += grip.position - _ore.transform.TransformPoint(_bite);
        float lift = Mathf.Max(0f, _carryFloor - _ore.WorldBottom);
        transform.position += Vector3.up * lift;
        _ore.transform.position += Vector3.up * lift;
    }

    /// <summary>wrist(월드)에 있는 왼손목을 정해진 좌우 자리에, 칼날을 물었으면 망치 든 손목 높이에도 두려면 집게를 옮길 거리(월드).</summary>
    Vector3 WristShift(Vector3 wrist)
    {
        var local = Quaternion.Inverse(Body) * (wrist - viewer.position);
        return Body * new Vector3(-wristLeft - local.x, _ore && hammer && _mirrorReach ? HammerWristHeight() - local.y : 0f, 0f);
    }

    /// <summary>망치를 든 오른손목의 시점 기준 높이(m). 숙이는 각도는 문 재료와 같은 한도까지만 따라간다.</summary>
    float HammerWristHeight() =>
        (Quaternion.Euler(HoldPitch, 0f, 0f) * viewer.InverseTransformDirection(_mirrorReach.HammerCarryPose(hammer).position - viewer.position)).y;

    float HoldPitch => Mathf.Min(oreHoldPitch, Mathf.DeltaAngle(0f, viewer.eulerAngles.x));

    /// <summary>운반 자세 to에 손목 자리 맞춤까지 더한, 다 옮긴 뒤의 자세.</summary>
    Pose Settling(Pose to)
    {
        if (!hand || MirrorsHand) return to;
        to.position += WristShift(to.position + to.rotation * _handLocal.position);
        return to;
    }

    /// <summary>충돌 검사에 넣을 문 재료(운반 각도로 문 자세).</summary>
    CarryClearance.Load? Load() => _ore ? new CarryClearance.Load { pose = new Pose(GripOffset - _grasp * _bite, _grasp), bounds = _ore.ShapeBounds } : (CarryClearance.Load?)null;

    /// <summary>덩어리 재료를 물고 들 때 왼손을 오른손의 좌우 반전 자세에 맞춤(긴 소재·칼날은 기존 운반 자세).</summary>
    bool MirrorsHand => _ore && !_ore.IsLong && mirrorHand && hand;

    Pose CarryPose()
    {
        if (MirrorsHand)
        {
            var source = hammer && _mirrorReach ? _mirrorReach.HammerCarryPose(hammer)
                       : _mirrorReach && _mirrorReach.Resting ? _mirrorReach.RestPose : new Pose(mirrorHand.position, mirrorHand.rotation);
            var wrist = HandMirror.Mirror(source, viewer.position, Body);
            var rot = wrist.rotation * Quaternion.Inverse(_handLocal.rotation);   // 손은 손잡이에 고정돼 집게 기준 자세가 변하지 않음
            return new Pose(wrist.position - rot * _handLocal.position, rot);
        }
        if (!_ore)
        {
            return new Pose(viewer.TransformPoint(wideCarryPosition), viewer.rotation * Quaternion.Euler(wideCarryEuler));
        }
        var held = Body * _heading;
        return new Pose(viewer.position + Body * Quaternion.Euler(HoldPitch, 0f, 0f) * oreHoldPosition - held * GripOffset, held);
    }

    Pose Target()
    {
        if (_mode == Mode.Carry) return CarryPose();
        if (_mode == Mode.Parked) return _park;
        if (_mode != Mode.Follow || !_ore) return _rest;
        var point = _ore.transform.TransformPoint(_bite);
        var rot = _press ? TongsAngles.Aim(point - viewer.position, pressYaw, pressPitch) : _ore.transform.rotation * Quaternion.Inverse(_grasp);
        return new Pose(point - rot * GripOffset, rot);
    }

    /// <summary>무는 자리(grip)를 소재 두께에 맞는 턱 안쪽으로 옮긴다.</summary>
    void Bite(float thickness) => grip.localPosition = Vector3.forward * jaw.BiteDistance(thickness);

    /// <summary>몸(수평) 방향.</summary>
    Quaternion Body => Quaternion.Euler(0f, viewer.eulerAngles.y, 0f);

    Vector3 GripOffset => Vector3.Scale(grip.localPosition, transform.lossyScale);
}
