using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

/// <summary>들고 있는 물체 감상. 원본은 손이나 집게에 그대로 두고, 겉모습 복제본(InspectCopy)을 화면 가운데에 서서히 띄운다.
/// 복제본만 전용 레이어·겹침 카메라로 또렷하게 그리고 나머지 화면은 흐리게 한다.
/// 조립 씬(SwordPreviewView)처럼 기본 자세 위에 물체 로컬 축 하나의 회전만 더한다(축 = 가장 긴 방향).
/// 끝내면 그 자리에서 서서히 사라진다. 시간은 scaled라 일시 정지하면 보던 각도 그대로 멈춘다.</summary>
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
    [Header("확대·이동")]
    [Tooltip("관전 진입 크기 대비 최대 확대 배율(진입 크기보다 작아지지 않음)")]
    [SerializeField, Min(1f)] float maxZoom = 3f;
    [Tooltip("화면 높이만큼 드래그했을 때 배율이 곱해지는 양(e의 지수)")]
    [SerializeField, Min(0.1f)] float zoomPerScreen = 2f;
    [Tooltip("확대·이동이 따라가는 빠르기")]
    [SerializeField, Min(1f)] float viewSmoothing = 16f;
    [Tooltip("나타나고 사라지는 시간(초)")]
    [SerializeField, Min(0.01f), FormerlySerializedAs("moveSeconds")] float fadeSeconds = 0.25f;
    [Tooltip("나타나고 사라지는 동안 씌울 투명 재질(원석·칼날 발광 재질의 Transparent 사본)")]
    [SerializeField] Material fadeMaterial;
    [Header("감상 조명(W/S)")]
    [Tooltip("감상 대상만 비추는 조명(rig 자식, 비추는 레이어 = 물체 전용 레이어만). 감상을 시작하면 1단계로 켜짐")]
    [SerializeField] Light lamp;
    [Tooltip("단계별 조명 강도(1단계 → 마지막 단계)")]
    [SerializeField] float[] lampLevels = { 0.8f, 1.6f, 2.4f, 3.2f, 4f };
    [Tooltip("조명 위치: 카메라 기준 오른쪽(x)·위(y)·앞(z) 거리(m)")]
    [SerializeField] Vector3 lampOffset = new Vector3(0.25f, 0.3f, 0f);

    InspectCopy _copy;
    Vector3 _center, _axis, _target;
    Quaternion _base;
    LayerMask _volumeMask;
    float _spin, _spinGoal, _blend, _distance, _zoom = 1f, _zoomGoal = 1f;
    Vector2 _pan, _panGoal;   // 화면 평면 이동(m, 카메라 오른쪽·위)
    bool _closing, _post, _scaleTransition;
    int _lamp;
    Transform _item;
    float _held;

    public bool Active => _copy != null;
    /// <summary>종료를 받아 사라지는 중.</summary>
    public bool Closing => _closing;
    public float Spin => _spinGoal;
    /// <summary>지금 조명 단계(1부터).</summary>
    public int LampLevel => _lamp + 1;

    public void Begin(Transform item)
    {
        if (Active) return;
        _item = item;
        CreateCopy();
        _spin = _spinGoal = _blend = 0f;
        _zoom = _zoomGoal = 1f;
        _pan = _panGoal = Vector2.zero;
        _closing = false;
        _lamp = 0;
        if (lamp) { lamp.cullingMask = 1 << layer; lamp.enabled = lampLevels.Length > 0; SetLamp(); }
        Frame(_held = Vector3.Dot(item.position - view.transform.position, view.transform.forward));
        Draw();
        var data = view.GetUniversalAdditionalCameraData();
        _post = data.renderPostProcessing;
        _volumeMask = data.volumeLayerMask;
        data.renderPostProcessing = true;
        data.volumeLayerMask = 1 << layer;   // 씬의 다른 후처리는 섞지 않음
        rig.SetActive(true);
    }

    /// <summary>휠 칸 수만큼 돌린다(위·아래가 서로 반대).</summary>
    public void Rotate(float notches) { if (!_closing) _spinGoal += notches * degreesPerNotch; }

    /// <summary>좌클릭 드래그: 위(+)로 끈 픽셀만큼 확대, 아래로 축소(진입 크기 ~ maxZoom).</summary>
    public void Zoom(float pixelsUp)
    {
        if (_closing || pixelsUp == 0f) return;
        _zoomGoal = Mathf.Clamp(_zoomGoal * Mathf.Exp(pixelsUp / Mathf.Max(1, Screen.height) * zoomPerScreen), 1f, maxZoom);
        if (_zoomGoal <= 1.001f) { _zoomGoal = 1f; _panGoal = Vector2.zero; }   // 기본 크기로 돌아오면 가운데로
        else _panGoal = ClampPan(_panGoal);
    }

    /// <summary>우클릭 드래그: 확대된 동안만 대상을 화면 안에서 끈 만큼 옮긴다.</summary>
    public void Pan(Vector2 pixels)
    {
        if (_closing || _zoomGoal <= 1f || pixels == Vector2.zero) return;
        float perPixel = 2f * Depth(_zoomGoal) * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
        _panGoal = ClampPan(_panGoal + pixels * perPixel);
    }

    public void End() => _closing = true;

    /// <summary>W(+1)·S(-1): 조명을 한 단계 밝게·어둡게(1단계 ~ 마지막 단계).</summary>
    public void StepLamp(int step)
    {
        if (!lamp || !Active || _closing || lampLevels.Length == 0) return;
        _lamp = Mathf.Clamp(_lamp + step, 0, lampLevels.Length - 1);
        SetLamp();
    }

    void SetLamp() { if (lampLevels.Length > 0) lamp.intensity = lampLevels[_lamp]; }

    /// <summary>원본 형상이 바뀌었을 때(원석 ↔ 칼날) 복제본을 새로 만든다. 회전·확대·조명 단계는 그대로.</summary>
    public void Refresh()
    {
        if (!Active || _closing) return;
        _copy.Dispose();
        CreateCopy();
        Frame(_held);
        _panGoal = ClampPan(_panGoal);
        Draw();
    }

    float Depth(float zoom) => _distance / zoom;

    void CreateCopy()
    {
        // 칼날과 조립 파츠는 깊이를 기록하는 원래 재질로 그려 면의 순서를 유지한다.
        _scaleTransition = _item.TryGetComponent<OreView>(out var ore) && ore.IsFinished;
        _copy = new InspectCopy(_item, layer, _scaleTransition ? null : fadeMaterial);
    }

    /// <summary>대상 가운데가 화면 밖으로 나가지 않게(지금 확대 깊이에서 보이는 반폭·반높이 안).</summary>
    Vector2 ClampPan(Vector2 pan)
    {
        float halfH = Depth(_zoomGoal) * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad), halfW = halfH * view.aspect;
        return new Vector2(Mathf.Clamp(pan.x, -halfW, halfW), Mathf.Clamp(pan.y, -halfH, halfH));
    }

    /// <summary>긴 축이 화면에 눕고 얇은 면이 카메라를 보는 기본 자세와, 화면에 들어오는 거리를 정한다.</summary>
    void Frame(float heldDistance)
    {
        PreviewMath.LocalBounds(_copy.Root, _copy.Root, out var b);   // 아직 회전 0이라 축에 맞춘 크기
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
        _distance = Mathf.Max(heldDistance / enlarge, fit);
        _target = cam.position + cam.forward * _distance;
    }

    void LateUpdate()
    {
        if (!Active) return;
        _blend = Mathf.MoveTowards(_blend, _closing ? 0f : 1f, Time.deltaTime / fadeSeconds);
        if (_closing && _blend <= 0f) { Close(); return; }
        _spin = Mathf.Lerp(_spin, _spinGoal, 1f - Mathf.Exp(-spinSmoothing * Time.deltaTime));
        float k = 1f - Mathf.Exp(-viewSmoothing * Time.deltaTime);
        _zoom = Mathf.Lerp(_zoom, _zoomGoal, k);
        _pan = Vector2.Lerp(_pan, _panGoal, k);
        Draw();
    }

    void OnDisable() { if (Active) Close(); }

    void Draw()
    {
        var rotation = _base * Quaternion.AngleAxis(_spin, _axis);
        var cam = view.transform;
        var at = _target + cam.forward * (Depth(_zoom) - _distance) + cam.right * _pan.x + cam.up * _pan.y;   // 확대 = 카메라 쪽으로 당김
        float blend = Mathf.SmoothStep(0f, 1f, _blend);
        float scale = _scaleTransition ? Mathf.Lerp(0.05f, 1f, blend) : 1f;
        _copy.Root.localScale = Vector3.one * scale;
        _copy.Root.SetPositionAndRotation(at - rotation * (_center * scale), rotation);
        if (lamp && lamp.enabled)
        {
            var from = cam.position + cam.right * lampOffset.x + cam.up * lampOffset.y + cam.forward * lampOffset.z;
            lamp.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, cam.up));
        }
        _copy.Show(_scaleTransition ? 1f : blend);
    }

    void Close()
    {
        _copy.Dispose();
        _copy = null;
        if (lamp) lamp.enabled = false;
        var data = view.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = _post;
        data.volumeLayerMask = _volumeMask;
        rig.SetActive(false);
    }
}
