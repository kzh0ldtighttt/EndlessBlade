using System.Collections;
using UnityEngine;

/// <summary>한 손(장갑 루트). 빈손 = 카메라 기준 아래쪽 자세(손가락을 가볍게 굽힘, GloveFingers.Relax).
/// Grab: 도구 손잡이 점(anchor = 기존 PH_HandL·PH_HandR)의 파지 자세로 손을 뻗고, 닿으면 손가락을 손잡이 굵기에 맞춰 오므린 뒤 도구를 따라간다.
/// Release: 손가락을 풀고 빈손 자세로 돌아온다. 도구 리그(실행 순서 100)가 움직인 뒤 자세를 정한다.
/// 집게·망치는 쥐는 각도를 도구 기준으로 정해 두어 쥔 뒤 손이 손잡이 위에서 돌지 않고, 팔뚝(소매)만 팔꿈치 쪽으로 꺾인다.</summary>
[DefaultExecutionOrder(200)]
public class HandReach : MonoBehaviour
{
    enum Mode { Idle, Held }

    [SerializeField] GloveFingers fingers;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    Pose _idle;   // 빈손 자세(카메라 기준): 씬에 배치한 장갑의 자리

    [Header("파지")]
    [Tooltip("도구의 손잡이 점(원점 = 손잡이 축 위, 도구를 따라 움직임)")]
    [SerializeField] Transform anchor;
    [Tooltip("손잡이 축(anchor 로컬). 도구 머리·집게 입 쪽 = 엄지 방향")]
    [SerializeField] Vector3 handleAxis = Vector3.forward;
    [Tooltip("같은 쪽 팔꿈치 위치(카메라 수평 방향 기준, m: 옆, 아래, 앞). 쥔 손의 손목이 이 점을 향한다")]
    [SerializeField] Vector3 elbow = new Vector3(-0.2f, -0.55f, 0.05f);
    [Tooltip("손잡이 반지름(m). 집게는 두 고삐를 함께 감싼 굵기")]
    [SerializeField, Min(0.001f)] float handleRadius = 0.02f;
    [Tooltip("손바닥 중심(첫 마디 높이)에서 손잡이 표면까지(m)")]
    [SerializeField, Min(0f)] float palmGap = 0.02f;
    [Tooltip("손잡이를 손바닥 중심보다 손가락 쪽으로 두는 거리(m). 손가락 뿌리 마디 아래에 손잡이가 오게")]
    [SerializeField] float fingerShift = 0.03f;
    [Tooltip("도구 손잡이가 손바닥을 비스듬히 지나는 각도(도). 클수록 손목이 손잡이 뒤쪽으로 내려와 덜 꺾인다")]
    [SerializeField, Range(0f, 60f)] float gripTilt;
    [Tooltip("도구를 쥔 동안 소매가 팔꿈치 쪽으로 꺾이는 최대 각도(도). 손은 손잡이에 그대로 있다")]
    [SerializeField, Range(0f, 80f)] float maxWristBend = 55f;
    [Tooltip("도구 손잡이를 따라 손을 옮기는 거리(m, 엄지 쪽 +). 손으로 든 재료에는 적용하지 않음(HandCarry에서 조절)")]
    [SerializeField] float slide;

    [Header("움직임")]
    [SerializeField, Min(0.05f)] float reachSeconds = 0.35f;
    [Tooltip("도구·광석·검을 집고 놓을 때만 뻗기·쥐기·풀기·회수 시간에 곱하는 배율(1 = 그대로). 크랭크·조립 파츠·조수 볼에는 적용하지 않음")]
    [SerializeField, Range(0.3f, 1f)] float pickPace = 1f;
    [Tooltip("장작·보석을 집을 때 뻗기·회수 시간에 곱하는 배율(pickPace 대신)")]
    [SerializeField, Range(0.2f, 1f)] float swiftPace = 0.45f;
    [Tooltip("장작·보석을 집을 때 손가락을 오므리는 시간(초). 손이 닿는 순간에 맞춰 미리 오므리기 시작함")]
    [SerializeField, Min(0.02f)] float swiftClose = 0.08f;
    [Header("일반 타격 떨림(이 손만, 쥔 도구는 그대로)")]
    [SerializeField, Min(0f)] float joltDistance = 0.003f;
    [Tooltip("떨림 횟수(초당)")]
    [SerializeField, Min(1f)] float joltFrequency = 24f;
    [Tooltip("떨림이 1/e로 줄어드는 시간(초). 5배가 지나면 끝")]
    [SerializeField, Min(0.01f)] float joltDecay = 0.03f;
    [Tooltip("뻗을 때 위로 볼록한 높이(m)")]
    [SerializeField, Min(0f)] float reachArc = 0.06f;

