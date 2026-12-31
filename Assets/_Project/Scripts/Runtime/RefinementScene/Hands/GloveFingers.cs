using UnityEngine;

/// <summary>장갑 손가락(뼈 이름: thumb/index/middle/ring/pinky + 1~3, 끝점 _tip)의 동작: 빈손(Relax, 가볍게 굽힘) → 준비(Ready) → 감싸 쥠(Grip) → 풀기(Loosen) → 빈손.
/// 네 손가락은 손바닥 쪽으로, 엄지는 뿌리가 바깥에서 손바닥 아래로 돌아 맞선 뒤 가운데·끝 마디 순서로 굽어 손잡이를 감싼다.
/// 굽히는 양은 손잡이에 닿을 때까지로 계산하므로 손잡이 굵기와 집게 벌림(SetGap)에 맞춰 손가락이 함께 벌어지고 오므려진다.</summary>
public class GloveFingers : MonoBehaviour
{
    const int Fingers = 5;
    static readonly string[] Names = { "thumb", "index", "middle", "ring", "pinky" };

    [Tooltip("손등이 향하는 방향(장갑 루트 로컬)")]
    [SerializeField] Vector3 backLocal = Vector3.up;
    [Tooltip("네 손가락을 최대로 굽힌 각도(도): 첫째·둘째·셋째 마디")]
    [SerializeField] Vector3 fingerCurl = new Vector3(80f, 95f, 65f);
    [Tooltip("엄지를 최대로 굽힌 각도(도): 뿌리(굽히지 않음)·가운데·끝 마디")]
    [SerializeField] Vector3 thumbCurl = new Vector3(0f, 55f, 75f);
    [Tooltip("쥘 때 엄지 뿌리: 손바닥 아래로 돌려 손가락과 맞서게 하는 각도(x), 손가락 반대쪽으로 벌리는 각도(y)(도)")]
    [SerializeField] Vector2 thumbOppose = new Vector2(50f, 20f);
    [Tooltip("다가가는 동안의 엄지 뿌리(도, 위와 같은 뜻). 손잡이가 엄지와 손가락 사이로 들어오게 더 벌림")]
    [SerializeField] Vector2 thumbReady = new Vector2(35f, 35f);
    [Tooltip("손가락 뼈에서 장갑 겉면까지(m). 이 거리에서 손잡이에 닿은 것으로 봄")]
    [SerializeField, Min(0f)] float fingerRadius = 0.016f;
    [SerializeField, Min(0f)] float thumbRadius = 0.017f;
    [Tooltip("모을 때 네 손가락 벌림을 줄이는 비율(1 = 가운뎃손가락과 나란히)")]
    [SerializeField, Range(0f, 1f)] float spreadClose = 0.8f;
    [Tooltip("다가가는 동안 미리 굽혀 둘 비율")]
    [SerializeField, Range(0f, 0.5f)] float preCurl = 0.2f;
    [Header("빈손")]
    [Tooltip("빈손일 때 네 손가락을 굽히는 비율: 검지(x) → 새끼손가락(y)으로 갈수록")]
    [SerializeField] Vector2 idleCurl = new Vector2(0.24f, 0.42f);
    [Tooltip("빈손일 때 엄지 뿌리(도, thumbOppose와 같은 뜻. y 음수 = 손가락 쪽으로 붙임)")]
    [SerializeField] Vector2 idleThumb = new Vector2(28f, -14f);
    [Tooltip("빈손일 때 엄지 가운데·끝 마디를 굽히는 비율")]
    [SerializeField, Range(0f, 1f)] float idleThumbCurl = 0.25f;
    [Tooltip("풀린 손이 빈손 자세로 바뀌는 시간(초). 손목이 돌아오는 시간(HandReach.reachSeconds)에 맞춤")]
    [SerializeField, Min(0.01f)] float relaxSeconds = 0.4f;

    [Header("움직임")]
    [Tooltip("펴거나 오므리는 시간(초)")]
    [SerializeField, Min(0.01f)] float closeSeconds = 0.3f;
    [Tooltip("엄지 마디가 뿌리부터 차례로 늦게 움직이는 간격(전체 시간 대비)")]
    [SerializeField, Range(0f, 0.3f)] float thumbDelay = 0.2f;
    [Tooltip("엄지·검지로 집을 때 두 손가락 사이 점: 손바닥 중심에서 손가락 쪽(x)·손바닥 쪽(y) 거리(m, 장갑 로컬)")]
    [SerializeField] Vector2 pinchOffset = new Vector2(0.075f, 0.03f);
    [Tooltip("엄지·검지로 집을 때 나머지 세 손가락을 접는 비율")]
    [SerializeField, Range(0f, 1f)] float pinchFold = 0.7f;
    [Header("작은 물체(보석): 엄지·검지 끝으로만 집음")]
    [Tooltip("두 손끝이 만나는 점: 손바닥 중심에서 엄지 쪽(x)·손바닥 쪽(y)·손가락 쪽(z) 거리(m, 장갑 로컬). 검지 뿌리 바로 앞이라 중지에 닿지 않음")]
    [SerializeField] Vector3 fineOffset = new Vector3(0.058f, 0.075f, 0.04f);
    [Tooltip("엄지 뿌리(도, thumbOppose와 같은 뜻)")]
    [SerializeField] Vector2 fineThumb = new Vector2(70f, -30f);
    [Tooltip("검지 세 마디를 굽히는 비율")]
    [SerializeField] Vector3 fineIndex = new Vector3(0.4f, 0.3f, 0.21f);

