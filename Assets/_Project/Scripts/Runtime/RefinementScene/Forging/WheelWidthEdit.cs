using System;
using System.Collections;
using UnityEngine;

/// <summary>PC 숫돌 폭 편집(씬 연결): 자유 이동 중 숫돌을 조준하고 Q를 누르면 연마 진입과 같은 자리(GrindStand)·시선·화각·이동 연출로 들어간다(옮겨 서다 막히면 진입 취소 그대로).
/// 들어가도 작업 모드·연마·감상은 시작하지 않고 손과 도구도 그대로다. 휠 한 칸마다 step씩 반투명 미리보기의 축 방향 폭만 바꾸고 눈금 소리를 내며(최소 = 처음 씬 숫돌 폭, 최대 = maxWidth),
/// E를 누르면 미리보기 폭으로 실제 숫돌 메시를 바꾸고 '쿵' 소리·돌먼지를 한 번 낸 뒤 나간다(폭이 그대로면 연출 없이 나감). 연마대는 다음 진입 때 폭을 다시 잰다(GrindBand).
/// 늘이기는 돌 두께 구간만(Core/WheelStretch, 축봉 끝·크랭크·고정부는 그대로). 확정 직전·확정 폭은 WheelWidthChange 하나로 Confirmed에 넘긴다(추후 비용).</summary>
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

    [Header("폭")]
    [Tooltip("휠 한 칸에 바뀌는 폭(m)")]
    [SerializeField, Min(0.001f)] float step = 0.005f;
    [Tooltip("최대 폭(m). 크랭크 쪽 고정부(GrindBracket)까지 숫돌 면에서 20.7mm, 3mm 남긴 대칭 폭")]
    [SerializeField, Min(0.01f)] float maxWidth = 0.1196f;
    [Tooltip("미리보기를 축에 수직 방향으로 키우는 배율(실제 숫돌과 겹쳐 깜빡이지 않게)")]
    [SerializeField, Range(1f, 1.02f)] float previewInflate = 1.004f;

    [Header("연출")]
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip tick;
    [SerializeField, Range(0f, 1f)] float tickVolume = 0.5f;
    [SerializeField] AudioClip thud;
    [SerializeField, Range(0f, 1f)] float thudVolume = 0.9f;
    [Tooltip("확정 때 한 번 터뜨리는 돌먼지")]
    [SerializeField] ParticleSystem dust;

    Vector3[] _src, _srcNormals, _verts, _normals;
    Vector4[] _srcTangents, _tangents;
    Vector3 _axis, _origin;
    float _center, _half, _toWorld, _min, _width, _shown, _scroll;
    Mesh _applied, _preview;
    GameObject _ghost;
    Renderer _wheelRenderer;
    bool _ready;

    /// <summary>편집 중(진입 이동·확정 연출 포함). 이동·조준·E 사용은 모두 이 편집이 받는다.</summary>
    public bool Editing { get; private set; }
    public WorkStation Station => grind;
    /// <summary>확정한 폭(m).</summary>
    public float Width => _width;
    /// <summary>폭을 바꿔 확정할 때 한 번(확정 직전 폭 → 확정 폭).</summary>
    public event Action<WheelWidthChange> Confirmed;

    void Awake()
    {
        var mesh = wheel.sharedMesh;
        _src = mesh.vertices; _srcNormals = mesh.normals; _srcTangents = mesh.tangents;
        _verts = new Vector3[_src.Length]; _normals = new Vector3[_srcNormals.Length]; _tangents = new Vector4[_srcTangents.Length];
        _axis = wheel.transform.InverseTransformDirection(grinder.AxleWorld).normalized;
        WheelStretch.Measure(_src, _axis, out _origin, out _center, out _half);
        _toWorld = wheel.transform.TransformVector(_axis).magnitude;
        _min = _width = _shown = _half * 2f * _toWorld;   // 씬에 둔 기본 숫돌 폭 = 최솟값
        _wheelRenderer = wheel.GetComponent<Renderer>();
        _preview = Instantiate(mesh);
        _preview.name = mesh.name + " (폭 미리보기)";
        _ghost = new GameObject("WheelWidthPreview");
        _ghost.transform.SetParent(wheel.transform, false);   // 숫돌과 함께 돎
        _ghost.AddComponent<MeshFilter>().sharedMesh = _preview;
        var r = _ghost.AddComponent<MeshRenderer>();
        r.sharedMaterial = previewMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _ghost.SetActive(false);
    }

    void OnDestroy()
    {
        Destroy(_preview);
        if (_applied) Destroy(_applied);
    }

    /// <summary>화면 중앙이 숫돌을 가리킴(Q를 누른 때만 부름).</summary>
    public bool Aimed() => _wheelRenderer.bounds.IntersectRay(new Ray(view.transform.position, view.transform.forward), out float d) && d <= reach;

    /// <summary>편집에 들어간다. 이미 편집·작업 중이거나 동작 중, 연마대 앞에 설 수 없거나 조수가 막으면 false.</summary>
    public bool Begin()
    {
        if (Editing || work.Working || work.Busy || !work.GrindSpot(out var spot) || player.Blocked(player.transform.position, spot.position)) return false;
        Editing = true;
        StartCoroutine(Enter(spot));
        return true;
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
        Build(_preview, _shown, previewInflate);
        _ghost.SetActive(true);
        _ready = true;
    }

    /// <summary>편집 중 입력: notches = 휠 칸(+ = 위 = 넓게), confirm = E(확정). 들어가는 중·확정 연출 중엔 무시.</summary>
    public void Drive(float notches, bool confirm)
    {
        if (!_ready) return;
        if (confirm) { StartCoroutine(Finish()); return; }
        _scroll += notches;
        int whole = (int)_scroll;   // 트랙패드처럼 잘게 들어와도 한 칸씩
        if (whole == 0) return;
        _scroll -= whole;
        float next = Mathf.Clamp(_shown + whole * step, _min, Mathf.Max(_min, maxWidth));
        if (Mathf.Abs(next - _shown) < 1e-6f) return;   // 끝에 닿아 그대로면 소리 없음
        _shown = next;
        Build(_preview, _shown, previewInflate);
        if (sfx && tick) sfx.PlayOneShot(tick, tickVolume);
    }

    IEnumerator Finish()
    {
        _ready = false;
        _ghost.SetActive(false);
        var change = new WheelWidthChange(_width, _shown);
        if (change.Changed)
        {
            if (!_applied) { _applied = Instantiate(wheel.sharedMesh); _applied.name = wheel.sharedMesh.name + " (폭 조절)"; wheel.sharedMesh = _applied; }
            Build(_applied, _shown, 1f);
            _width = _shown;
            if (sfx && thud) sfx.PlayOneShot(thud, thudVolume);
            if (dust) dust.Play();
            Confirmed?.Invoke(change);   // 비용: change.Grown(m)만큼(지금은 차감 없음)
        }
        yield return framing.Exit();
        Editing = false;
    }

    /// <summary>원본 숫돌을 width(m) 폭으로 늘린 모양을 mesh에 쓴다.</summary>
    void Build(Mesh mesh, float width, float radial)
    {
        float factor = width / Mathf.Max(1e-5f, _half * 2f * _toWorld);
        WheelStretch.Apply(_src, _srcNormals, _srcTangents, _axis, _origin, _center, _half, factor, radial, _verts, _normals, _tangents);
        mesh.vertices = _verts;
        if (_normals.Length > 0) mesh.normals = _normals;
        if (_tangents.Length > 0) mesh.tangents = _tangents;
        mesh.RecalculateBounds();
    }
}
