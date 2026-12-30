using System;
using System.Collections;
using UnityEngine;

/// <summary>오른손 망치(작업대에 놓인 기존 망치, 자식: 타격면 마커 face·오른손·터치 콜라이더).
/// 작업대(Rest) → 카메라 오른쪽 아래에 들림(Carry) → 모루 위 칼끝 쪽 옆에서 대기(Ready) → 내려치기. 연마 중엔 연마대 옆에 잠시 기대어 둔다(Parked, 손에 들지 않음).
/// 내려치기: 오른손(손잡이를 쥔 점)을 축으로 위·뒤로 크게 들어 올린 뒤 넓은 호로 빠르게 내리치고, 닿는 순간 onContact(강도), 짧게 튀어 오른 뒤 대기 자세로.
/// 대기 자세는 모루에 들어올 때 정한 하나뿐이라, 어디를 쳐도 같은 곳으로 돌아온다.
/// 닿은 뒤엔 손과 함께 짧게 튀고 감쇠하는 떨림을 준다. 내려치는 동안만 머리 궤적 잔상(trail)을 그린다.
/// 강도(minStrength~1)는 매번 무작위로 정해 들어 올리는 각도·당김·내려치는 속도·반동에 쓴다.</summary>
[DefaultExecutionOrder(100)]
public class HammerRig : MonoBehaviour, IHandTool
{
    enum Mode { Rest, Carry, Ready, Swing, Parked, Dropped, Lent }