    readonly FingerChain[] _chains = new FingerChain[Fingers];
    readonly float[] _spread = new float[Fingers];     // 모을 때 첫 마디를 손등 축으로 돌릴 각도(도)
    readonly Vector3[] _wrap = new Vector3[Fingers];   // 손잡이에 닿을 때까지 굽힌 값
    HandleRods _rods;
    bool _fine;                                        // 작은 물체용 자세(다음 Ready까지)
    float _fineTurn;                                   // 그때 엄지 뿌리를 손바닥 아래로 돌린 각도(물체 두께에 맞춤)
    float _ready, _readyTarget, _grasp, _graspTarget, _idle = 1f, _idleTarget = 1f;

    public bool Moving => _ready != _readyTarget || _grasp != _graspTarget || _idle != _idleTarget;
    /// <summary>바인드 자세 기준 손바닥 중심(네 손가락 첫 마디 평균)·엄지 쪽·손등 방향(장갑 루트 로컬).</summary>
    public Vector3 PalmLocal { get; private set; }
    public Vector3 ThumbLocal { get; private set; }
    /// <summary>손목 → 손가락 뿌리 방향(장갑 루트 로컬, 손등·엄지 축에 수직).</summary>
    public Vector3 FingerLocal { get; private set; }
    public Vector3 BackLocal => backLocal.normalized;
    /// <summary>엄지·검지로 집을 때 손가락 사이 점(장갑 루트 로컬, 스케일 전).</summary>
    public Vector3 PinchLocal => _fine ? PalmLocal + ThumbLocal * fineOffset.x - BackLocal * fineOffset.y + FingerLocal * fineOffset.z : PalmLocal + FingerLocal * pinchOffset.x - BackLocal * pinchOffset.y;

    /// <summary>엄지와 검지로 point(월드)를 집는다(가는 막대 axis·radius에 닿을 때까지 굽힘). 나머지 세 손가락은 가볍게 접는다.</summary>
    public void Pinch(Vector3 point, Vector3 axis, float radius)
    {
        _rods = new HandleRods { Point = transform.InverseTransformPoint(point), Axis = transform.InverseTransformDirection(axis.normalized), Radius = radius };
        _readyTarget = _graspTarget = 1f;
        if (_fine) MeetTips(_rods.Point, radius);
        else
        {
            _wrap[0] = _chains[0].Wrap(_rods, Thumb(thumbOppose));
            _wrap[1] = _chains[1].Wrap(_rods, Spread(1, 1f));
        }
        for (int f = 2; f < Fingers; f++) _wrap[f] = Vector3.one * pinchFold;
        Apply();
    }

    /// <summary>엄지와 검지 끝의 살이 point의 물체(반두께 radius) 겉면에 닿을 때까지 양쪽에서 다가온 자세를 정한다.</summary>
    void MeetTips(Vector3 point, float radius)
    {
        _wrap[0] = Vector3.zero;
        _wrap[1] = fineIndex * (1.4f * Meet(radius + fingerRadius, t => _chains[1].TipGap(Spread(1, 1f), fineIndex * (1.4f * t), point)));
        _fineTurn = FineTurn(Meet(radius + thumbRadius, t => _chains[0].TipGap(Thumb(new Vector2(FineTurn(t), fineThumb.y)), Vector3.zero, point)));
    }

    float FineTurn(float t) => Mathf.Lerp(fineThumb.x - 30f, fineThumb.x + 15f, t);

