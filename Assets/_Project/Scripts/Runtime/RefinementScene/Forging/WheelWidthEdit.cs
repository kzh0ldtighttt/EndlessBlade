using System;
using System.Collections;
using UnityEngine;

/// <summary>PC 숫돌 폭 편집(씬 연결): 자유 이동 중 숫돌을 조준하고 R을 누르면 연마 진입과 같은 자리(GrindStand)·시선·화각·이동 연출로 들어간다(옮겨 서다 막히면 진입 취소 그대로).
/// 들어가도 작업 모드·연마·감상은 시작하지 않고 손과 도구도 그대로다. 휠 한 칸마다 step씩 반투명 미리보기(돌 원판 모양 관, 축봉·허브 자리 비움)만 바꾸고 홈은 지금 모습 그대로 두며
/// 눈금 소리를 내고(최소 = 처음 씬 숫돌 폭, 최대 = maxWidth), E를 누르면 미리보기 폭으로 실제 숫돌 메시와 홈(GrindSlot)을 함께 바꾸고 '쿵' 소리와
/// 숫돌·홈 접점(상판 높이의 숫돌 양옆 선) 전체에서 돌먼지를 한 번 낸 뒤 나간다(폭이 그대로면 연출 없이 나감).
/// 넓히기는 크랭크 반대쪽으로만(Core/WheelStretch: 크랭크 쪽 면·축봉·고정부 그대로). 연마대는 다음 진입 때 돌 양 끝을 다시 재서 폭과 접촉 가운데를 맞춘다(GrindBand).
/// 넓혀 확정하면 WheelCost만큼 소지금(TradeCounter.Purse)에서 한 번 결제하고, 모자라면 확정하지 않고 편집을 유지한다(휠 미리보기는 차감 없음).
/// 확정 직전·확정 폭은 WheelWidthChange 하나로 Confirmed에 넘긴다.</summary>
public class WheelWidthEdit : MonoBehaviour
{
    [SerializeField] WorkMode work;
    [SerializeField] WorkFraming framing;
    [SerializeField] ForgingController forging;
    [SerializeField] PlayerRig player;
    [Tooltip("연마대 작업 지점(설 자리·화각)")]
    [SerializeField] WorkStation grind;
    [SerializeField] GrindingStation grinder;
    [Tooltip("1인칭 카메라(조준 광선)")]
    [SerializeField] Camera view;
    [Tooltip("숫돌 조준 거리(m)")]
    [SerializeField, Min(0.1f)] float reach = 2f;
    [Tooltip("실제 숫돌 메시(축봉 포함)")]
    [SerializeField] MeshFilter wheel;
    [Tooltip("반투명 미리보기 재질")]
    [SerializeField] Material previewMaterial;
    [Tooltip("숫돌 홈(확정 때 숫돌과 같은 폭으로)")]
    [SerializeField] GrindSlot slot;

    [Header("폭")]
    [Tooltip("휠 한 칸에 바뀌는 폭(m)")]
    [SerializeField, Min(0.001f)] float step = 0.005f;
    [Tooltip("최대 폭(m). 완성 칼날 연마 길이(1.001m) + 양쪽 2cm를 넘는 첫 눈금(기본 84.2mm + 10mm × 96). 크랭크 반대쪽으로만 넓힘(상판 위 회전 여유는 연마대 끝까지 막힘 없음)")]
    [SerializeField, Min(0.01f)] float maxWidth = 1.0442f;
    [Tooltip("미리보기 관을 숫돌 가장 먼 점보다 키우는 배율(실제 숫돌과 겹쳐 깜빡이지 않게)")]
    [SerializeField, Range(1f, 1.05f)] float previewInflate = 1.01f;
    [Tooltip("축봉·허브 반지름(m). 이 안쪽은 미리보기에서 비우고, 반대쪽 허브는 넓힐 때 면과 함께 옮김")]
    [SerializeField, Min(0.001f)] float hubRadius = 0.038f;
    [Tooltip("넓힐 때 모양 그대로 두는 양쪽 면 두께(m, 면의 굴곡). 가운데 둘레만 늘어남")]
    [SerializeField, Min(0f)] float faceCap = 0.012f;

    [Header("비용")]
    [Tooltip("소지금(비우면 무료)")]
    [SerializeField] TradeCounter trade;
    [Tooltip("최소 폭에서 최대 폭까지 넓히는 총비용(G)")]
    [SerializeField, Min(0f)] float totalCost = 5000f;
    [Tooltip("이만큼(m) 더 넓힐 때마다 1cm당 비용이 두 배(작을수록 끝으로 갈수록 가파름)")]
    [SerializeField, Min(0.01f)] float doublingWidth = 0.12f;

