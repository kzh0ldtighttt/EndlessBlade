using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>들고 있는 물체 감상. 물체만 전용 레이어·겹침 카메라로 또렷하게 그리고 나머지 화면은 흐리게 한다.
/// 조립 씬(SwordPreviewView)처럼 기본 자세 위에 물체 로컬 축 하나의 회전만 더한다(축 = 가장 긴 방향).
/// 끝내면 시작할 때의 위치·각도로 정확히 되돌린다. 시간은 scaled라 일시 정지하면 보던 각도 그대로 멈춘다.</summary>
public class InspectView : MonoBehaviour
{
    [SerializeField] Camera view;
    [Tooltip("감상 때만 켜는 오브젝트: 물체 전용 겹침 카메라 + 흐림 Volume")]
    [SerializeField] GameObject rig;
    [Tooltip("물체 전용 레이어(메인 카메라에서는 제외, 흐림 Volume도 이 레이어)")]
    [SerializeField] int layer = 9;
    [Tooltip("들고 있을 때보다 크게 보이는 배율. 화면을 넘으면 화면에 맞춤")]
    [SerializeField, Min(1f)] float enlarge = 1.4f;
    [Tooltip("가장 긴 방향이 화면에서 차지하는 최대 비율")]
    [SerializeField, Range(0.3f, 1f)] float fill = 0.85f;
    [Tooltip("긴 방향이 화면의 긴 변에서 기운 각도(도)")]
    [SerializeField, Range(0f, 45f)] float tilt = 20f;
    [Tooltip("휠 한 칸에 도는 각도(도)")]
    [SerializeField] float degreesPerNotch = 20f;
    [SerializeField, Min(1f)] float spinSmoothing = 14f;
    [SerializeField, Min(0.01f)] float moveSeconds = 0.25f;

    readonly List<(GameObject go, int layer)> _layers = new List<(GameObject, int)>();
    Transform _item;
    Pose _held;
    Vector3 _center, _axis, _target;
    Quaternion _base;
    LayerMask _volumeMask;
    float _spin, _spinGoal, _blend;
    bool _closing, _post;

    public bool Active => _item;
    /// <summary>종료를 받아 원래 자세로 돌아가는 중.</summary>
    public bool Closing => _closing;
    public float Spin => _spinGoal;

    public void Begin(Transform item)
    {
        if (_item) return;
        _item = item;
        _held = new Pose(item.position, item.rotation);
        _spin = _spinGoal = _blend = 0f;
        _closing = false;
        Frame();
        foreach (var r in item.GetComponentsInChildren<Renderer>(true))
        {
            _layers.Add((r.gameObject, r.gameObject.layer));
            r.gameObject.layer = layer;
        }
        var data = view.GetUniversalAdditionalCameraData();
        _post = data.renderPostProcessing;
        _volumeMask = data.volumeLayerMask;
        data.renderPostProcessing = true;
        data.volumeLayerMask = 1 << layer;   // 씬의 다른 후처리는 섞지 않음
        rig.SetActive(true);
    }

    /// <summary>휠 칸 수만큼 돌린다(위·아래가 서로 반대).</summary>
    public void Rotate(float notches) { if (!_closing) _spinGoal += notches * degreesPerNotch; }

    public void End() => _closing = true;

    /// <summary>긴 축이 화면에 눕고 얇은 면이 카메라를 보는 기본 자세와, 화면에 들어오는 거리를 정한다.</summary>
    void Frame()
    {
        float heldDistance = Vector3.Dot(_item.position - view.transform.position, view.transform.forward);
        _item.rotation = Quaternion.identity;   // 축에 맞춘 크기를 재려고 잠깐 돌림
        PreviewMath.LocalBounds(_item, _item, out var b);
        _item.rotation = _held.rotation;
        _center = b.center;
        var size = b.size;
        int longest = size.x > size.y ? (size.x > size.z ? 0 : 2) : (size.y > size.z ? 1 : 2);
        int thinnest = (longest + 1) % 3;
        if (size[(longest + 2) % 3] < size[thinnest]) thinnest = (longest + 2) % 3;
        _axis = Vector3.zero;
        _axis[longest] = 1f;
        var thin = Vector3.zero;
        thin[thinnest] = 1f;
        float angle = (view.aspect >= 1f ? tilt : 90f - tilt) * Mathf.Deg2Rad;
        var cam = view.transform;
        var along = cam.right * Mathf.Cos(angle) + cam.up * Mathf.Sin(angle);
        _base = Quaternion.LookRotation(along, -cam.forward) * Quaternion.Inverse(Quaternion.LookRotation(_axis, thin));
        float tan = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * fill, half = size[longest] * 0.5f;
        float fit = Mathf.Max(half * Mathf.Cos(angle) / (tan * view.aspect), half * Mathf.Sin(angle) / tan);
        _target = cam.position + cam.forward * Mathf.Max(heldDistance / enlarge, fit);
    }

    void LateUpdate()
    {
        if (!_item) return;
        _blend = Mathf.MoveTowards(_blend, _closing ? 0f : 1f, Time.deltaTime / moveSeconds);
        if (_closing && _blend <= 0f) { Close(); return; }
        _spin = Mathf.Lerp(_spin, _spinGoal, 1f - Mathf.Exp(-spinSmoothing * Time.deltaTime));
        var rotation = _base * Quaternion.AngleAxis(_spin, _axis);
        float s = _blend * _blend * (3f - 2f * _blend);
        _item.SetPositionAndRotation(Vector3.Lerp(_held.position, _target - rotation * Vector3.Scale(_center, _item.lossyScale), s), Quaternion.Slerp(_held.rotation, rotation, s));
    }

    void Close()
    {
        _item.SetPositionAndRotation(_held.position, _held.rotation);
        foreach (var (go, old) in _layers) go.layer = old;
        _layers.Clear();
        var data = view.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = _post;
        data.volumeLayerMask = _volumeMask;
        rig.SetActive(false);
        _item = null;
    }
}