    /// <summary>벌린 자세(0)에서 오므리며 gap이 reach 안에 처음 드는 정도(0~1). 닿지 못하면 가장 가까운 정도.</summary>
    static float Meet(float reach, System.Func<float, float> gap)
    {
        const int steps = 32;
        float best = 0f, least = float.MaxValue;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, d = gap(t);
            if (d <= reach) return t;
            if (d < least) { least = d; best = t; }
        }
        return best;
    }

    void Awake()
    {
        var palm = Vector3.zero;
        float side = Mathf.Sign(transform.InverseTransformPoint(FingerChain.Deep(transform, "thumb1").position).x);
        ThumbLocal = Vector3.right * side;
        for (int f = 0; f < Fingers; f++)
        {
            // 엄지 경첩 = 손등 축(편 손에서 손바닥 면을 따라 손가락 쪽으로 굽음), 나머지 = 손바닥 쪽
            _chains[f] = new FingerChain(transform, Names[f], BackLocal, f == 0 ? BackLocal * side : Vector3.zero, f == 0 ? thumbCurl : fingerCurl, f == 0 ? thumbRadius : fingerRadius);
            if (f > 0) palm += _chains[f].Point(0) / (Fingers - 1);
        }
        for (int f = 1; f < Fingers; f++) _spread[f] = Vector3.SignedAngle(Direction(f), Direction(2), BackLocal) * spreadClose;
        PalmLocal = palm;
        var hand = transform.InverseTransformPoint(FingerChain.Deep(transform, "hand").position);
        FingerLocal = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(palm - hand, BackLocal), ThumbLocal).normalized;
        Apply();   // 첫 프레임부터 빈손 자세
    }

    /// <summary>빈손 자세로 돌아간다(먼저 Loosen으로 쥔 것을 놓은 뒤).</summary>
    public void Relax()
    {
        _readyTarget = _graspTarget = 0f;
        _idleTarget = 1f;
    }

    /// <summary>쥔 손가락만 연다(엄지는 벌린 준비 자세 그대로).</summary>
    public void Loosen() => _graspTarget = 0f;

    /// <summary>손가락이 움직이는 빠르기 배율(1 = closeSeconds·relaxSeconds).</summary>
    public float Haste { get; set; } = 1f;
    public float CloseSeconds => closeSeconds;

    /// <summary>쥐기 전: 손가락을 모으고 살짝 굽히며 엄지를 벌린다. fine = 작은 물체용(중지부터는 다가갈 때부터 접어 둠).</summary>
    public void Ready(bool fine = false)
    {
        _fine = fine;
        _fineTurn = FineTurn(0f);
        _readyTarget = 1f;
        _idleTarget = 0f;
    }

    /// <summary>손잡이를 감싸 쥔다(월드). gap > 0이면 side 방향으로 그만큼 떨어진 둘째 막대까지 함께 쥔다.</summary>
    public void Grip(Vector3 point, Vector3 axis, float radius, Vector3 side = default, float gap = 0f)
    {
        _rods = new HandleRods
        {
            Point = transform.InverseTransformPoint(point), Axis = transform.InverseTransformDirection(axis.normalized),
            Side = transform.InverseTransformDirection(side), Radius = radius, Gap = gap
        };
        _readyTarget = _graspTarget = 1f;
        Wrap();
    }

    /// <summary>쥔 두 막대의 간격(m)이 바뀌면 손가락을 다시 맞춘다.</summary>
    public void SetGap(float gap)
    {
        if (_graspTarget == 0f || Mathf.Approximately(gap, _rods.Gap)) return;
        _rods.Gap = gap;
        Wrap();
    }

    void Wrap()
    {
        for (int f = 0; f < Fingers; f++) _wrap[f] = _chains[f].Wrap(_rods, f == 0 ? Thumb(thumbOppose) : Spread(f, 1f));
        Apply();
    }

    void Update()
    {
        if (!Moving) return;
        float step = Time.deltaTime * Haste / closeSeconds;
        _ready = Mathf.MoveTowards(_ready, _readyTarget, step);
        _grasp = Mathf.MoveTowards(_grasp, _graspTarget, step);
        _idle = Mathf.MoveTowards(_idle, _idleTarget, _idleTarget > 0f ? Time.deltaTime * Haste / relaxSeconds : step);
        Apply();
    }

    void Apply()
    {
        float ready = Mathf.SmoothStep(0f, 1f, _ready), idle = Mathf.SmoothStep(0f, 1f, _idle);
        var open = _fine ? new Vector2(FineTurn(0f), fineThumb.y) : thumbReady;
        var thumb = Vector2.Lerp(Vector2.Lerp(open * ready, idleThumb, idle), _fine ? new Vector2(_fineTurn, fineThumb.y) : thumbOppose, Stage(0));
        float bend = idleThumbCurl * idle;
        _chains[0].Pose(Thumb(thumb), new Vector3(0f, Mathf.Lerp(bend, _wrap[0].y, Stage(1)), Mathf.Lerp(bend, _wrap[0].z, Stage(2))));
        for (int f = 1; f < Fingers; f++)
        {
            float curl = Mathf.Lerp((_fine && f > 1 ? pinchFold : preCurl) * ready, Mathf.Lerp(idleCurl.x, idleCurl.y, (f - 1f) / (Fingers - 2f)), idle);
            _chains[f].Pose(Spread(f, Mathf.Max(ready, idle)), Vector3.Lerp(Vector3.one * curl, _wrap[f], Mathf.SmoothStep(0f, 1f, _grasp)));
        }
    }

    /// <summary>쥐는 진행을 마디 순서대로 늦춘 값(0~1).</summary>
    float Stage(int joint) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(joint * thumbDelay, 1f - (2 - joint) * thumbDelay, _grasp));

    Quaternion Thumb(Vector2 angles) =>
        Quaternion.AngleAxis(angles.x, Vector3.Cross(ThumbLocal, -BackLocal)) * Quaternion.AngleAxis(angles.y, Vector3.Cross(FingerLocal, ThumbLocal));

    Quaternion Spread(int f, float amount) => Quaternion.AngleAxis(_spread[f] * amount, BackLocal);

    /// <summary>첫 마디 방향(손바닥 면에 투영, 장갑 로컬).</summary>
    Vector3 Direction(int f) => Vector3.ProjectOnPlane(_chains[f].Point(1) - _chains[f].Point(0), BackLocal);
}
