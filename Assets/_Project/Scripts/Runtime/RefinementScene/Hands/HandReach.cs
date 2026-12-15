using System.Collections;
using UnityEngine;

/// <summary>한 손(장갑 루트). 빈손 = 카메라 기준 아래쪽 자세(편 손).
/// Grab: 도구 손잡이 점(anchor = 기존 PH_HandL·PH_HandR)의 파지 자세로 편 손을 뻗고, 닿으면 손가락을 손잡이 굵기에 맞춰 오므린 뒤 도구를 따라간다.
/// Release: 손가락을 펴고 빈손 자세로 돌아온다. 도구 리그(실행 순서 100)가 움직인 뒤 자세를 정한다.
/// 파지 자세: 엄지 쪽 = 손잡이 축(도구 머리·집게 입 방향), 손등 = backHint, 손바닥 중심이 손잡이 표면에 닿음.</summary>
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

    [Header("파지")]
    [Tooltip("도구의 손잡이 점(원점 = 손잡이 축 위, 도구를 따라 움직임)")]
    [SerializeField] Transform anchor;
    [Tooltip("손잡이 축(anchor 로컬). 도구 머리·집게 입 쪽 = 엄지 방향")]
    [SerializeField] Vector3 handleAxis = Vector3.forward;
    [Tooltip("손등이 향할 방향(anchor 로컬, 손잡이 축에 수직으로 맞춤)")]
    [SerializeField] Vector3 backHint = Vector3.up;
    [Tooltip("손등 방향을 손잡이 축으로 더 돌리는 각도(도)")]
    [SerializeField, Range(-180f, 180f)] float gripRoll;
    [Tooltip("손잡이 반지름(m). 집게는 두 고삐를 함께 감싼 굵기")]
    [SerializeField, Min(0.001f)] float handleRadius = 0.02f;
    [Tooltip("손바닥 중심(첫 마디 높이)에서 손잡이 표면까지(m)")]
    [SerializeField, Min(0f)] float palmGap = 0.02f;
    [Tooltip("손잡이를 손바닥 중심보다 손가락 쪽으로 두는 거리(m). 손가락 뿌리 마디 아래에 손잡이가 오게")]
    [SerializeField] float fingerShift = 0.03f;
    [Tooltip("손잡이를 따라 손을 옮기는 거리(m, 엄지 쪽 +)")]
    [SerializeField] float slide;

    [Header("움직임")]
    [SerializeField, Min(0.05f)] float reachSeconds = 0.35f;
    [Tooltip("뻗을 때 위로 볼록한 높이(m)")]
    [SerializeField, Min(0f)] float reachArc = 0.06f;

    Mode _mode;
    Pose _from, _grip;
    float _blend = 1f;

    void Start() => _grip = GripOffset();   // GloveFingers.Awake(바인드 자세 측정) 뒤

    /// <summary>편 손으로 손잡이까지 뻗은 뒤 손가락을 오므려 쥔다. 이후 도구를 따라간다.</summary>
    public IEnumerator Grab()
    {
        fingers.Open();
        yield return Blend(Mode.Held);
        fingers.Grip(anchor.position, anchor.rotation * handleAxis, handleRadius);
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
        var to = _mode == Mode.Held
            ? new Pose(anchor.position + anchor.rotation * _grip.position, anchor.rotation * _grip.rotation)
            : new Pose(viewer.TransformPoint(idlePosition), viewer.rotation * Quaternion.Euler(idleEuler));
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / reachSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            to = new Pose(Vector3.Lerp(_from.position, to.position, s) + Vector3.up * (reachArc * 4f * s * (1f - s)), Quaternion.Slerp(_from.rotation, to.rotation, s));
        }
        transform.SetPositionAndRotation(to.position, to.rotation);
    }

    /// <summary>anchor 기준(크기 무시) 장갑 루트 자세.</summary>
    Pose GripOffset()
    {
        var axis = handleAxis.normalized;
        var up = Quaternion.AngleAxis(gripRoll, axis) * Vector3.ProjectOnPlane(backHint, axis).normalized;
        var rot = Quaternion.LookRotation(axis, up) * Quaternion.Inverse(Quaternion.LookRotation(fingers.ThumbLocal, fingers.BackLocal));
        var palm = rot * Vector3.Scale(fingers.PalmLocal + fingers.FingerLocal * fingerShift, transform.localScale);
        return new Pose(axis * slide + up * (handleRadius + palmGap) - palm, rot);
    }
}
