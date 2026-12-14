using System.Collections;
using UnityEngine;

/// <summary>집게(이 오브젝트 = 이동 피벗). 시각 모델·터치 콜라이더·집는 점(grip)은 자식으로 분리돼 있어 모델만 바꿀 수 있다.
/// 집는 점이 대상 지점에 오도록 카메라 반대쪽을 향해 숙여 옮기고, 든 원석은 집는 점을 따라온다.</summary>
public class TongsRig : MonoBehaviour
{
    [Tooltip("원석을 집는 점(집게 끝). 원석 피벗(바닥 가운데)이 이 점에 온다")]
    [SerializeField] Transform grip;
    [SerializeField] Collider touch;
    [Tooltip("집게가 이 카메라 반대쪽을 향한다")]
    [SerializeField] Transform viewer;
    [Tooltip("집게가 아래로 숙이는 각도(도)")]
    [SerializeField, Range(0f, 80f)] float pitch = 35f;
    [Tooltip("한 번 옮기는 시간(초)")]
    [SerializeField, Min(0.05f)] float moveSeconds = 0.6f;
    [Tooltip("옮길 때 위로 볼록하게 뜨는 높이(m)")]
    [SerializeField, Min(0f)] float arc = 0.2f;
    [Tooltip("선택했을 때 들어 올리는 높이(m)")]
    [SerializeField, Min(0f)] float selectLift = 0.08f;

    Vector3 _restPos;
    Quaternion _restRot;
    Transform _held;

    public Collider Touch => touch;

    void Awake() { _restPos = transform.position; _restRot = transform.rotation; }

    public IEnumerator Select() => PoseTween.Move(transform, _restPos + Vector3.up * selectLift, _restRot, moveSeconds * 0.5f, 0f);

    public IEnumerator GoRest() => PoseTween.Move(transform, _restPos, _restRot, moveSeconds, arc);

    /// <summary>집는 점을 target으로 옮긴다. 든 원석은 heldRot 자세로 돌며 따라온다.</summary>
    public IEnumerator MoveTo(Vector3 target, Quaternion heldRot)
    {
        var flat = target - viewer.position;
        flat.y = 0f;
        flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
        float rad = pitch * Mathf.Deg2Rad;
        var rot = Quaternion.LookRotation(flat * Mathf.Cos(rad) + Vector3.down * Mathf.Sin(rad), Vector3.up);
        var gripOffset = rot * Vector3.Scale(transform.InverseTransformPoint(grip.position), transform.lossyScale);
        return PoseTween.Move(transform, target - gripOffset, rot, moveSeconds, arc, _held, grip, heldRot);
    }

    public void Hold(Transform ore) => _held = ore;
    public void Release() => _held = null;
}
