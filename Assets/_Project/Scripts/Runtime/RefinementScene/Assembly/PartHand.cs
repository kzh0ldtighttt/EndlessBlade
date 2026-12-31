using System;
using System.Collections;
using UnityEngine;

/// <summary>조립대 손동작: 두 손 중 파츠에 가까운 손이 트레이의 파츠를 엄지·검지로 집어 소켓까지 옮기고, 닿는 순간 onTouch를 한 번 부른 뒤 손을 거둔다(그동안 손은 바뀌지 않음).
/// 옮기는 것은 트레이 파츠 자신이고, 닿으면 트레이 제자리로 돌려놓는다(재고가 떨어지면 AssemblyBench가 감춤). 무엇을 어디에 붙일지는 AssemblyBench가 정한다.</summary>
public class PartHand : MonoBehaviour
{
    [SerializeField] HandReach left, right;
    [Tooltip("1인칭 카메라(손을 뻗는 방향)")]
    [SerializeField] Transform viewer;
    [Tooltip("트레이에서 소켓까지 옮기는 시간(초)")]
    [SerializeField, Min(0.05f)] float carrySeconds = 0.45f;
    [Tooltip("옮길 때 위로 볼록한 높이(m)")]
    [SerializeField, Min(0f)] float carryArc = 0.1f;
    [Tooltip("집을 때 손가락이 수평에서 아래로 숙인 각도(도)")]
    [SerializeField, Range(0f, 90f)] float fingerPitch = 8f;
    [Tooltip("엄지와 검지로 집는 두께의 반(m) 범위: 얇은 파츠·굵은 파츠")]
    [SerializeField] Vector2 pinchRadius = new Vector2(0.006f, 0.025f);

    Transform _grip;   // 파츠에서 손가락이 집은 점

    /// <param name="to">붙을 자세(월드)</param>
    /// <param name="toScale">붙었을 때 크기(월드)</param>
    /// <param name="fine">보석처럼 작은 파츠: 엄지·검지 끝으로만 집음</param>
    public IEnumerator Place(Collider tray, Pose to, Vector3 toScale, bool fine, Action onTouch)
    {
        var part = tray.transform;
        var home = new Pose(part.localPosition, part.localRotation);
        var homeScale = part.localScale;
        var parent = part.parent.lossyScale;
        var scale = new Vector3(toScale.x / parent.x, toScale.y / parent.y, toScale.z / parent.z);
        if (!_grip) _grip = new GameObject("PartGrip").transform;
        _grip.position = tray.bounds.center;
        var held = part.InverseTransformPoint(_grip.position);
        var body = Quaternion.Euler(0f, viewer.eulerAngles.y, 0f) * Quaternion.Euler(fingerPitch, 0f, 0f);
        float radius = Mathf.Clamp(Mathf.Min(tray.bounds.extents.x, tray.bounds.extents.z), pinchRadius.x, pinchRadius.y);
        var hand = Nearer(_grip.position);
        yield return hand.Pinch(_grip, body * Vector3.forward, body * Vector3.up, radius, fine: fine);

        var from = new Pose(part.position, part.rotation);
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / carrySeconds);
            float s = t * t * (3f - 2f * t);
            part.localScale = Vector3.Lerp(homeScale, scale, s);
            part.SetPositionAndRotation(Vector3.Lerp(from.position, to.position, s) + Vector3.up * (carryArc * 4f * s * (1f - s)), Quaternion.Slerp(from.rotation, to.rotation, s));
            _grip.position = part.TransformPoint(held);
            yield return null;
        }
        onTouch();
        part.SetLocalPositionAndRotation(home.position, home.rotation);
        part.localScale = homeScale;
        yield return hand.Release();
    }

    /// <summary>지금 손목(장갑 루트)이 집을 점에 더 가까운 손.</summary>
    HandReach Nearer(Vector3 point) =>
        (left.transform.position - point).sqrMagnitude < (right.transform.position - point).sqrMagnitude ? left : right;
}
