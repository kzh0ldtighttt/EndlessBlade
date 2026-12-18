using UnityEngine;

/// <summary>기름 수면(OilSurface, 기본 원기둥)의 메시를 같은 반지름의 원판으로 바꾸고 OilRipples 높이로 꼭짓점을 움직인다(플레이 중에만).
/// 원판 안에서만 그려지므로 물결이 통 밖으로 나가지 않는다. 물결이 다 잦아들면 평평하게 되돌리고 갱신을 멈춘다.</summary>
[RequireComponent(typeof(MeshFilter))]
public class OilSurfaceWave : MonoBehaviour
{
    [Tooltip("물결이 퍼지는 속도(m/초)")]
    [SerializeField, Min(0f)] float speed = 0.28f;
    [Tooltip("물결 마루 사이 거리(m)")]
    [SerializeField, Min(0.005f)] float wavelength = 0.045f;
    [Tooltip("물결 고리 묶음의 두께(m). 클수록 마루가 여러 겹")]
    [SerializeField, Min(0.005f)] float width = 0.05f;
    [Tooltip("물결이 잦아드는 시간(초, 이 시간마다 약 1/3로)")]
    [SerializeField, Min(0.05f)] float decay = 0.7f;
    [Tooltip("통 벽 쪽에서 물결이 0으로 줄어드는 폭(m)")]
    [SerializeField, Min(0.001f)] float edge = 0.025f;
    [Tooltip("원판 반지름 방향 분할 수(시작할 때만 반영)")]
    [SerializeField, Range(4, 64)] int rings = 28;
    [Tooltip("원판 둘레 분할 수(시작할 때만 반영)")]
    [SerializeField, Range(8, 256)] int segments = 96;

    const float Top = 1f, LocalRadius = 0.5f;   // 기본 원기둥 윗면 높이·반지름(로컬)
    OilRipples _ripples;
    Mesh _mesh;
    Vector3[] _verts;
    Vector2[] _metric;   // 꼭짓점의 수면 가운데 기준 위치(m, 로컬 축)
    Vector3 _scale;
    bool _flat = true;

    void Awake()
    {
        _scale = transform.lossyScale;
        _ripples = new OilRipples(LocalRadius * _scale.x, speed, wavelength, width, decay, edge);
        _mesh = BuildDisk();
        GetComponent<MeshFilter>().mesh = _mesh;
    }

    void OnDestroy() { if (_mesh) Destroy(_mesh); }

    /// <summary>world 지점(높이는 무시)에서 높이 amp(m)의 물결을 일으킨다.</summary>
    public void Pulse(Vector3 world, float amp)
    {
        if (_ripples == null) return;
        var p = transform.InverseTransformPoint(world);
        _ripples.Add(new Vector2(p.x * _scale.x, p.z * _scale.z), amp);
        _flat = false;
    }

    void Update()
    {
        if (_flat || Time.deltaTime <= 0f) return;
        _ripples.Advance(Time.deltaTime);
        bool calm = _ripples.Calm;
        if (calm) _ripples.Clear();
        for (int i = 0; i < _verts.Length; i++) _verts[i].y = Top + _ripples.Height(_metric[i]) / _scale.y;
        _mesh.SetVertices(_verts);
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
        _flat = calm;
    }

    Mesh BuildDisk()
    {
        int n = 1 + rings * segments;
        _verts = new Vector3[n];
        _metric = new Vector2[n];
        _verts[0] = new Vector3(0f, Top, 0f);
        for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segments; s++)
            {
                float a = 2f * Mathf.PI * s / segments, rad = LocalRadius * r / rings;
                int i = Index(r, s);
                _verts[i] = new Vector3(Mathf.Cos(a) * rad, Top, Mathf.Sin(a) * rad);
                _metric[i] = new Vector2(_verts[i].x * _scale.x, _verts[i].z * _scale.z);
            }
        var tris = new int[segments * (2 * rings - 1) * 3];
        int t = 0;
        for (int s = 0; s < segments; s++)
        {
            int s1 = (s + 1) % segments;
            t = Tri(tris, t, 0, Index(1, s1), Index(1, s));   // 위에서 볼 때 앞면(법선 +y)
            for (int r = 1; r < rings; r++)
            {
                t = Tri(tris, t, Index(r, s), Index(r + 1, s1), Index(r + 1, s));
                t = Tri(tris, t, Index(r, s), Index(r, s1), Index(r + 1, s1));
            }
        }
        var mesh = new Mesh { name = "OilSurfaceDisk" };
        mesh.MarkDynamic();
        mesh.SetVertices(_verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    int Index(int ring, int seg) => 1 + (ring - 1) * segments + seg;
    static int Tri(int[] t, int i, int a, int b, int c) { t[i] = a; t[i + 1] = b; t[i + 2] = c; return i + 3; }
}