    [Header("손바닥 받침(파츠를 쌓아 듦)")]
    [Tooltip("손바닥을 위로 폈을 때 손목의 카메라 기준 위치(m)")]
    [SerializeField] Vector3 palmPosition = new Vector3(-0.24f, -0.36f, 0.58f);

    [Header("빈손 대기(정지해 있을 때만, 이 손만)")]
    [Tooltip("손목이 오르내리는 폭(m, 가운데에서 한쪽)")]
    [SerializeField, Min(0f)] float swayHeight = 0.0075f;
    [Tooltip("손목이 기우는 각도(도: 앞뒤, 옆)")]
    [SerializeField] Vector2 swayTilt = new Vector2(2.4f, 1.8f);
    [Tooltip("한 번 오르내리는 시간(초). 두 손을 다르게 두면 동시에 반복되지 않음")]
    [SerializeField, Min(0.5f)] float swaySeconds = 4.4f;
    [Tooltip("시작 위치(주기 대비 0~1). 두 손을 다르게")]
    [SerializeField, Range(0f, 1f)] float swayPhase;
    [Tooltip("멈춘 뒤 서서히 시작하고, 걷기 시작하면 서서히 그치는 시간(초)")]
    [SerializeField, Min(0.05f)] float swayFade = 0.7f;
    [Tooltip("이보다 빨리 움직이면 걷는 중으로 봄(m/s)")]
    [SerializeField, Min(0f)] float swayStillSpeed = 0.1f;

    float _sway, _swayTime;   // 대기 움직임 세기(0~1), 지난 시간
    Vector3 _viewerAt;
    Mode _mode;
    Transform _anchor;   // 지금 쥔 손잡이(도구 또는 재료)
    HammerRig _hammer;
    TongsJaw _jaw;
    Quaternion _toolGrip;   // 손잡이 점 기준 손 회전(든 뒤)
    bool _straight;   // 위로 볼록한 호 없이 곧게 뻗고 돌아옴(덩어리·장작)
    bool _holdingOre, _approach;   // _approach: 광석에 다가가는 중(손은 들고 다닐 각도, 닿으면 그 각도로 고정)
    Vector3 _axis;
    float _radius;
    Pose _from;
    float? _over;   // 이번 이동이 지나갈 높이(없으면 바로)
    float _blend = 1f, _bend, _bendFrom;   // 손목 꺾임 정도(0 = 편 손목)
    bool _swift;   // 이번 이동은 바로 출발해 끝에서 느려짐(장작·보석 집기)
    float _pace = 1f;   // 지금 쥔 것의 시간 배율: 쥘 때 정하고 놓을 때도 같은 값
    float _jolt = -1f;   // 일반 타격 떨림 경과(초, 음수 = 없음)
    float _backUp;   // 손등 하늘 맞춤 정도(0~1)
    Pose? _still;   // 쥔 것을 떨어뜨리는 동안 손이 머무는 자세(카메라 기준). 떨어지는 것을 따라가지 않게

