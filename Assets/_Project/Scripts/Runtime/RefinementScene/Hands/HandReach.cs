using System.Collections;
using UnityEngine;

/// <summary>한 손(장갑 루트). 빈손 = 카메라 기준 아래쪽 자세(편 손).
/// Grab: 도구 손잡이 점(anchor = 기존 PH_HandL·PH_HandR)의 파지 자세로 편 손을 뻗고, 닿으면 손가락을 손잡이 굵기에 맞춰 오므린 뒤 도구를 따라간다.
/// Release: 손가락을 펴고 빈손 자세로 돌아온다. 도구 리그(실행 순서 100)가 움직인 뒤 자세를 정한다.
/// 파지 자세: 엄지 쪽 = 손잡이 축(도구 머리·집게 입 방향), 손목 → 같은 쪽 팔꿈치(몸통이 화면 가운데라 가정, 손목이 안팎으로 꺾이지 않게 매 프레임 손잡이 축 둘레로 맞춤),
/// 손바닥 중심이 손잡이 표면에 닿음.</summary>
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
    [Tooltip("가로 화면(PC)의 빈손 자세: 카메라 기준 위치(m)·회전(도). 위 값은 세로 화면용")]
    [SerializeField] Vector3 wideIdlePosition = new Vector3(-0.26f, -0.26f, 0.36f);
    [SerializeField] Vector3 wideIdleEuler = new Vector3(30f, 180f, -30f);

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
    Vector3 _axis;
    float _radius;
    Pose _from;
    float _blend = 1f;

    /// <summary>편 손으로 손잡이까지 뻗은 뒤 손가락을 오므려 쥔다. 이후 도구를 따라간다.</summary>
    public IEnumerator Grab() => Grab(anchor, handleAxis, handleRadius);

    /// <summary>도구 대신 grip 점(축 axis = grip 로컬, 반지름 radius)을 쥔다.</summary>
    public IEnumerator Grab(Transform grip, Vector3 axis, float radius)
    {
        _anchor = grip;
        _axis = axis;
        _radius = radius;
        fingers.Ready();   // 다가가는 동안 손가락을 모으고 살짝 굽힘
        yield return Blend(Mode.Held);
        fingers.Grip(_anchor.position, _anchor.rotation * _axis, _radius);
        while (fingers.Moving) yield return null;
    }

    /// <summary>손가락을 펴서 놓고 빈손 자세로 돌아온다.</summary>
    public IEnumerator Release()
    {
        fingers.Open();
        while (fingers.Moving) yield return null;
        yield return Blend(Mode.Idle);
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
        var to = _mode == Mode.Held
            ? GripPose()
            : new Pose(viewer.TransformPoint(wide ? wideIdlePosition : idlePosition), viewer.rotation * Quaternion.Euler(wide ? wideIdleEuler : idleEuler));
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / reachSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            to = new Pose(Vector3.Lerp(_from.position, to.position, s) + Vector3.up * (reachArc * 4f * s * (1f - s)), Quaternion.Slerp(_from.rotation, to.rotation, s));
        }
        transform.SetPositionAndRotation(to.position, to.rotation);
    }

    /// <summary>손잡이를 쥔 장갑 루트 자세(월드). 엄지 = 손잡이 축, 손목(손가락 반대쪽) = 팔꿈치 쪽.</summary>
    Pose GripPose()
    {
        var axis = (_anchor.rotation * _axis).normalized;
        var heading = Quaternion.Euler(0f, viewer.eulerAngles.y, 0f);   // 고개를 숙여도 팔꿈치는 몸 기준
        var wrist = Vector3.ProjectOnPlane(viewer.position + heading * elbow - _anchor.position, axis);
        if (wrist.sqrMagnitude < 1e-6f) wrist = Vector3.ProjectOnPlane(-viewer.up, axis);
        var rot = Quaternion.LookRotation(axis, wrist) * Quaternion.Inverse(Quaternion.LookRotation(fingers.ThumbLocal, -fingers.FingerLocal));
        if (_anchor == anchor) rot = Quaternion.AngleAxis(gripTilt, Vector3.Cross(wrist, -axis)) * rot;
        var back = rot * fingers.BackLocal;
        var palm = rot * Vector3.Scale(fingers.PalmLocal + fingers.FingerLocal * fingerShift, transform.lossyScale);
        return new Pose(_anchor.position + axis * slide + back * (_radius + palmGap) - palm, rot);
    }
}
