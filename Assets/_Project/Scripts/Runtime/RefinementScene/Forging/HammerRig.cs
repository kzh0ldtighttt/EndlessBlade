using System;
using System.Collections;
using UnityEngine;

/// <summary>기존 망치를 타격 대기 자세로 옮기고 내려친다. 타격면 마커(face, 망치 자식: +z = 면 바깥, +y = 손잡이 쪽)가
/// 원석 윗면에 닿는 순간 onContact를 부르고 대기 자세로 돌아온다. 쓰지 않을 땐 처음 놓인 자리로 돌아간다.</summary>
public class HammerRig : MonoBehaviour
{
    [SerializeField] Transform face;
    [SerializeField] Collider touch;
    [Tooltip("손잡이 방향 기준 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("손잡이가 카메라 쪽에서 돌아간 각도(도, 위에서 볼 때 시계 방향 +)")]
    [SerializeField, Range(-180f, 180f)] float handleYaw = -60f;
    [Tooltip("타격면에서 손목(휘두르는 회전 중심)까지 거리(m)")]
    [SerializeField, Min(0.05f)] float wristDistance = 0.35f;
    [Tooltip("대기 자세에서 들어 올린 각도(도)")]
    [SerializeField, Range(0f, 90f)] float raiseAngle = 40f;
    [Tooltip("대기 자세·제자리로 옮기는 시간(초)")]
    [SerializeField, Min(0.05f)] float moveSeconds = 0.6f;
    [Tooltip("내려치는 시간(초, 점점 빨라짐)")]
    [SerializeField, Min(0.02f)] float strikeSeconds = 0.12f;
    [Tooltip("대기 자세로 돌아오는 시간(초)")]
    [SerializeField, Min(0.05f)] float returnSeconds = 0.35f;
    [SerializeField, Min(0f)] float arc = 0.25f;

    Vector3 _restPos;
    Quaternion _restRot;
    Pose _ready;

    public Collider Touch => touch;

    void Awake() { _restPos = transform.position; _restRot = transform.rotation; }

    public IEnumerator GoRest() => PoseTween.Move(transform, _restPos, _restRot, moveSeconds, arc);

    /// <summary>contact 위에서 손목을 축으로 들어 올린 대기 자세로 옮긴다.</summary>
    public IEnumerator GoReady(Vector3 contact)
    {
        var strike = StrikePose(contact, out var handle);
        var wrist = contact + handle * wristDistance;
        var q = Quaternion.AngleAxis(raiseAngle, Vector3.Cross(handle, Vector3.up));
        if ((q * (contact - wrist)).y < 0f) q = Quaternion.Inverse(q);   // 머리가 위로 들리는 쪽
        _ready = new Pose(wrist + q * (strike.position - wrist), q * strike.rotation);
        return PoseTween.Move(transform, _ready.position, _ready.rotation, moveSeconds, arc);
    }

    public IEnumerator Strike(Vector3 contact, Action onContact)
    {
        var hit = StrikePose(contact, out _);
        for (float t = 0f; ;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / strikeSeconds);
            Blend(_ready, hit, t * t);   // 점점 빨라짐
            if (t >= 1f) break;
            yield return null;
        }
        onContact();
        for (float t = 0f; t < 1f;)
        {
            yield return null;
            t = Mathf.Min(1f, t + Time.deltaTime / returnSeconds);
            Blend(hit, _ready, 1f - (1f - t) * (1f - t));
        }
    }

    void Blend(Pose a, Pose b, float t) =>
        transform.SetPositionAndRotation(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));

    /// <summary>타격면이 아래를 보고 contact에 닿은 자세. handle = 손잡이가 뻗은 수평 방향.</summary>
    Pose StrikePose(Vector3 contact, out Vector3 handle)
    {
        var flat = viewer.position - contact;
        flat.y = 0f;
        handle = Quaternion.AngleAxis(handleYaw, Vector3.up) * (flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.back);
        var rot = Quaternion.LookRotation(Vector3.down, handle) * Quaternion.Inverse(face.localRotation);
        return new Pose(contact - rot * Vector3.Scale(face.localPosition, transform.lossyScale), rot);
    }
}