    /// <summary>쥔 채 손등을 하늘 쪽으로 유지: 손잡이 축을 중심으로만 돌려 맞춰, 도구가 굴러도 손은 구르지 않는다(연마 중 크랭크).</summary>
    public bool KeepBackUp { get; set; }
    Transform _pinch;   // 엄지·검지로 집은 점(조수 볼·보석). 있으면 손이 이 점을 따라간다
    Quaternion _pinchRotation;   // 집은 점 기준 손 회전
    /// <summary>엄지·검지 사이 점(월드).</summary>
    public Vector3 PinchPoint => transform.TransformPoint(fingers.PinchLocal);

    /// <summary>빈손으로 point까지 뻗어 엄지·검지로 집는다. 손가락은 fingerDir, 손등은 backDir 쪽. 이후 point의 위치와 회전을 따라가고 Release로 놓는다. pick = 들고 다닐 물건을 집음(집기 배율 적용). fine = 보석처럼 작은 물체: 엄지·검지 끝으로만 집음. swift = 빠른 집기(닿는 순간 끝남).</summary>
    public IEnumerator Pinch(Transform point, Vector3 fingerDir, Vector3 backDir, float radius = 0.006f, bool pick = false, bool fine = false, bool swift = false)
    {
        if (swift) Hasten(); else Pace(pick ? pickPace : 1f);
        _pinch = point;
        _anchor = null; _jaw = null; _hammer = null;
        _holdingOre = _approach = _straight = false;
        _pinchRotation = Quaternion.Inverse(point.rotation) * Quaternion.LookRotation(fingerDir, backDir) * Quaternion.Inverse(Quaternion.LookRotation(fingers.FingerLocal, fingers.BackLocal));
        fingers.Ready(fine);
        if (swift) { yield return Reach(() => fingers.Pinch(point.position, PinchTurn * fingers.ThumbLocal, radius)); yield break; }
        yield return Blend(Mode.Held);
        fingers.Pinch(point.position, PinchTurn * fingers.ThumbLocal, radius);
        while (fingers.Moving) yield return null;
    }

    Quaternion PinchTurn => _pinch.rotation * _pinchRotation;

    bool _offer;   // 손바닥을 위로 편 중
    /// <summary>빈손을 앞으로 내밀어 손바닥을 위로 편다. 고개를 숙이거나 들어도 손바닥은 수평이고, Release로 돌아온다.</summary>
    public IEnumerator Offer()
    {
        Pace(pickPace);
        SetOffer();
        return Blend(Mode.Held);
    }

    /// <summary>Offer를 빠르게 시작만 한다(기다리지 않음).</summary>
    public void OfferNow()
    {
        Hasten();
        SetOffer();
        Begin(Mode.Held);
    }

    void SetOffer()
    {
        _offer = true;
        _anchor = null; _jaw = null; _hammer = null; _pinch = null;
        _holdingOre = _approach = _straight = false;
        fingers.Ready();
    }

    Pose OfferPose => new Pose(viewer.TransformPoint(palmPosition),
        Body * Quaternion.LookRotation(Vector3.forward, Vector3.down) * Quaternion.Inverse(Quaternion.LookRotation(fingers.FingerLocal, fingers.BackLocal)));

    /// <summary>위로 편 손바닥에 물건이 놓이는 점과 몸 방향(월드, 이번 프레임 카메라 기준).</summary>
    public Pose PalmTop
    {
        get
        {
            var palm = OfferPose;
            return new Pose(palm.position + palm.rotation * Vector3.Scale(fingers.PalmLocal + fingers.FingerLocal * fingerShift, transform.lossyScale) + Vector3.up * palmGap, Body);
        }
    }

    Quaternion Body => Quaternion.Euler(0f, viewer.eulerAngles.y, 0f);

    WristJoint _wrist;

    void Start() => _wrist = new WristJoint(transform, -fingers.FingerLocal);   // GloveFingers.Awake 뒤

    /// <summary>도구가 작업대에 놓였을 때 손이 쥐는 점(월드).</summary>
    public Vector3 RestPoint { get; private set; }
    /// <summary>진열대를 옮김: 놓인 도구를 쥐는 점도 함께.</summary>
    public void MoveRest(RigidMove move) => RestPoint = move.Point(RestPoint);
    /// <summary>도구가 지금 놓인 자리에서 손이 쥐는 점(월드, 임시로 세워 둔 도구용).</summary>
    public Vector3 ToolPoint => anchor.position + anchor.rotation * handleAxis.normalized * slide;

