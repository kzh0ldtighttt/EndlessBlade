using UnityEngine;

/// <summary>3차 작업 연마대(씬 연결): 크랭크·숫돌 회전, 칼날 위치·면, 접촉 불꽃. 판정은 Core(CrankSpin·GrindStroke), 진행은 ForgingController(세션)가 맡는다.
/// 입력 장치를 모르고, PC는 DesktopControls가 Drive로 넘긴다: 크랭크를 잡고(grab) 흔들면(shake) 숫돌이 돌고, slide로 칼날을 좌우로 옮겨 숫돌에 닿을 곳을 고르고,
/// roll로 앞·뒷면을 돌리며, 숫돌이 touchRatio 이상으로 돌 때 press 동안 칼날이 숫돌에 닿는다. 닿은 채 밑동 → 칼끝을 끝까지 지나면 스트로크 한 번.
/// 칼날 길이 방향 = contact.forward(칼끝 쪽, 플레이어 오른쪽). 칼날이 오른쪽으로 가면 닿는 곳은 밑동 쪽으로 옮겨 간다.</summary>
public class GrindingStation : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] WorkStation station;
    [SerializeField] OreView ore;
    [SerializeField] Camera view;
    [Tooltip("숫돌(회전축 = 로컬 axle)")]
    [SerializeField] Transform wheel;
    [Tooltip("크랭크 회전 피벗(숫돌 축 끝, 회전축 = 로컬 axle)")]
    [SerializeField] Transform crank;
    [SerializeField] Vector3 axle = Vector3.right;
    [Tooltip("크랭크 손잡이 판정(우클릭으로 잡음)")]
    [SerializeField] Collider crankGrip;
    [Tooltip("숫돌 꼭대기 접촉점. forward = 칼날 길이 방향(칼끝 쪽)")]
    [SerializeField] Transform contact;
    [Tooltip("닿는 동안 접촉점에서 튀길 불똥(타격 불똥과 같은 컴포넌트)")]
    [SerializeField] StrikeSparks sparks;
    [Tooltip("닿는 동안 불똥을 튀기는 간격(초)")]
    [SerializeField, Min(0.02f)] float sparkInterval = 0.07f;

    [Header("크랭크")]
    [Tooltip("잡고 흔든 양(화면 높이 비율)당 오르는 속도(초당 회전)")]
    [SerializeField, Min(0f)] float crankGain = 4f;
    [Tooltip("최고 속도(초당 회전)")]
    [SerializeField, Min(0.1f)] float maxSpeed = 2f;
    [Tooltip("손을 떼면 줄어드는 속도(초당 회전/초)")]
    [SerializeField, Min(0f)] float drag = 0.35f;
    [Tooltip("칼날을 댈 수 있는 숫돌 속도(최고 속도 대비)")]
    [SerializeField, Range(0f, 1f)] float touchRatio = 0.6f;

    [Header("칼날")]
    [Tooltip("좌우 이동 속도(m/초)")]
    [SerializeField, Min(0.01f)] float slideSpeed = 0.35f;
    [Tooltip("앞·뒷면을 돌리는 시간(초)")]
    [SerializeField, Min(0.05f)] float rollSeconds = 0.35f;
    [Tooltip("숫돌에 대지 않을 때 띄우는 간격(m)")]
    [SerializeField, Min(0f)] float hoverGap = 0.012f;
    [Tooltip("칼날이 목표 자세를 따라가는 빠르기(클수록 바로)")]
    [SerializeField, Min(1f)] float follow = 14f;

    readonly GrindStroke _stroke = new GrindStroke();
    CrankSpin _spin;
    Quaternion _wheelRest, _crankRest;
    float _u, _face, _faceTarget, _gap, _root, _tip, _midY, _half;
    float _slide, _shake, _sparkTimer;
    int _roll;
    bool _press, _grabbing, _active, _touching;

    /// <summary>연마대 작업 모드이고 칼날이 연마대 위에 있음(입력을 받음).</summary>
    public bool Active => forging.Station == station.Stand && forging.OnGrinder;
    public float WheelRatio => _spin.Ratio;
    public bool Touching => _touching;
    /// <summary>숫돌이 닿는 칼날 위치(0 = 밑동, 1 = 칼끝).</summary>
    public float ContactU => _u;
    public float StrokeProgress => _stroke.Current;

    void Awake()
    {
        _spin = new CrankSpin(crankGain, maxSpeed, drag);
        _wheelRest = wheel.localRotation;
        _crankRest = crank.localRotation;
    }

    /// <summary>이번 프레임 입력. slide = 칼날 좌우(+1 오른쪽), roll = 면 돌리기(+1/-1, 누른 프레임만), press = 숫돌에 대기,
    /// grab = 잡기 시작(누른 프레임), holding = 잡고 있음, pointer = 화면 점, shake = 이번 프레임 위아래 이동(픽셀).</summary>
    public void Drive(float slide, int roll, bool press, bool grab, bool holding, Vector2 pointer, float shake)
    {
        _slide = slide;
        if (roll != 0) _roll = roll;
        _press = press;
        if (grab) _grabbing = crankGrip && crankGrip.Raycast(view.ScreenPointToRay(pointer), out _, 10f);   // 누른 순간만 판정
        _grabbing &= holding;
        _shake = _grabbing ? shake / Mathf.Max(1, Screen.height) : 0f;
    }

    void Update()
    {
        _spin.Tick(Time.deltaTime, _shake);
        _shake = 0f;
        wheel.localRotation = _wheelRest * Quaternion.AngleAxis(_spin.Angle, axle);
        crank.localRotation = _crankRest * Quaternion.AngleAxis(_spin.Angle, axle);
        bool active = Active;
        if (active && !_active) Begin();
        _active = active;
        if (!active) { SetTouching(false); _press = false; _slide = 0f; _roll = 0; return; }
        Work(Time.deltaTime);
    }

    /// <summary>작업 시작: 칼날의 지금 자리에서 숫돌이 닿을 위치를 읽는다(올려놓은 자세에서 튀지 않게).</summary>
    void Begin()
    {
        Measure();   // 연마 중엔 칼날 형태가 바뀌지 않으므로 한 번만
        _u = Mathf.InverseLerp(_root, _tip, Vector3.Dot(contact.position - ore.transform.position, contact.forward));
        _face = _faceTarget = Vector3.Dot(ore.transform.up, Vector3.up) < 0f ? 180f : 0f;
        _gap = hoverGap;
        _grabbing = false;
    }

    void Work(float dt)
    {
        float length = Mathf.Max(0.05f, _tip - _root);
        if (_roll != 0 && Mathf.Approximately(_face, _faceTarget)) _faceTarget += 180f * _roll;
        _roll = 0;
        _face = Mathf.MoveTowards(_face, _faceTarget, 180f / rollSeconds * dt);
        bool rolling = !Mathf.Approximately(_face, _faceTarget);
        _u = Mathf.Clamp(_u - _slide * slideSpeed / length * dt, -0.15f, 1.15f);   // 칼날이 오른쪽(칼끝 쪽)으로 가면 닿는 곳은 밑동 쪽
        bool onBlade = _u >= 0f && _u <= 1f;
        SetTouching(_press && !rolling && onBlade && _spin.Ratio >= touchRatio);
        if (_stroke.Step(_u, _touching)) forging.RegisterStroke();
        _gap = Mathf.MoveTowards(_gap, _touching ? 0f : hoverGap, hoverGap * 8f * dt);
        if (_touching && sparks && (_sparkTimer -= dt) <= 0f)
        {
            _sparkTimer = sparkInterval;
            sparks.Play(contact.position, _spin.Ratio);
        }

        var rot = Quaternion.LookRotation(contact.forward, Vector3.up) * Quaternion.AngleAxis(_face, Vector3.forward);
        var center = new Vector3(0f, _midY, _root + _u * length);
        var target = contact.position + Vector3.up * (_half + _gap) - rot * center;
        float k = 1f - Mathf.Exp(-follow * dt);
        var t = ore.transform;
        t.SetPositionAndRotation(Vector3.Lerp(t.position, target, k), Quaternion.Slerp(t.rotation, rot, k));
    }

    /// <summary>칼날(지금 보이는 형태)의 밑동·칼끝 z, 두께 가운데 y와 반두께(칼날 로컬).</summary>
    void Measure()
    {
        float zMin = float.MaxValue, zMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
        foreach (var p in ore.ShapePoints)
        {
            zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z);
            yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
        }
        _root = zMin; _tip = zMax; _midY = (yMin + yMax) * 0.5f; _half = (yMax - yMin) * 0.5f;
    }

    void SetTouching(bool touching)
    {
        if (touching && !_touching) _sparkTimer = 0f;
        _touching = touching;
    }
}
