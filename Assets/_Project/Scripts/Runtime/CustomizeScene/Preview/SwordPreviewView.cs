using UnityEngine;

/// <summary>
/// 검 3D 모델의 회전/줌 상태를 적용한다. 렌더 텍스처 없이 월드의 실제 오브젝트(StageRig가 카메라·방을 배치).
/// 이동과 줌은 검과 바닥에 함께 적용한다. 입력은 PreviewInputHandler가 OrbitState를 통해 전달.
/// </summary>
public class SwordPreviewView : MonoBehaviour
{
    [SerializeField] Camera previewCamera;   // 3D(무대) 카메라
    [SerializeField] Transform pivot;        // 회전 중심
    [SerializeField] Transform content;      // 검 파츠가 붙는 부모 (pivot 자식)
    [SerializeField] float zoomSmoothing = 10f;
    [Tooltip("초기화(더블 탭/파츠 집기) 때 회전·이동이 원위치로 돌아가는 속도(클수록 빠름)")]
    [SerializeField] float resetSmoothing = 5f;   // 클수록 줌이 빨리 목표에 도달
    [SerializeField] bool mirrored = false;   // 시안 방향이 기본(칼끝 아래-왼쪽, 손잡이 위-오른쪽). true면 좌우 반전

    public OrbitState Orbit { get; } = new OrbitState();
    public Camera PreviewCamera => previewCamera;
    public Transform Pivot => pivot;
    // 편집 모드에는 조립된 검이 없으므로 기준점 미리보기의 반경을 써서 플레이와 같은 구도를 만든다.
    public float Radius => !Application.isPlaying && anchor && anchor.Radius > 0f ? anchor.Radius : _radius;
    /// <summary>기본 줌에서 카메라 ~ 검 거리(StageRig가 설정). 줌 시 이 거리가 1/Zoom으로 줄어든다.</summary>
    public float CameraToPivot { get; set; }
    [Tooltip("Pivot의 기본 위치(리그 로컬). x,y는 이동 없음일 때, z는 기본 줌일 때의 값")]
    [SerializeField] Vector3 initialPosition = new Vector3(0f, 0f, -2.7f);
    [Tooltip("씬에 둔 기준점. 있으면 위치·회전을 initialPosition/기본 자세 대신 쓴다")]
    [SerializeField] SwordAnchor anchor;
    Vector3 Home => anchor ? anchor.transform.localPosition : initialPosition;
    [Tooltip("최소 줌아웃(검이 가장 먼 상태)일 때 Pivot의 z")]
    [SerializeField] float zoomOutLimitZ = -1.5f;
    [Tooltip("최대 줌인(검이 카메라에 가장 가까운 상태)일 때 Pivot의 z")]
    [SerializeField] float zoomInLimitZ = -7f;
    float BaseDistance => Mathf.Max(0.1f, CameraToPivot + Home.z);   // 초기 위치에서의 카메라~검 거리
    float _radius = 1f;
    /// <summary>false면 바닥이 검의 이동·줌을 더 이상 따라가지 않는다(Ok 뒤 바닥을 따로 내릴 때).</summary>
    public bool FloorFollows { get; set; } = true;

    StageRig _stage;

    void OnEnable()
    {
        _stage = pivot.parent.GetComponentInChildren<StageRig>();
        ResetView();
    }

    /// <summary>보기 초기화: 회전/줌을 처음 상태로 되돌리고, 검 중심을 회전 중심으로 맞춘다.</summary>
    public void ResetView(bool reframe = true)
    {
        Orbit.Reset();
        Orbit.Pan = new Vector2(Home.x, Home.y);
        if (!reframe) return;
        if (PreviewMath.LocalBounds(pivot, content, out var b))
        {
            content.localPosition -= b.center;   // 회전 중심을 검 중앙으로
            if (PreviewMath.LocalBounds(pivot, content, out b)) _radius = PreviewMath.Radius(b);
        }
    }

    /// <summary>화면 픽셀 이동량만큼 검 위치를 옮긴다(현재 검 깊이에서의 화면 크기 기준). 이동 범위는 제한하지 않는다.</summary>
    public void PanByScreen(Vector2 pixels)
    {
        if (previewCamera == null || Screen.height <= 0) return;
        float dist = BaseDistance / Mathf.Max(0.01f, Orbit.Zoom);
        float perPx = 2f * dist * Mathf.Tan(previewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
        Orbit.PanBy(pixels * perPx);
    }

    /// <summary>더블 탭/더블 클릭: 회전, 이동, 줌을 부드럽게 기본 상태로 되돌린다.</summary>
    public void ResetViewSmooth() { Orbit.ResetAllSmooth(new Vector2(Home.x, Home.y)); }

    /// <summary>파츠 교체 후 호출: 반경만 키운다.</summary>
    public void ReframeIfClipped()
    {
        if (PreviewMath.LocalBounds(pivot, content, out var b))
            _radius = Mathf.Max(_radius, PreviewMath.Radius(b));
    }

    void LateUpdate()
    {
        // 줌 한계를 Pivot z(-2 ~ -9)로 정의하고, 기본 거리 대비 배율로 바꿔 OrbitState에 넘긴다.
        Orbit.MinZoom = BaseDistance / Mathf.Max(0.1f, CameraToPivot + zoomOutLimitZ);
        Orbit.MaxZoom = BaseDistance / Mathf.Max(0.1f, CameraToPivot + zoomInLimitZ);
        Orbit.SmoothStep(Time.deltaTime, zoomSmoothing, resetSmoothing);   // 일시 정지 중엔 부드러운 이동도 멈춤
        // 시안: 칼끝이 아래로 향하고 고정 기울기. 먼저 검 축(Y)으로 회전하고 그 위에 기울기를 적용한다.
        // 기준점이 있으면 그 회전이 기본 자세(Spin = DefaultSpin일 때), 축 회전은 그 위에 검 축(Y)으로 더한다.
        var baseRot = anchor ? anchor.transform.localRotation * Quaternion.Euler(0f, -OrbitState.DefaultSpin, 0f)
                             : Quaternion.Euler(0f, 0f, mirrored ? 180f + Orbit.Tilt : 180f - Orbit.Tilt);
        pivot.localRotation = baseRot * Quaternion.Euler(0f, Orbit.Spin, 0f);
        // 같은 프레임의 이동 및 줌 오프셋으로 바닥을 옮긴다.
        var home = Home;
        pivot.localPosition = new Vector3(Orbit.Pan.x, Orbit.Pan.y, home.z + BaseDistance * (1f / Orbit.Zoom - 1f));
        if (FloorFollows && _stage && _stage.isActiveAndEnabled)
            _stage.FollowFloor(pivot.parent.TransformVector(pivot.localPosition - home));
    }
}