    void Awake()
    {
        RestPoint = ToolPoint;
        _idle = new Pose(viewer.InverseTransformPoint(transform.position),
            Quaternion.Inverse(viewer.rotation) * transform.rotation);
    }

    /// <summary>광석을 든 손의 회전(월드).</summary>
    public Quaternion OreRotation => viewer.rotation * _idle.rotation;
    /// <summary>쥔 것 기준 손 회전. 쥔 뒤에는 바뀌지 않는다.</summary>
    public Quaternion InHand => _toolGrip;
    /// <summary>쥔 것을 따라간 손목 위치(월드).</summary>
    public Vector3 HeldWrist => GripPose().position;
    /// <summary>손이 rot으로 돌아 있을 때 손목에서 쥔 점까지(월드).</summary>
    public Vector3 WristToGrip(Quaternion rot) =>
        rot * Vector3.Scale(fingers.PalmLocal + fingers.FingerLocal * fingerShift, transform.lossyScale) - rot * fingers.BackLocal * (_radius + palmGap);

    /// <summary>빈손으로 손잡이까지 뻗은 뒤 손가락을 오므려 쥔다. 이후 도구를 따라간다.</summary>
    public IEnumerator Grab() => Grab(anchor, handleAxis, handleRadius, pickPace);

    /// <summary>손으로 재료의 grip 점(축 = 로컬 z, 반지름 radius)을 쥔다. held = 들고 다닐 쥔 점의 자세(몸 기준), 덩어리는 null(손이 OreRotation 그대로 감싸 쥠). pick = 재료를 집음(집기 배율 적용), 크랭크는 false. straight = 덩어리처럼 곧게 뻗음. over = 이 높이(월드 y)를 지나 위에서 내려가 쥠(둘레가 막힌 받침대). swift = 빠른 집기(닿는 순간 끝남).</summary>
    public IEnumerator Grab(Transform grip, float radius, Pose? held, bool pick = true, bool straight = false, float? over = null, bool swift = false)
    {
        _over = over;
        _anchor = grip;
        _holdingOre = _approach = held == null;
        _straight = straight || held == null;
        if (held is Pose p) _toolGrip = Quaternion.Inverse(p.rotation) * GripRotation(p.rotation * Vector3.forward, Vector3.ProjectOnPlane(elbow - p.position, p.rotation * Vector3.forward));
        return Grab(grip, Vector3.forward, radius, pick ? pickPace : 1f, swift);
    }

    void Pace(float pace)
    {
        _swift = false;
        _pace = pace;
        fingers.Haste = 1f / pace;
    }

    /// <summary>장작·보석 집기의 빠르기로.</summary>
    void Hasten()
    {
        _swift = true;
        _pace = swiftPace;
        fingers.Haste = fingers.CloseSeconds / swiftClose;
    }

    /// <summary>손을 뻗고, 닿는 순간 다 오므려지도록 도착 전에 close를 부른다. close는 손이 도착할 자세에서 계산한다.</summary>
    IEnumerator Reach(System.Action close)
    {
        Begin(Mode.Held);
        while ((1f - _blend) * reachSeconds * _pace > swiftClose) yield return null;
        var now = new Pose(transform.position, transform.rotation);
        var end = GripPose();
        transform.SetPositionAndRotation(end.position, end.rotation);
        close();
        transform.SetPositionAndRotation(now.position, now.rotation);
        while (_blend < 1f || fingers.Moving) yield return null;
        _over = null;
    }