    [Header("연출")]
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip tick;
    [SerializeField, Range(0f, 1f)] float tickVolume = 0.5f;
    [SerializeField] AudioClip thud;
    [SerializeField, Range(0f, 1f)] float thudVolume = 0.9f;
    [Tooltip("확정 때 한 번 터뜨리는 돌먼지(모양 = 상자 모서리, 크기는 넓힌 숫돌에 맞춤)")]
    [SerializeField] ParticleSystem dust;
    [Tooltip("숫돌 축에서 상판(홈 입구)까지 높이(m)")]
    [SerializeField, Min(0f)] float dustDrop = 0.058f;
    [Tooltip("상판 높이에서 숫돌이 차지하는 반폭(m, 먼지가 나는 양옆 선)")]
    [SerializeField, Min(0f)] float dustHalfWidth = 0.172f;
    [Tooltip("숫돌 폭 1m당 먼지 수(최소 24, 최대 220)")]
    [SerializeField, Min(1f)] float dustPerMeter = 200f;

    Vector3[] _src, _srcNormals, _verts, _normals;
    Vector4[] _srcTangents, _tangents;
    Vector3 _axis, _origin;
    float _lo, _hi, _toWorld, _min, _width, _shown, _scroll;
    Mesh _applied, _preview;
    Transform _ghost;
    Renderer _wheelRenderer;
    bool _ready;

    /// <summary>편집 중(진입 이동·확정 연출 포함). 이동·조준·E 사용은 모두 이 편집이 받는다.</summary>
    public bool Editing { get; private set; }
    public WorkStation Station => grind;
    /// <summary>진입이 끝나 휠·E를 받는 중(편집 안내 표시).</summary>
    public bool Ready => _ready;
    /// <summary>확정한 폭(m).</summary>
    public float Width => _width;
    /// <summary>폭을 바꿔 확정할 때 한 번(확정 직전 폭 → 확정 폭).</summary>
    public event Action<WheelWidthChange> Confirmed;
    /// <summary>지금 미리보기 폭으로 확정할 때 낼 비용(G, 줄이거나 같으면 0).</summary>
    public int PreviewCost => WheelCost.Of(new WheelWidthChange(_width, _shown), _min, Mathf.Max(_min, maxWidth), totalCost, doublingWidth);

    void Awake()
    {
        var mesh = wheel.sharedMesh;
        _src = mesh.vertices; _srcNormals = mesh.normals; _srcTangents = mesh.tangents;
        _verts = new Vector3[_src.Length]; _normals = new Vector3[_srcNormals.Length]; _tangents = new Vector4[_srcTangents.Length];
        _axis = wheel.transform.InverseTransformDirection(grinder.AxleWorld).normalized;   // 크랭크 쪽
        _origin = wheel.transform.InverseTransformPoint(grinder.AxlePoint);
        WheelStretch.Measure(_src, _origin, _axis, out _lo, out _hi, out float reach);
        _toWorld = wheel.transform.TransformVector(_axis).magnitude;
        _min = _width = _shown = (_hi - _lo) * _toWorld;   // 씬에 둔 기본 숫돌 폭 = 최솟값
        _wheelRenderer = wheel.GetComponent<Renderer>();
        _preview = TubeMesh.Build(reach * previewInflate, hubRadius / _toWorld);
        var ghost = new GameObject("WheelWidthPreview");
        _ghost = ghost.transform;
        _ghost.SetParent(wheel.transform, false);   // 숫돌과 함께 돎(축 대칭이라 보이는 모양은 그대로)
        _ghost.localRotation = Quaternion.FromToRotation(Vector3.forward, _axis);
        ghost.AddComponent<MeshFilter>().sharedMesh = _preview;
        var r = ghost.AddComponent<MeshRenderer>();
        r.sharedMaterial = previewMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ghost.SetActive(false);
    }

    void OnDestroy()
    {
        Destroy(_preview);
        if (_applied) Destroy(_applied);
    }

    /// <summary>화면 중앙이 숫돌을 가리킴(조준 안내 표시와 R 진입 조건).</summary>
    public bool Aimed() => _wheelRenderer.bounds.IntersectRay(new Ray(view.transform.position, view.transform.forward), out float d) && d <= reach;

    /// <summary>편집에 들어간다. 이미 편집·작업 중이거나 동작 중, 연마대 앞에 설 수 없거나 조수가 막으면 false.</summary>
    public bool Begin()
    {
        if (!CanBegin(out var spot) || player.Blocked(player.transform.position, spot.position)) return false;
        Editing = true;
        StartCoroutine(Enter(spot));
        return true;
    }

    /// <summary>지금 편집에 들어갈 수 있음(편집·작업·동작 중이 아니고 연마대 앞에 설 수 있음). R 안내 표시 조건.</summary>
    public bool CanBegin() => CanBegin(out _);