    [Tooltip("타격면 마커(망치 자식). 앞(+z)이 면 바깥, 위(+y)가 손잡이 쪽")]
    [SerializeField] Transform face;
    [SerializeField] Collider touch;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("들고 있을 때 카메라 기준 위치(m)·회전(도)")]
    [SerializeField] Vector3 wideCarryPosition = new Vector3(0.174f, -0.128f, 0.645f);
    [SerializeField] Vector3 wideCarryEuler;
    [Tooltip("손잡이가 카메라 쪽에서 돌아간 각도(도, 위에서 볼 때 시계 방향 +)")]
    [SerializeField, Range(-180f, 180f)] float handleYaw = -45f;
    [Tooltip("손잡이를 쥔 오른손(망치 자식). 휘두르는 회전 중심")]
    [SerializeField] Transform hand;
    [Tooltip("대기 자세에서 들어 올린 각도(도)")]
    [SerializeField, Range(0f, 90f)] float readyAngle = 25f;
    [Tooltip("가장 약하게(x)·세게(y) 칠 때 들어 올리는 각도(도)")]
    [SerializeField] Vector2 raiseAngle = new Vector2(80f, 115f);
    [Tooltip("세게 칠 때 손목이 뒤(손잡이 쪽)·위로 당겨지는 거리(m)")]
    [SerializeField, Min(0f)] float pullBack = 0.12f;
    [Tooltip("들어 올리는 시간(초)")]
    [SerializeField, Min(0.02f)] float windupSeconds = 0.24f;
    [Tooltip("가장 약하게(x)·세게(y) 칠 때 내려치는 시간(초). 들어 올리는 시간보다 짧게")]
    [SerializeField] Vector2 downSeconds = new Vector2(0.1f, 0.06f);
    [Tooltip("세게 칠 때 닿은 뒤 대기 자세보다 더 튀어 오르는 각도(도). 튄 뒤 대기 자세로 내려온다")]
    [SerializeField, Min(0f)] float recoilAngle = 10f;
    [SerializeField, Min(0.01f)] float recoilSeconds = 0.07f;
    [Tooltip("세게 칠 때 닿은 뒤 손이 함께 튀어 오르는 거리(m)")]
    [SerializeField, Min(0f)] float recoilLift = 0.03f;
    [Tooltip("세게 칠 때 닿은 뒤 망치·손이 떨리는 각도(도)")]
    [SerializeField, Min(0f)] float shakeAngle = 3f;
    [Tooltip("떨림 횟수(초당)")]
    [SerializeField, Min(1f)] float shakeFrequency = 24f;
    [Tooltip("떨림이 1/e로 줄어드는 시간(초)")]
    [SerializeField, Min(0.01f)] float shakeDecay = 0.05f;
    [Tooltip("머리 궤적 잔상(망치 자식 TrailRenderer). 내려치는 동안만 그린다")]
    [SerializeField] TrailRenderer trail;
    [Tooltip("튀어 오른 뒤 대기 자세로 돌아오는 시간(초)")]
    [SerializeField, Min(0.02f)] float settleSeconds = 0.2f;
    [Tooltip("가장 약한 타격 강도(0~1). 매번 이 값과 1 사이에서 무작위")]
    [SerializeField, Range(0f, 1f)] float minStrength = 0.55f;
    [SerializeField, Min(0.05f)] float moveSeconds = 0.45f;
    [Tooltip("자유 이동 중 벽·설비에 닿지 않게 운반 자세를 당김. 비우면 없음")]
    [SerializeField] CarryClearance clearance;

    Mode _mode;
    Pose _rest, _from, _contact, _park, _ready;
    Vector3 _wrist, _handle, _axis, _shakeAxis;
    float _blend = 1f;
    float _fromLift;
    /// <summary>작업대에 놓임(0) → 손에 들림(1). 들거나 내려놓는 동안만 변한다.</summary>
    public float Lift { get; private set; }

    public Collider Touch => touch;
    /// <summary>손에 들려 있음(작업대에 놓이지 않음).</summary>
    public bool InHand => _mode != Mode.Rest && _mode != Mode.Parked && _mode != Mode.Dropped && _mode != Mode.Lent;
    /// <summary>작업대 원래 자리가 아닌 임시 자리에 기대어 둠(연마대).</summary>
    public bool Parked => _mode == Mode.Parked;
    /// <summary>손에서 떨어져 바닥에 있음.</summary>
    public bool Dropped => _mode == Mode.Dropped;

    void Awake()
    {
        _rest = new Pose(transform.position, transform.rotation);
        if (trail) trail.emitting = false;
    }

    public IEnumerator Carry() => Blend(Mode.Carry);

    /// <summary>작업대 원래 자리로 내려놓는다.</summary>
    public IEnumerator PutDown() => Blend(Mode.Rest);

    public Vector3 RestPosition => _rest.position;

    /// <summary>진열대를 옮김: 돌아갈 원래 자리도 함께.</summary>
    public void MoveRest(RigidMove move) => _rest = move.Of(_rest);
    /// <summary>기대어 둔 작업대를 옮김.</summary>
    public void MovePark(RigidMove move) => _park = move.Of(_park);

    /// <summary>작업대 원래 자리와 별개인 임시 자리(pose = 망치 루트)에 기대어 둔다. 다시 들 때는 Carry.</summary>
    public IEnumerator Park(Pose pose)
    {
        _park = pose;
        return Blend(Mode.Parked);
    }

    /// <summary>손에서 풀린다. 떨어지는 움직임은 DropImpact, 다시 들 때는 Carry.</summary>
    public void Drop()
    {
        _mode = Mode.Dropped;
        Lift = 0f;   // 다시 쥘 때 진열대에서처럼 손목이 팔꿈치 쪽인 채로 쥠
    }

    /// <summary>놓여 있던 것을 조수가 가져간다.</summary>
    public void Lend() => _mode = Mode.Lent;

    /// <summary>조수가 작업대 원래 자리에 바로 되돌려 놓는다.</summary>
    public void Stow()
    {
        _mode = Mode.Rest;
        _blend = 1f;
        Lift = 0f;
        Put(_rest);
    }

    /// <summary>contact 위 대기 자세로 옮긴다. 다음 Ready까지 타격 뒤에도 이 자세로 돌아온다.</summary>
    public IEnumerator Ready(Vector3 contact)
    {
        SetPath(contact);
        _ready = Path(readyAngle, 0f);
        return Blend(Mode.Ready);
    }

    /// <summary>contact를 내려치고 대기 자세로 돌아온다. 닿는 프레임에 onContact(강도 0~1)를 한 번 부른다.</summary>
    public IEnumerator Strike(Vector3 contact, Action<float> onContact)
    {
        float strength = UnityEngine.Random.Range(minStrength, 1f);
        var start = new Pose(transform.position, transform.rotation);
        SetPath(contact);
        _mode = Mode.Swing;
        float raise = Mathf.Lerp(raiseAngle.x, raiseAngle.y, strength), pull = pullBack * strength;
        for (float t = 0f; t < 1f;)   // 위·뒤로 크게 들어 올림(앞 절반 동안 지금 자세에서 새 경로로 섞음)
        {
            t = Next(t, windupSeconds);
            float e = 1f - (1f - t) * (1f - t);
            Put(Lerp(start, Path(Mathf.Lerp(readyAngle, raise, e), pull * e), Mathf.Min(1f, t * 2f)));
            yield return null;
        }
        float down = Mathf.Lerp(downSeconds.x, downSeconds.y, strength);
        if (trail) { trail.Clear(); trail.emitting = true; }
        for (float t = 0f; ;)   // 넓은 호로 빠르게(점점 빨라짐)
        {
            t = Next(t, down);
            float e = t * t;
            Put(Path(raise * (1f - e), pull * (1f - e)));
            if (t >= 1f) break;
            yield return null;
        }
        onContact(strength);
        if (trail) trail.emitting = false;
        _shakeAxis = (UnityEngine.Random.onUnitSphere + _handle * 2f).normalized;   // 주로 손잡이 축으로 비틀리며 조금씩 다르게
        float bounce = readyAngle + recoilAngle * strength, lift = recoilLift * strength, since = 0f;
        for (float t = 0f; t < 1f;)
        {
            yield return null;
            since += Time.deltaTime;
            t = Next(t, recoilSeconds);
            float e = Mathf.Sin(t * Mathf.PI * 0.5f);
            Put(Shake(Path(bounce * e, lift * e), since, strength));
        }
        for (float t = 0f; t < 1f;)
        {
            yield return null;
            since += Time.deltaTime;
            t = Next(t, settleSeconds);
            float e = t * t * (3f - 2f * t);
            Put(Shake(Lerp(Path(bounce, lift), _ready, e), since, strength));
        }
        _mode = Mode.Ready;
    }

    IEnumerator Blend(Mode mode)
    {
        _fromLift = Lift;
        _from = new Pose(transform.position, transform.rotation);
        _mode = mode;
        _blend = 0f;
        while (_blend < 1f) yield return null;
    }

    void LateUpdate()
    {
        if (_mode == Mode.Swing || _mode == Mode.Dropped || _mode == Mode.Lent) return;   // 내려치기·떨어지는 동안은 코루틴이 직접 움직임
        var to = _mode == Mode.Carry ? CarryPose()
               : _mode == Mode.Ready ? _ready
               : _mode == Mode.Parked ? _park : _rest;
        if (_mode == Mode.Carry && clearance) to.position += clearance.Offset(to, null);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / moveSeconds);
            to = Lerp(_from, to, _blend * _blend * (3f - 2f * _blend));
        }
        Lift = Mathf.SmoothStep(_fromLift, _mode == Mode.Rest ? 0f : 1f, _blend);
        Put(to);
    }

    /// <summary>들고 있는 자세(카메라 기준).</summary>
    public Pose CarryLocal => new Pose(wideCarryPosition, Quaternion.Euler(wideCarryEuler));

    Pose CarryPose()
    {
        var local = CarryLocal;
        return new Pose(viewer.TransformPoint(local.position), viewer.rotation * local.rotation);
    }

    /// <summary>타격면이 아래를 보고 contact에 닿은 자세와, 그 자세를 휘두를 손목·축을 정한다.</summary>
    void SetPath(Vector3 contact)
    {
        var flat = viewer.position - contact;
        flat.y = 0f;
        _handle = Quaternion.AngleAxis(handleYaw, Vector3.up) * (flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.back);
        var rot = Quaternion.LookRotation(Vector3.down, _handle) * Quaternion.Inverse(face.localRotation);
        _contact = new Pose(contact - rot * Vector3.Scale(face.localPosition, transform.lossyScale), rot);
        _wrist = _contact.position + rot * Vector3.Scale(hand.localPosition, transform.lossyScale);
        _axis = Vector3.Cross(_handle, Vector3.up);
        if ((Quaternion.AngleAxis(10f, _axis) * (contact - _wrist)).y < 0f) _axis = -_axis;   // 양의 각도 = 머리가 들림
    }

    /// <summary>닿은 자세를 손목 기준 angle만큼 들어 올리고 손목을 pull만큼 뒤·위로 당긴 자세.</summary>
    Pose Path(float angle, float pull)
    {
        var q = Quaternion.AngleAxis(angle, _axis);
        var wrist = _wrist + (_handle + Vector3.up * 0.5f) * pull;
        return new Pose(wrist + q * (_contact.position - _wrist), q * _contact.rotation);
    }

    /// <summary>손목을 중심으로 빠르게 줄어드는 떨림을 더한 자세.</summary>
    Pose Shake(Pose p, float since, float strength)
    {
        float w = shakeAngle * strength * Mathf.Exp(-since / shakeDecay) * Mathf.Sin(since * shakeFrequency * 2f * Mathf.PI);
        var q = Quaternion.AngleAxis(w, _shakeAxis);
        return new Pose(_wrist + q * (p.position - _wrist), q * p.rotation);
    }

    static float Next(float t, float seconds) => Mathf.Min(1f, t + Time.deltaTime / seconds);
    static Pose Lerp(Pose a, Pose b, float t) => new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));
    void Put(Pose p) => transform.SetPositionAndRotation(p.position, p.rotation);
}