    IEnumerator Grab(Transform grip, Vector3 axis, float radius, float pace, bool swift = false)
    {
        if (swift) Hasten(); else Pace(pace);
        _anchor = grip;
        if (grip == anchor) _holdingOre = _approach = _straight = false;
        // 집게는 두 손잡이가 늘어선 방향(모델 로컬 x)을 손목 쪽으로 고정한다. 손잡이 점이 모델과 함께 돌아 쥔 뒤에는 손이 손잡이 위에서 돌지 않는다.
        _jaw = grip.GetComponentInParent<TongsJaw>();
        if (_jaw) _toolGrip = GripRotation(axis.normalized, Vector3.right);
        _hammer = grip.GetComponentInParent<HammerRig>();
        if (_hammer) SetHammerGrip(axis.normalized);
        _axis = axis;
        _radius = radius;
        fingers.Ready();
        if (swift) { yield return Reach(CloseFingers); yield break; }
        yield return Blend(Mode.Held);
        if (_approach) _toolGrip = Quaternion.Inverse(_anchor.rotation) * transform.rotation;
        _approach = false;
        CloseFingers();
        while (fingers.Moving) yield return null;
    }

    /// <summary>지금 손 자세에서 손가락을 손잡이 굵기에 맞춰 오므린다.</summary>
    void CloseFingers()
    {
        var gripAxis = _holdingOre ? transform.rotation * fingers.ThumbLocal : _anchor.rotation * _axis;
        if (_jaw)
        {
            var side = _anchor.rotation * Vector3.left;   // 손목 쪽 막대 → 손가락 쪽 막대
            fingers.Grip(GripPoint() - side * (_jaw.ClosedHandleGap * 0.5f), gripAxis, _radius, side, _jaw.HandleGap);
        }
        else fingers.Grip(_anchor.position, gripAxis, _radius);
    }

    /// <summary>망치를 들고 있을 때 이 손(장갑 루트)이 있을 자세(월드, 지금 시선 기준). 망치를 쥐지 않아도 같은 값을 계산한다(집게만 든 왼손의 반전 기준).</summary>
    public Pose HammerCarryPose(HammerRig hammer)
    {
        var rig = hammer.transform;
        var carry = hammer.CarryLocal;
        var toCarry = carry.rotation * Quaternion.Inverse(rig.rotation);
        var held = toCarry * anchor.rotation;
        var position = carry.position + toCarry * (anchor.position - rig.position);
        var axis = held * handleAxis.normalized;
        var rot = viewer.rotation * GripRotation(axis, Vector3.ProjectOnPlane(elbow - position, axis), true);   // SetHammerGrip과 같은 쥔 회전
        var worldAxis = viewer.rotation * axis;
        var wristToGrip = rot * Vector3.Scale(fingers.PalmLocal + fingers.FingerLocal * fingerShift, transform.lossyScale) - rot * fingers.BackLocal * (handleRadius + palmGap);
        return new Pose(viewer.TransformPoint(position) + worldAxis * slide - wristToGrip, rot);
    }

    /// <summary>망치를 든 뒤의 손 회전을 미리 정한다: 드는 자세에서 손목이 팔꿈치 쪽. 진열대에 걸린 망치도 손목이 팔꿈치 쪽인 채로 쥐고(GripPose), 드는 동안 망치가 손안에서 돌아 이 각도로 고정된다.</summary>
    void SetHammerGrip(Vector3 axis)
    {
        var rig = _hammer.transform;
        var carry = _hammer.CarryLocal;
        var held = carry.rotation * Quaternion.Inverse(rig.rotation) * _anchor.rotation;
        var position = carry.position + carry.rotation * Quaternion.Inverse(rig.rotation) * (_anchor.position - rig.position);
        _toolGrip = Quaternion.Inverse(held) * GripRotation(held * axis, Vector3.ProjectOnPlane(elbow - position, held * axis));    }

    /// <summary>손가락을 풀어 놓고, 손목이 돌아오는 동안 빈손 자세로 바뀐다. still = 쥔 것이 떨어져도 따라가지 않고 그 자리에서 폄. over = 이 높이(월드 y)까지 위로 빠져나온 뒤 돌아옴.</summary>
    public IEnumerator Release(bool still = false, float? over = null)
    {
        _over = over;
        if (still) _still = new Pose(viewer.InverseTransformPoint(transform.position), Quaternion.Inverse(viewer.rotation) * transform.rotation);
        Pace(_swift ? pickPace : _pace);
        fingers.Loosen();
        while (fingers.Moving) yield return null;
        fingers.Relax();
        yield return Blend(Mode.Idle);
        _holdingOre = _straight = false;
        _pinch = null;
        _offer = false;
    }