    bool CanBegin(out Pose spot)
    {
        spot = default;
        return !Editing && !work.Working && !work.Busy && work.GrindSpot(out spot);
    }

    IEnumerator Enter(Pose spot)
    {
        _ready = false;
        _scroll = 0f;
        yield return framing.Enter(forging.LookTarget(grind.Stand), grind.WorkFov, spot);
        if (framing.Cancelled)   // 옮겨 서는 도중 조수가 막음: 원래 시선·화각으로
        {
            yield return framing.Exit();
            Editing = false;
            yield break;
        }
        _shown = _width;
        ShowPreview();
        _ghost.gameObject.SetActive(true);
        _ready = true;
    }

    /// <summary>편집 중 입력: notches = 휠 칸(+ = 위 = 넓게), confirm = E(확정). 들어가는 중·확정 연출 중엔 무시. 소지금이 모자라 확정하지 못했으면 false.</summary>
    public bool Drive(float notches, bool confirm)
    {
        if (!_ready) return true;
        if (confirm)
        {
            int cost = PreviewCost;
            if (cost > 0 && trade && !trade.Purse.Spend(cost)) return false;   // 잔액 부족: 확정하지 않고 편집 유지(폭을 낮출 수 있음)
            StartCoroutine(Finish());
            return true;
        }
        _scroll += notches;
        int whole = (int)_scroll;   // 트랙패드처럼 잘게 들어와도 한 칸씩
        if (whole == 0) return true;
        _scroll -= whole;
        float next = Mathf.Clamp(_shown + whole * step, _min, Mathf.Max(_min, maxWidth));
        if (Mathf.Abs(next - _shown) < 1e-6f) return true;   // 끝에 닿아 그대로면 소리 없음
        _shown = next;
        ShowPreview();
        if (sfx && tick) sfx.PlayOneShot(tick, tickVolume);
        return true;
    }

    IEnumerator Finish()
    {
        _ready = false;
        _ghost.gameObject.SetActive(false);
        var change = new WheelWidthChange(_width, _shown);
        if (change.Changed)
        {
            if (!_applied) { _applied = Instantiate(wheel.sharedMesh); _applied.name = wheel.sharedMesh.name + " (폭 조절)"; wheel.sharedMesh = _applied; }
            Build(_applied, _shown);
            if (slot) slot.Apply(_shown - _min);
            _width = _shown;
            if (sfx && thud) sfx.PlayOneShot(thud, thudVolume);
            if (dust) Dust();
            Confirmed?.Invoke(change);
        }
        yield return framing.Exit();
        Editing = false;
    }

    /// <summary>미리보기 관을 지금 보여 줄 폭(크랭크 쪽 면 고정, 반대쪽으로 넓힘)에 맞추고 홈 미리보기도 같은 폭으로.</summary>
    void ShowPreview()
    {
        float grow = (_shown - _min) / _toWorld;
        _ghost.localPosition = _origin + _axis * (_lo - grow);
        _ghost.localScale = new Vector3(1f, 1f, _hi - _lo + grow);
    }

    /// <summary>바뀐 숫돌이 홈 입구(상판 높이)와 만나는 양옆 선 전체에서 짧게 한 번(상자 모서리 모양을 숫돌 폭에 맞춰 길게 → 한 점에 뭉치지 않음).</summary>
    void Dust()
    {
        float grow = (_width - _min) / _toWorld;
        var axle = grinder.AxleWorld;
        dust.transform.SetPositionAndRotation(wheel.transform.TransformPoint(_origin + _axis * ((_lo - grow + _hi) * 0.5f)) + Vector3.down * dustDrop,
            Quaternion.LookRotation(Vector3.Cross(axle, Vector3.up), Vector3.up));   // 로컬 x = 숫돌 축
        var shape = dust.shape;
        shape.scale = new Vector3(_width, 0.01f, dustHalfWidth * 2f);
        dust.Emit(Mathf.Clamp(Mathf.RoundToInt(_width * dustPerMeter), 24, 220));
    }

    /// <summary>원본 숫돌을 width(m) 폭으로 넓힌 모양을 mesh에 쓴다.</summary>
    void Build(Mesh mesh, float width)
    {
        WheelStretch.Apply(_src, _srcNormals, _srcTangents, _axis, _origin, _lo, _hi, (width - _min) / _toWorld, hubRadius / _toWorld, faceCap / _toWorld, _verts, _normals, _tangents);
        mesh.vertices = _verts;
        if (_normals.Length > 0) mesh.normals = _normals;
        if (_tangents.Length > 0) mesh.tangents = _tangents;
        mesh.RecalculateBounds();
    }
}
