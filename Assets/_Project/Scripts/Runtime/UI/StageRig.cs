using UnityEngine;

/// <summary>
/// 2.5D 무대 배치. UI는 화면에 고정된 Canvas(Screen Space - Camera, 평면 z=0), 3D 방은 그 평면 뒤에 실제 거리를 두고 놓인다.
///   카메라(stageCam) → 검(pivot) → 뒷벽 순으로 실제 거리가 있고, 카메라는 뒷벽 중앙을 수직으로 바라본다.
///   뒷벽은 화면 좌우 끝까지 차고, 측벽/모서리/천장은 화면 밖, 하단에는 바닥이 살짝 보인다.
/// 검 줌은 검만 카메라 쪽으로 다가온다(view). 단위는 검 반경 R. 렌더 텍스처는 쓰지 않는다.
/// </summary>
[ExecuteAlways]
public class StageRig : MonoBehaviour
{
    [SerializeField] SwordPreviewView view;
    [SerializeField] RectTransform band;              // 스테이지 영역(UI에서 3D가 보이는 구멍)
    [SerializeField] Camera stageCam, uiCam;          // 3D 카메라(base) / UI 카메라(overlay)
    [SerializeField] float canvasHeightInR = 4.5f;    // 캔버스 세로 월드 크기(R)
    [SerializeField] float swordHalfInBand = 1.6f;    // 기본 줌에서 스테이지 절반 높이 = 검 반경의 몇 배
    [SerializeField] float wallGap = 1.6f;            // 검 ~ 뒷벽 간격(R)
    [SerializeField] float floorJunction = 0.62f;     // 뒷벽과 바닥이 만나는 선: 화면 중앙에서 아래로 (절반 높이 대비)
    [SerializeField] float fov = 30f;
    [SerializeField] float uiPlaneDistance = 10f;     // 캔버스 planeDistance와 같아야 함
    [Tooltip("켜면 문양/횃불/조명/안개를 매 프레임 자동 배치(수동 수정은 덮어써짐). 끄면 Hierarchy에서 직접 옮길 수 있다.")]
    [SerializeField] bool autoLayoutDecor = false;
    bool _decorDirty;
    float _floorY;

    const float WallHalfWidth = 6f, WallTop = 4.4f, Depth = 14f;
    Transform _back, _left, _right, _ceil, _floor, _runeBack, _runeFloor, _lampL, _lampR, _lightL, _lightR, _purple;
    Transform[] _fog;
    readonly Vector3[] _c = new Vector3[4];

    void OnEnable()
    {
        _back = Find("Wall"); _left = Find("Wall_L"); _right = Find("Wall_R"); _ceil = Find("Ceiling"); _floor = Find("Floor");
        _runeBack = Find("Rune_Back"); _runeFloor = Find("Rune_Floor");
        _lampL = Find("Lantern_L"); _lampR = Find("Lantern_R"); _lightL = Find("LanternLight_L"); _lightR = Find("LanternLight_R"); _purple = Find("PurpleLight");
        _fog = new[] { Find("Fog0"), Find("Fog1"), Find("Fog2") };
    }

    Transform Find(string n) => transform.Find(n);

    [ContextMenu("장식 위치를 기본값으로 다시 배치")]
    public void RequestDecorLayout() { _decorDirty = true; }
    public void SetAutoLayoutDecor(bool on) { autoLayoutDecor = on; }

    void LateUpdate()
    {
        if (view == null || band == null || stageCam == null || uiCam == null || _back == null) return;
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
        stageCam.nearClipPlane = 0.05f; stageCam.farClipPlane = (dc + Depth * R) * 1.5f;

        // 검: 기본 줌에서 스테이지 절반 높이가 검 반경의 swordHalfInBand배가 되는 거리(UI 평면보다 뒤)
        float dp = swordHalfInBand * R * dc / Mathf.Max(0.01f, hb);
        float zp = Mathf.Max(0.5f * R, dp - dc);
        dp = dc + zp;
        view.CameraToPivot = dp;
        view.Pivot.parent.SetPositionAndRotation(new Vector3(0, by, zp), Quaternion.identity);   // 리그(검 피벗+무대)를 UI 평면 뒤로
        transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity; transform.localScale = Vector3.one * R;

        // 방(R 단위, 검 중심 기준)
        float dw = dp + wallGap * R;                                    // 카메라 ~ 뒷벽
        float hw = hb * dw / dc;                                        // 뒷벽에서의 스테이지 절반 높이(월드)
        float floorY = -floorJunction * hw / R, wallH = WallTop - floorY, wallC = (WallTop + floorY) * 0.5f;
        float midZ = wallGap - Depth * 0.5f;
        Set(_back, new Vector3(0, wallC, wallGap), new Vector3(0, 0, 0), new Vector2(WallHalfWidth * 2, wallH));
        if (_floor) { _floor.localPosition = new Vector3(0, floorY, midZ); _floor.localScale = new Vector3(WallHalfWidth * 2, Depth, 1f); }   // 회전은 장식처럼 직접 수정 가능
        Set(_ceil, new Vector3(0, WallTop, midZ), new Vector3(-90, 0, 0), new Vector2(WallHalfWidth * 2, Depth));
        Set(_left, new Vector3(-WallHalfWidth, wallC, midZ), new Vector3(0, -90, 0), new Vector2(Depth, wallH));
        Set(_right, new Vector3(WallHalfWidth, wallC, midZ), new Vector3(0, 90, 0), new Vector2(Depth, wallH));
        _floorY = floorY;
        if (autoLayoutDecor || _decorDirty) { _decorDirty = false; ApplyDecor(wallGap, midZ); }
    }

    void ApplyDecor(float wallGap, float midZ)
    {
        float floorY = _floorY;
        if (_floor) _floor.localEulerAngles = new Vector3(90, 0, 0);
        Set(_runeBack, new Vector3(0, 0, wallGap - 0.02f), Vector3.zero, new Vector2(2.3f, 2.3f));            // 뒷벽 중앙, 카메라를 마주 봄
        Set(_runeFloor, new Vector3(0, floorY + 0.01f, 0f), new Vector3(90, 0, 0), new Vector2(2.6f, 2.6f));
        for (int i = 0; i < _fog.Length; i++) Set(_fog[i], new Vector3(0, floorY + 0.05f + 0.18f * i, midZ), new Vector3(90, 0, 0), new Vector2(WallHalfWidth * 2, Depth));
        if (_lampL) _lampL.localPosition = new Vector3(-1.3f, floorY + 0.12f, wallGap - 0.6f);
        if (_lampR) _lampR.localPosition = new Vector3(1.3f, floorY + 0.12f, wallGap - 0.6f);
        if (_lightL) _lightL.localPosition = new Vector3(-1.3f, floorY + 0.35f, wallGap - 0.8f);
        if (_lightR) _lightR.localPosition = new Vector3(1.3f, floorY + 0.35f, wallGap - 0.8f);
        if (_purple) _purple.localPosition = new Vector3(-1.5f, 0.6f, wallGap - 1.0f);
    }

    static void Set(Transform t, Vector3 pos, Vector3 euler, Vector2 size)
    {
        if (t == null) return;
        t.localPosition = pos; t.localEulerAngles = euler; t.localScale = new Vector3(size.x, size.y, 1f);
    }
}