    /// <summary>쥔 것을 놓고 손을 거두기 시작만 한다. 기다리지 않으므로 거두는 도중에 바로 다음 것을 집을 수 있다.</summary>
    public void Withdraw()
    {
        Hasten();
        _over = null;
        fingers.Loosen();
        fingers.Relax();
        Begin(Mode.Idle);
        _pinch = null;
        _offer = _holdingOre = false;
    }

    IEnumerator Blend(Mode mode)
    {
        Begin(mode);
        while (_blend < 1f) yield return null;
        _over = null;
    }

    void Begin(Mode mode)
    {
        _from = new Pose(transform.position, transform.rotation);
        _mode = mode;
        _still = null;
        _bendFrom = _bend;
        _blend = 0f;
        _sway = 0f;   // 지금 자세(_from)에 이미 들어 있어 이어지고, 빈손으로 돌아온 뒤 0부터 다시 시작
    }

    void LateUpdate()
    {
        var to = _mode == Mode.Held
            ? _still is Pose still ? new Pose(viewer.TransformPoint(still.position), viewer.rotation * still.rotation) : GripPose()
            : RestPose;
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / (reachSeconds * _pace));
            float s = _swift ? _blend * (2f - _blend) : _blend * _blend * (3f - 2f * _blend);
            var position = Vector3.Lerp(_from.position, to.position, s);
            if (_over is float top)
            {
                var low = _mode == Mode.Held ? to.position : _from.position;   // 막힌 자리 쪽
                position = PoseTween.Over(_from.position, to.position, new Vector3(low.x, top, low.z), s);
            }
            else if (!_straight) position += Vector3.up * (reachArc * 4f * s * (1f - s));
            to = new Pose(position, Quaternion.Slerp(_from.rotation, to.rotation, s));
        }
        else if (_mode == Mode.Idle) to = Sway(to);
        if (_jolt >= 0f) to.position += Vector3.up * JoltOffset();
        transform.SetPositionAndRotation(to.position, to.rotation);
        _backUp = Mathf.MoveTowards(_backUp, KeepBackUp && _mode == Mode.Held ? 1f : 0f, Time.deltaTime / reachSeconds);
        _bend = Mathf.SmoothStep(_bendFrom, _mode == Mode.Held && _anchor == anchor ? 1f : 0f, _blend);
        _wrist.Aim(Elbow, maxWristBend, _bend);
        if (_jaw && _mode == Mode.Held) fingers.SetGap(_jaw.HandleGap);
    }

    /// <summary>빈손 자세에 느린 대기 움직임을 섞는다. 보이는 자세에만 더하므로 RestPose를 쓰는 계산은 그대로다.</summary>
    Pose Sway(Pose rest)
    {
        float dt = Time.deltaTime;
        if (dt > 0f)   // 일시 정지 중엔 멈춘 자세 그대로
        {
            bool still = (viewer.position - _viewerAt).sqrMagnitude <= swayStillSpeed * swayStillSpeed * dt * dt;
            _viewerAt = viewer.position;
            _sway = Mathf.MoveTowards(_sway, still ? 1f : 0f, dt / swayFade);
            _swayTime += dt;
        }
        var s = IdleSway.At(_swayTime / swaySeconds + swayPhase) * Mathf.SmoothStep(0f, 1f, _sway);
        return new Pose(rest.position + viewer.up * (s.x * swayHeight),
            viewer.rotation * Quaternion.Euler(s.y * swayTilt.x, 0f, s.z * swayTilt.y) * Quaternion.Inverse(viewer.rotation) * rest.rotation);
    }

    /// <summary>망치가 닿은 순간 이 손만 짧고 약하게 위아래로 떤다.</summary>
    public void Jolt() => _jolt = 0f;

    float JoltOffset()
    {
        _jolt += Time.deltaTime;
        float y = joltDistance * Mathf.Exp(-_jolt / joltDecay) * Mathf.Sin(_jolt * joltFrequency * 2f * Mathf.PI);
        if (_jolt > joltDecay * 5f) _jolt = -1f;
        return y;
    }

    /// <summary>제 도구(집게·망치)를 쥐었거나 쥐러 뻗는 중.</summary>
    public bool OnTool => _mode == Mode.Held && _anchor == anchor;

    /// <summary>빈손으로 쉬는 중(뻗거나 돌아오는 중이 아님).</summary>
    public bool Resting => _mode == Mode.Idle && _blend >= 1f;

    /// <summary>이번 프레임 카메라 기준의 빈손 자세(월드). 아직 갱신 전인 transform보다 한 프레임 앞선다.</summary>
    public Pose RestPose => new Pose(viewer.TransformPoint(_idle.position), viewer.rotation * _idle.rotation);

    /// <summary>손바닥에 댈 손잡이 점. 집게가 벌어지면 손목 쪽 손잡이를 따라가, 손가락만 펴지고 손바닥은 붙어 있다.</summary>
    Vector3 GripPoint() => _jaw ? _anchor.position + _anchor.rotation * Vector3.right * ((_jaw.HandleGap - _jaw.ClosedHandleGap) * 0.5f) : _anchor.position;

    /// <summary>손잡이를 쥔 장갑 루트 자세(월드). 엄지 = 손잡이 축, 손목(손가락 반대쪽) = 팔꿈치 쪽.</summary>
    Pose GripPose()
    {
        if (_offer) return OfferPose;
        if (_pinch) return new Pose(_pinch.position - PinchTurn * Vector3.Scale(fingers.PinchLocal, transform.lossyScale), PinchTurn);
        var axis = (_anchor.rotation * _axis).normalized;
        var rot = _approach ? OreRotation : _anchor.rotation * _toolGrip;
        if (_hammer && _hammer.Lift < 1f) rot = Quaternion.Slerp(GripRotation(axis, Vector3.ProjectOnPlane(Elbow - _anchor.position, axis)), rot, _hammer.Lift);
        if (_backUp > 0f && !_approach) rot = Quaternion.Slerp(rot, BackUp(rot, axis), _backUp);
        return new Pose(GripPoint() + axis * (_anchor == anchor ? slide : 0f) - WristToGrip(rot), rot);
    }

    /// <summary>rot을 손잡이 축(axis) 둘레로만 돌려 손등이 하늘 쪽을 향하게 한 회전.</summary>
    Quaternion BackUp(Quaternion rot, Vector3 axis)
    {
        var back = Vector3.ProjectOnPlane(rot * fingers.BackLocal, axis);
        var up = Vector3.ProjectOnPlane(Vector3.up, axis);
        if (back.sqrMagnitude < 1e-6f || up.sqrMagnitude < 1e-6f) return rot;
        return Quaternion.AngleAxis(Vector3.SignedAngle(back, up, axis), axis) * rot;
    }

    /// <summary>같은 쪽 팔꿈치(월드). 고개를 숙여도 몸 기준으로 그대로다.</summary>
    Vector3 Elbow => viewer.position + Quaternion.Euler(0f, viewer.eulerAngles.y, 0f) * elbow;

    Quaternion GripRotation(Vector3 axis, Vector3 wrist) => GripRotation(axis, wrist, _anchor == anchor);

    Quaternion GripRotation(Vector3 axis, Vector3 wrist, bool tilt)
    {
        var rot = Quaternion.LookRotation(axis, wrist) * Quaternion.Inverse(Quaternion.LookRotation(fingers.ThumbLocal, -fingers.FingerLocal));
        if (tilt) rot = Quaternion.AngleAxis(gripTilt, Vector3.Cross(wrist, -axis)) * rot;
        return rot;
    }
}
