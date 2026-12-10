using UnityEngine;

/// <summary>미리보기 카메라 구도를 맞추고 바닥 그룹에 검의 이동을 전달한다.</summary>
[ExecuteAlways]
[DefaultExecutionOrder(-100)]
public class StageRig : MonoBehaviour
{
    [SerializeField] SwordPreviewView view;
    [SerializeField] RectTransform band;              // 스테이지 영역(UI에서 3D가 보이는 구멍)
    [SerializeField] Camera stageCam, uiCam;          // 3D 카메라(base) / UI 카메라(overlay)
    [SerializeField] float canvasHeightInR = 4.5f;    // 캔버스 세로 월드 크기(R)
    [SerializeField] float swordHalfInBand = 1.6f;    // 기본 줌에서 스테이지 절반 높이 = 검 반경의 몇 배
    [SerializeField] float fov = 30f;
    [SerializeField] float uiPlaneDistance = 10f;     // 캔버스 planeDistance와 같아야 함
    Transform _floorGroup;
    Vector3 _floorGroupOrigin;
    [Tooltip("R=1일 때 무대 크기. 실제 크기는 이 값 × 검 반경(R)으로 편집 모드/플레이 모두 같게 적용")]
    [SerializeField] Vector3 baseScale = Vector3.one;
    readonly Vector3[] _c = new Vector3[4];

    void OnEnable()
    {
        _floorGroup = transform.Find("FloorGroup");
        if (_floorGroup) _floorGroupOrigin = _floorGroup.localPosition;
    }

    void LateUpdate()
    {
        if (view == null || band == null || stageCam == null || uiCam == null) return;
        float R = Mathf.Max(0.1f, view.Radius);

        // UI 카메라: 캔버스 평면(z=0)을 정면으로 본다. 캔버스 월드 높이 = Hc.
        float Hc = canvasHeightInR * R;
        uiCam.orthographic = true; uiCam.orthographicSize = Hc * 0.5f;
        uiCam.transform.SetPositionAndRotation(new Vector3(0, 0, -uiPlaneDistance), Quaternion.identity);

        band.GetWorldCorners(_c);
        float by = (_c[0].y + _c[2].y) * 0.5f, hb = (_c[2].y - _c[0].y) * 0.5f;

        // 3D 카메라: 스테이지 영역 중앙 높이에서 수직으로 정면을 본다. 렌즈 시프트로 화면 전체(=캔버스)를 덮는다.
        float tanH = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        float dc = Hc * 0.5f / tanH;                                    // 카메라 ~ UI 평면
        stageCam.usePhysicalProperties = true;
        stageCam.gateFit = Camera.GateFitMode.Vertical;
        stageCam.sensorSize = new Vector2(24f * Mathf.Max(0.2f, stageCam.aspect), 24f);
        stageCam.fieldOfView = fov;
        stageCam.lensShift = new Vector2(0f, -by / Hc);   // 소실점(카메라 축)을 스테이지 영역 중앙에 둔다
        stageCam.transform.SetPositionAndRotation(new Vector3(0, by, -dc), Quaternion.identity);
        stageCam.nearClipPlane = 0.05f; stageCam.farClipPlane = (dc + 14f * R) * 1.5f;

        // 검: 기본 줌에서 스테이지 절반 높이가 검 반경의 swordHalfInBand배가 되는 거리(UI 평면보다 뒤)
        float dp = swordHalfInBand * R * dc / Mathf.Max(0.01f, hb);
        float zp = Mathf.Max(0.5f * R, dp - dc);
        dp = dc + zp;
        view.CameraToPivot = dp;
        view.Pivot.parent.SetPositionAndRotation(new Vector3(0, by, zp), Quaternion.identity);   // 리그(검 피벗+무대)를 UI 평면 뒤로
        transform.localScale = baseScale * R;
    }

    internal void FollowFloor(Vector3 worldOffset)
    {
        if (_floorGroup)
            _floorGroup.localPosition = _floorGroupOrigin + transform.InverseTransformVector(worldOffset);
    }
}
