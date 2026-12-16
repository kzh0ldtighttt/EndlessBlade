using System.Collections;
using UnityEngine;

/// <summary>한 손(장갑 루트). 빈손 = 카메라 기준 아래쪽 자세(편 손).
/// Grab: 도구 손잡이 점(anchor = 기존 PH_HandL·PH_HandR)의 파지 자세로 편 손을 뻗고, 닿으면 손가락을 손잡이 굵기에 맞춰 오므린 뒤 도구를 따라간다.
/// Release: 손가락을 펴고 빈손 자세로 돌아온다. 도구 리그(실행 순서 100)가 움직인 뒤 자세를 정한다.
/// 집게는 손목이 위로, 손등이 바깥으로 향하게 쥔다. 망치는 운반 자세에서 그립을 고정한다.</summary>
[DefaultExecutionOrder(200)]
public class HandReach : MonoBehaviour
{
    enum Mode { Idle, Held }

    [SerializeField] GloveFingers fingers;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("빈손 자세: 카메라 기준 위치(m)")]
    [SerializeField] Vector3 idlePosition = new Vector3(-0.2f, -0.3f, 0.25f);
    [Tooltip("빈손 자세: 카메라 기준 회전(도)")]
    [SerializeField] Vector3 idleEuler = new Vector3(15f, 180f, 0f);
    Pose _wideIdle;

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
    [Tooltip("손잡이를 따라 손을 옮기는 거리(m, 엄지 쪽 +)")]
    [SerializeField] float slide;

    [Header("움직임")]
    [SerializeField, Min(0.05f)] float reachSeconds = 0.35f;
    [Tooltip("뻗을 때 위로 볼록한 높이(m)")]
    [SerializeField, Min(0f)] float reachArc = 0.06f;

    Mode _mode;
    Transform _anchor;   // 지금 쥔 손잡이(도구 또는 재료)
    HammerRig _hammer;
    Quaternion? _toolGrip;
    Quaternion _portraitOrePose;
    bool _holdingOre;
    Vector3 _axis;
    float _radius;
    Pose _from;
    float _blend = 1f;

    void Awake()
    {
        // PC 기본 자세는 씬에서 직접 배치한 장갑의 Transform을 따른다.
        _wideIdle = new Pose(viewer.InverseTransformPoint(transform.position),
            Quaternion.Inverse(viewer.rotation) * transform.rotation);
    }

    public Quaternion ConfigureOrePose(Quaternion portraitRotation)
    {
        var wrist = (Vector3.left + Vector3.down).normalized;
        var grip = GripRotation(Vector3.forward, wrist);
        _portraitOrePose = portraitRotation * grip;
        return _wideIdle.rotation * Quaternion.Inverse(grip);
    }

    /// <summary>편 손으로 손잡이까지 뻗은 뒤 손가락을 오므려 쥔다. 이후 도구를 따라간다.</summary>
    public IEnumerator Grab() => Grab(anchor, handleAxis, handleRadius);

    /// <summary>도구 대신 grip 점(축 axis = grip 로컬, 반지름 radius)을 쥔다.</summary>
    public IEnumerator Grab(Transform grip, Vector3 axis, float radius, bool compactOre = false)
    {
        _anchor = grip;
        _toolGrip = null;
        _holdingOre = compactOre;
        if (grip.GetComponentInParent<TongsRig>())
        {
            // 집게의 로컬 위·왼쪽을 기준으로 잡아, 작업 위치가 달라져도 손바닥이 안으로 향하게 한다.
            _toolGrip = GripRotation(axis.normalized, Vector3.up);
        }
        _hammer = grip.GetComponentInParent<HammerRig>();
        _axis = axis;
        _radius = radius;
        fingers.Ready(grip == anchor);
        yield return Blend(Mode.Held);
        var gripAxis = _holdingOre ? transform.rotation * fingers.ThumbLocal : _anchor.rotation * _axis;
        if (grip == anchor)
            fingers.GripTool(grip.GetComponentInParent<TongsRig>()?.GetComponentInChildren<TongsJaw>());
        else
            fingers.Grip(_anchor.position, gripAxis, _radius);
        while (fingers.Moving) yield return null;
    }

    // 작업 중 손잡이와 팔꿈치 방향이 겹쳐도 손목이 뒤집히지 않도록 도구 기준으로 고정한다.
    public void LockToolGrip()
    {
        if (_toolGrip.HasValue) return;
        _toolGrip = Quaternion.Inverse(_anchor.rotation) * transform.rotation;
    }

    /// <summary>손가락을 펴서 놓고 빈손 자세로 돌아온다.</summary>
    public IEnumerator Release()
    {
        fingers.Open();
        while (fingers.Moving) yield return null;
        yield return Blend(Mode.Idle);
        _holdingOre = false;
    }

    IEnumerator Blend(Mode mode)
    {
        _from = new Pose(transform.position, transform.rotation);
        _mode = mode;
        _blend = 0f;
        while (_blend < 1f) yield return null;
    }

    void LateUpdate()
    {
        bool wide = Screen.width > Screen.height;
        var idle = wide ? _wideIdle : new Pose(idlePosition, Quaternion.Euler(idleEuler));
        var to = _mode == Mode.Held
            ? GripPose()
            : new Pose(viewer.TransformPoint(idle.position), viewer.rotation * idle.rotation);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / reachSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            var position = Vector3.Lerp(_from.position, to.position, s);
            if (!_holdingOre)
            {
                position += Vector3.up * (reachArc * 4f * s * (1f - s));
                to.rotation = Quaternion.Slerp(_from.rotation, to.rotation, s);
            }
            to.position = position;
        }
        transform.SetPositionAndRotation(to.position, to.rotation);
    }

    /// <summary>손잡이를 쥔 장갑 루트 자세(월드). 엄지 = 손잡이 축, 손목(손가락 반대쪽) = 팔꿈치 쪽.</summary>
    Pose GripPose()
    {
        var axis = (_anchor.rotation * _axis).normalized;
        var rot = _holdingOre ? viewer.rotation * (Screen.width > Screen.height ? _wideIdle.rotation : _portraitOrePose)
            : _toolGrip.HasValue ? _anchor.rotation * _toolGrip.Value : AlignGrip(axis);
        var back = rot * fingers.BackLocal;
        var palm = rot * Vector3.Scale(fingers.PalmLocal + fingers.FingerLocal * fingerShift, transform.lossyScale);
        return new Pose(_anchor.position + axis * slide + back * (_radius + palmGap) - palm, rot);
    }

    Quaternion AlignGrip(Vector3 axis)
    {
        // 카메라를 따라가는 도구와 같은 비율로 팔꿈치를 기울여 손잡이 위에서 손이 돌지 않게 한다.
        float viewWeight = _hammer ? _hammer.ViewWeight : 0f;
        var heading = Quaternion.Euler(0f, viewer.eulerAngles.y, 0f);
        var basis = Quaternion.Slerp(heading, viewer.rotation, viewWeight);
        var wrist = Vector3.ProjectOnPlane(viewer.position + basis * elbow - _anchor.position, axis);
        if (wrist.sqrMagnitude < 1e-6f) wrist = Vector3.ProjectOnPlane(-viewer.up, axis);
        return GripRotation(axis, wrist);
    }

    Quaternion GripRotation(Vector3 axis, Vector3 wrist)
    {
        var rot = Quaternion.LookRotation(axis, wrist) * Quaternion.Inverse(Quaternion.LookRotation(fingers.ThumbLocal, -fingers.FingerLocal));
        if (_anchor == anchor) rot = Quaternion.AngleAxis(gripTilt, Vector3.Cross(wrist, -axis)) * rot;
        return rot;
    }
}
