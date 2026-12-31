using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>3차 작업 연마대(씬 연결): 크랭크·숫돌 회전, 집게에 물린 칼날의 위치·면, 접촉 불똥·소리, 오른손 크랭크 파지.
/// 회전은 Core/CrankSpin, 위치별 연마량은 GrindGloss(Core/GrindMap), 진행은 ForgingController(세션)가 맡는다.
/// 입력 장치를 모르고, PC는 DesktopControls가 Drive로 넘긴다: 누른 채(holding) 위아래로 흔들면(shake) 오른손이 쥔 크랭크가 돌아 숫돌이 돌고(무겁게 시작해 속도가 붙을수록 잘 돎), slide로 칼날을 좌우로 옮기고,
/// roll로 앞·뒷면을 돌리며(닿아 있지 않을 때만, 순서는 BladeFlip), press 동안 대기 높이에서 접촉 높이로 내려 숫돌에 댄다. 닿은 면의 숫돌 폭 띠 중 날 몸체(PartDefinition.tang 위쪽)만 갈리고,
/// 전체 연마율은 최고 속도로 덜 갈린 곳에 기준 폭(referenceWidth)만큼 닿는 동안 초당 ratePerSecond씩 오르고, 속도 비율·실제로 겹친 폭(숫돌 폭을 칼날 안으로 자른 것)에 비례한다(Core/GrindBand).
/// 숫돌 폭은 작업을 시작할 때 숫돌 돌 부분의 축 방향 크기를 재므로(축봉·크랭크 제외) 숫돌을 축 방향으로 스케일하면 반영된다. 연마 완료(Ground) 뒤에는 대지 않는다.
/// 칼날 길이 방향 = contact.forward(칼끝 쪽, 플레이어 오른쪽). 칼날이 오른쪽으로 가면 닿는 곳은 밑동 쪽으로 옮겨 간다.</summary>
public class GrindingStation : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] WorkStation station;
    [Tooltip("작업대의 광석들(연마는 지금 광석)")]
    [SerializeField] OreSet ores;
    [SerializeField] Camera view;
    [Tooltip("숫돌(회전축 = 로컬 axle)")]
    [SerializeField] Transform wheel;
    [Tooltip("크랭크 회전 피벗(숫돌 축 끝, 회전축 = 로컬 axle)")]
    [SerializeField] Transform crank;
    [SerializeField] Vector3 axle = Vector3.right;
    [Tooltip("숫돌 꼭대기 접촉점. forward = 칼날 길이 방향(칼끝 쪽)")]
    [SerializeField] Transform contact;
    [Tooltip("닿는 동안 접촉점에서 튀길 불똥(타격 불똥과 같은 컴포넌트)")]
    [SerializeField] StrikeSparks sparks;
    [Tooltip("닿는 동안 불똥을 튀기는 간격(초)")]
    [SerializeField, Min(0.02f)] float sparkInterval = 0.07f;
    [SerializeField] GrindSound sound;
    [Tooltip("크랭크 회전음(속도에 따라 음량·높이, 멈추면 정지). 연마음과 따로")]
    [SerializeField] GrindSound crankSound;

    [Header("손")]
    [Tooltip("크랭크 손잡이를 쥘 오른손")]
    [SerializeField] HandReach rightHand;
    [Tooltip("손이 쥐는 손잡이 점(크랭크 피벗 자식, 축 = 로컬 z = 숫돌 축 방향). 크랭크와 함께 돌지만 방향은 그대로라 손이 손잡이 위에서 돌지 않음")]
    [SerializeField] Transform crankHandle;
    [Tooltip("오른손이 실제로 쥐는 점(crankHandle 자식). 손 위치만 옮길 때 이 점의 로컬 위치를 조절(-z = 플레이어 오른쪽)")]
    [SerializeField] Transform crankGrip;
    [SerializeField, Min(0.005f)] float handleRadius = 0.018f;
    [Tooltip("왼손이 쥔 집게(뒤집을 때 제자리에서 턱만 벌렸다 다시 묾)")]
    [SerializeField] TongsRig tongs;

    [Header("크랭크")]
    [Tooltip("잡고 흔든 양(화면 높이 비율)당 오르는 속도(초당 회전)")]
    [SerializeField, Min(0f)] float crankGain = 4f;
    [Tooltip("최고 속도(초당 회전)")]
    [SerializeField, Min(0.1f)] float maxSpeed = 2f;
    [Tooltip("잡고 돌리는 동안 최고 속도에서 줄어드는 속도(초당 회전/초). 속도 비율만큼만 걸려 멈춰 있을 땐 0(약하게 끌어도 움직이기 시작)")]
    [SerializeField, Min(0f)] float drag = 0.25f;
    [Tooltip("좌클릭을 떼면 줄어드는 속도(초당 회전/초). 클수록 빨리 멈춤")]
    [SerializeField, Min(0f)] float releaseDrag = 1.2f;
    [Tooltip("멈춰 있을 때 가속 배율(0~1). 작을수록 묵직하게 시작하고, 이어 돌리면 곡선으로 1배까지 잘 돌다 최고 속도에 부드럽게 닿음")]
    [SerializeField, Range(0.05f, 1f)] float heavy = 0.3f;
    [Tooltip("멈춰 있을 때 최대 가속(초당 회전/초). 한 번에 크게 흔들어도 이보다 빨리 오르지 않음(시간 기준)")]
    [SerializeField, Min(0.05f)] float accelStart = 0.35f;
    [Tooltip("속도가 절반 넘게 붙은 뒤 최대 가속(초당 회전/초). 멈춰 있을 때 값에서 곡선으로 올라감")]
    [SerializeField, Min(0.05f)] float accelTop = 1f;
    [Tooltip("진입 뒤 처음 몇 초 동안 크랭크 입력(마우스 위아래 픽셀·화면 비율)과 적용 전후 속도를 콘솔에 남김(확인용)")]
    [SerializeField] bool logCrank;

    [Header("칼날")]
    [Tooltip("좌우 이동 속도(m/초)")]
    [SerializeField, Min(0.01f)] float slideSpeed = 0.35f;
    [Tooltip("앞·뒷면을 돌리는 시간(초). 턱을 벌린 사이에 휙 돎")]
    [SerializeField, Min(0.05f)] float rollSeconds = 0.18f;
    [Tooltip("뒤집기 전후로 턱을 벌리는 시간·다시 무는 시간(초, 각각)")]
    [SerializeField, Min(0.03f)] float looseSeconds = 0.12f;
    [Tooltip("숫돌에 대지 않을 때 띄우는 대기 높이(m)")]
    [SerializeField, Min(0f)] float hoverGap = 0.04f;
    [Tooltip("대기 높이 ↔ 접촉 높이를 오가는 속도(m/초)")]
    [SerializeField, Min(0.01f)] float lowerSpeed = 0.3f;
    [Tooltip("칼날이 목표 자세를 따라가는 빠르기(클수록 바로)")]
    [SerializeField, Min(1f)] float follow = 14f;

    [Header("연마")]
    [Tooltip("기준 숫돌 폭(m). 이 폭 전체가 덜 갈린 곳에 닿을 때 ratePerSecond. 실제 폭은 숫돌 모델에서 잼")]
    [FormerlySerializedAs("wheelWidth")]
    [SerializeField, Min(0.005f)] float referenceWidth = 0.084f;
    [Tooltip("최고 속도로 기준 폭만큼 덜 갈린 곳에 닿는 동안 오르는 전체 연마율(초당, 0.02 = 0.5초에 1%)")]
    [SerializeField, Min(0f)] float ratePerSecond = 0.02f;

    [Header("조수의 연마")]
    [Tooltip("조수가 칼날을 길이 방향으로 한 번 오가는 시간(초)과 폭(칼날 길이 대비)")]
    [SerializeField] Vector2 helpStroke = new Vector2(3f, 0.6f);
    [Tooltip("조수가 돌리는 숫돌 속도(최고 속도 대비)")]
    [SerializeField, Range(0.1f, 1f)] float helpSpin = 0.45f;

    OreView _helped;      // 조수가 가는 칼날(없으면 null)
    float _helpRate, _helpTime;
    CrankSpin _spin;
    Quaternion _wheelRest, _crankRest, _handleRotation;
    BladeFlip _flip;
    float _u, _gap, _root, _tip, _midY, _half, _width;
    float _slide, _shake, _shakePixels, _sparkTimer, _logUntil;
    int _roll;
    bool _press, _active, _touching, _holding;

    /// <summary>연마대 작업 모드이고 칼날이 숫돌 위에 있음(입력을 받음).</summary>
    public bool Active => forging.Station == station.Stand && forging.OnGrinder;
    /// <summary>연마를 마친(100%) 칼날을 자동으로 거두는 중(작업 모드가 끝날 때까지).</summary>
    public bool Finishing => forging.Station == station.Stand && forging.Step == ForgeStep.Ground;
    /// <summary>집게가 칼날을 물고 있음.</summary>
    public bool Gripping => tongs.Holding;
    public float WheelRatio => _spin.Ratio;
    public WorkStation Station => station;
    /// <summary>칼날을 뒤집는 중(턱을 벌렸다 다시 물 때까지). 끝날 때까지 작업 종료·감상을 미룬다.</summary>
    public bool Flipping => _flip.Running;
    /// <summary>숫돌 회전축(월드, 단위).</summary>
    public Vector3 AxleWorld => wheel.TransformDirection(axle).normalized;
    /// <summary>숫돌 회전축 위의 점(월드).</summary>
    public Vector3 AxlePoint => wheel.position;
    /// <summary>같은 설정의 크랭크 회전 계산(current = false면 v0.43.0: 최대 가속 0.8→2.0, 잡는 동안 마찰 고정, 감각 비교용).</summary>
    public CrankSpin NewSpin(bool current) => current
        ? new CrankSpin(crankGain, maxSpeed, drag, heavy, releaseDrag, true, accelStart, accelTop, true)
        : new CrankSpin(crankGain, maxSpeed, drag, heavy, releaseDrag, true, 0.8f, 2f);
    /// <summary>칼날이 접촉 높이까지 내려와 숫돌에 닿음.</summary>
    public bool Touching => _touching;
    /// <summary>숫돌이 닿는 칼날 위치(0 = 밑동, 1 = 칼끝).</summary>
    public float ContactU => _u;
    /// <summary>숫돌 위 띄운 간격(m, 0 = 접촉).</summary>
    public float Gap => _gap;
    /// <summary>작업 시작 때 잰 숫돌 연마면 폭(m, 회전축 방향).</summary>
    public float WheelWidth => _width;
    /// <summary>숫돌 쪽(아래)을 향한 칼날 면(0 = 로컬 -y, 1 = +y).</summary>
    OreView ore => ores.Current;
    GrindGloss gloss => ores.Current.Gloss;

    public int DownFace => Vector3.Dot(ore.transform.up, Vector3.up) >= 0f ? 0 : 1;

    void Awake()
    {
        _spin = NewSpin(true);
        _flip = new BladeFlip(tongs, rollSeconds, looseSeconds);
        _wheelRest = wheel.localRotation;
        _crankRest = crank.localRotation;
        AlignHandle();
    }

    /// <summary>크랭크 손잡이 방향을 연마대가 지금 놓인 방향에 맞춘다(시작할 때, 연마대를 옮긴 뒤).</summary>
    public void AlignHandle()
    {
        // 손잡이 축 = 숫돌 쪽(안쪽), 위 = 하늘: 오른손이 엄지를 안쪽에 두고 손등을 위로 쥐면 손목은 늘 플레이어 쪽(손잡이 너머로 뒤집히지 않음).
        // 손잡이는 크랭크와 같이 돌지 않고 이 회전을 유지하므로 한 바퀴 내내 손 자세가 같다.
        var axleWorld = crank.parent.TransformDirection(axle).normalized;
        var inward = Vector3.Project(wheel.position - crankHandle.position, axleWorld);
        _handleRotation = Quaternion.LookRotation(inward.sqrMagnitude > 1e-8f ? inward.normalized : -axleWorld, Vector3.up);
        crankHandle.rotation = _handleRotation;
    }

    /// <summary>이번 프레임 입력. slide = 칼날 좌우(+1 오른쪽), roll = 면 돌리기(+1/-1, 누른 프레임만), press = 숫돌에 대기,
    /// crank = 크랭크를 돌리는 중(누른 채), shake = 이번 프레임 위아래 이동(픽셀).</summary>
    public void Drive(float slide, int roll, bool press, bool crank, float shake)
    {
        _slide = slide;
        if (roll != 0) _roll = roll;
        _press = press;
        _holding = crank;
        _shakePixels = crank ? shake : 0f;
        _shake = crank ? shake / Mathf.Max(1, Screen.height) : 0f;
    }

    /// <summary>입력을 모두 뗀 상태로(감상 중 등 Drive를 부르지 않는 동안). 숫돌은 저절로 느려진다.</summary>
    public void Halt() => Drive(0f, 0, false, false, 0f);

    void Update()
    {
        float before = _spin.Speed;
        bool helping = _helped && _helpRate > 0f;
        if (helping) _shake = _spin.Ratio < helpSpin ? Time.deltaTime : 0f;
        _spin.Tick(Time.deltaTime, _shake, _holding || helping);
        if (logCrank && Time.time < _logUntil && (_shake != 0f || before > 0f))
            Debug.Log($"[크랭크] 잡음 {_holding} 위아래 {_shakePixels:F0}px(화면 {_shake:F3}) 속도 {before:F3} → {_spin.Speed:F3}회전/초");
        _shake = 0f;
        wheel.localRotation = _wheelRest * Quaternion.AngleAxis(_spin.Angle, axle);
        crank.localRotation = _crankRest * Quaternion.AngleAxis(_spin.Angle, axle);
        crankHandle.rotation = _handleRotation;
        bool active = Active;
        if (active != _active) { if (active) Begin(); else End(); }
        _active = active;
        if (active) Work(Time.deltaTime);
        else if (_helped) HelpWork(Time.deltaTime);
        else SetTouching(false);
        sound.Set(_touching, _spin.Ratio);
        if (crankSound) crankSound.Set(true, _spin.Ratio);
    }

    /// <summary>조수가 blade를 숫돌에 올린다. 연마할 차례가 아니면 false.</summary>
    public bool BeginHelp(OreView blade)
    {
        var session = forging.SessionOf(blade);
        if (!session.TryBegin(ForgeTarget.Grind)) return false;
        session.Finish();
        Measure(blade);
        MeasureWheel();
        _helped = blade;
        _helpTime = _helpRate = 0f;
        return true;
    }

    /// <summary>조수가 전체 연마율을 초당 rate(0~1)씩 올린다. 0 = 손을 멈춤.</summary>
    public void Help(float rate) => _helpRate = rate;

    /// <summary>조수가 칼날을 숫돌에서 든다(연마율은 그대로).</summary>
    public void EndHelp()
    {
        if (!_helped) return;
        forging.SessionOf(_helped).Lift();
        _helped = null;
    }

    void HelpWork(float dt)
    {
        bool on = _helpRate > 0f && _spin.Ratio > 0f;
        if (on) _helpTime += dt;
        float length = _tip - _root;
        float u = 0.5f + helpStroke.y * 0.5f * Mathf.Sin(_helpTime / helpStroke.x * 2f * Mathf.PI);
        var rot = Quaternion.LookRotation(contact.forward, Vector3.up);
        _helped.transform.SetPositionAndRotation(contact.position + Vector3.up * (_half + (on ? 0f : hoverGap)) - rot * new Vector3(0f, _midY, _root + u * length), rot);
        SetTouching(on);
        if (!on || dt <= 0f) return;
        for (int face = 0; face < 2; face++) _helped.Gloss.Grind(face, 0f, 1f, _helpRate * dt * 0.5f);
        forging.SessionOf(_helped).SetGrind(_helped.Gloss.Progress);
        if (!sparks || (_sparkTimer -= dt) > 0f) return;
        _sparkTimer = sparkInterval;
        sparks.Play(contact.position, _spin.Ratio);
    }

    /// <summary>작업 시작: 칼날의 지금 자리에서 숫돌이 닿을 위치를 읽고(올려놓은 자세에서 튀지 않게) 오른손으로 크랭크 손잡이를 쥔다.</summary>
    void Begin()
    {
        Measure(ore);   // 연마 중엔 칼날 형태가 바뀌지 않으므로 한 번만
        MeasureWheel();
        if (logCrank) { _logUntil = Time.time + 3f; Debug.Log($"[크랭크] 진입: 남은 속도 {_spin.Speed:F3}회전/초"); }
        _u = Mathf.InverseLerp(_root, _tip, Vector3.Dot(contact.position - ore.transform.position, contact.forward));
        _flip.Reset(DownFace == 1 ? 180f : 0f);
        _gap = hoverGap;
        Halt();
        rightHand.KeepBackUp = true;
        var eye = view.transform;
        var body = Quaternion.Inverse(Quaternion.Euler(0f, eye.eulerAngles.y, 0f));
        StartCoroutine(rightHand.Grab(crankGrip, handleRadius, new Pose(body * (crankGrip.position - eye.position), body * crankGrip.rotation), pick: false));
    }

    void End()
    {
        Halt();
        _flip.Reset(_flip.Face);
        rightHand.KeepBackUp = false;
        StartCoroutine(rightHand.Release());
    }

    void Work(float dt)
    {
        float length = Mathf.Max(0.05f, _tip - _root);
        bool done = forging.Step == ForgeStep.Ground;   // 연마 완료 뒤엔 대지 않음
        if (_roll != 0 && !_flip.Running && !_touching && !done) StartCoroutine(_flip.Run());   // 닿아 있거나 이미 뒤집는 중이면 무시
        _roll = 0;
        bool rolling = _flip.Running;
        var rolled = Quaternion.AngleAxis(_flip.Face, Vector3.forward);
        _flip.Tick(dt);
        if (!done && !rolling) _u = Mathf.Clamp(_u - _slide * slideSpeed / length * dt, -0.15f, 1.15f);   // 칼날이 오른쪽(칼끝 쪽)으로 가면 닿는 곳은 밑동 쪽
        float overlap = GrindBand.Contact(_u, _width, length, out float from, out float to, ore.Design ? ore.Design.tang : 0f);
        bool lower = _press && !rolling && !done && overlap > 0f;
        _gap = Mathf.MoveTowards(_gap, lower ? 0f : hoverGap, lowerSpeed * dt);
        SetTouching(lower && _gap <= 0f);
        float speed = _spin.Ratio;
        if (_touching && speed > 0f)
        {
            gloss.Grind(DownFace, from, to, GrindBand.Amount(ratePerSecond, speed, dt, overlap, referenceWidth));
            forging.SetGrind(gloss.Progress);
            if (sparks && (_sparkTimer -= dt) <= 0f)
            {
                _sparkTimer = sparkInterval;
                sparks.Play(contact.position + contact.forward * (((from + to) * 0.5f - _u) * length), speed);   // 숫돌이 슴베·칼끝에 걸치면 실제로 갈리는 쪽에서
            }
        }

        float k = 1f - Mathf.Exp(-follow * dt);
        var t = ore.transform;
        // 길이 방향은 부드럽게 따라가고, 뒤집는 각도는 집게와 어긋나지 않게 그대로 적용
        var level = Quaternion.Slerp(t.rotation * Quaternion.Inverse(rolled), Quaternion.LookRotation(contact.forward, Vector3.up), k);
        var rot = level * Quaternion.AngleAxis(_flip.Face, Vector3.forward);
        var center = new Vector3(0f, _midY, _root + _u * length);
        var target = contact.position + Vector3.up * (_half + _gap) - rot * center;
        t.SetPositionAndRotation(Vector3.Lerp(t.position, target, k), rot);
    }

    /// <summary>칼날(지금 보이는 형태)의 밑동·칼끝 z, 두께 가운데 y와 반두께(칼날 로컬).</summary>
    void Measure(OreView blade)
    {
        float zMin = float.MaxValue, zMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
        foreach (var p in blade.ShapePoints)
        {
            zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z);
            yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
        }
        _root = zMin; _tip = zMax; _midY = (yMin + yMax) * 0.5f; _half = (yMax - yMin) * 0.5f;
    }

    /// <summary>숫돌(wheel 아래 메시) 돌 부분의 양 끝을 재서 폭(m, 월드 스케일 반영)을 정하고, 접촉점을 두 끝의 가운데로 옮긴다
    /// (한쪽으로만 넓힌 숫돌도 보이는 폭 = 연마 범위).</summary>
    void MeasureWheel()
    {
        _width = referenceWidth;
        var mesh = wheel.GetComponentInChildren<MeshFilter>();
        if (!mesh) return;
        var axleWorld = AxleWorld;
        var verts = mesh.sharedMesh.vertices;
        for (int i = 0; i < verts.Length; i++) verts[i] = mesh.transform.TransformPoint(verts[i]) - wheel.position;
        if (!GrindBand.WheelSpan(verts, axleWorld, out float lo, out float hi)) return;
        _width = hi - lo;
        float at = Vector3.Dot(contact.position - wheel.position, axleWorld);
        contact.position += axleWorld * ((lo + hi) * 0.5f - at);
    }

    void SetTouching(bool touching)
    {
        if (touching && !_touching) _sparkTimer = 0f;
        _touching = touching;
    }
}
