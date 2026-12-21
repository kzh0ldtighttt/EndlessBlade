using UnityEngine;

/// <summary>완성 칼날의 위치별 연마 상태: 칼날 메시를 두 면(로컬 -y = 면 0, +y = 면 1) × 길이 칸으로 나눈 연마 지도(Core/GrindMap)를 만들고,
/// 칸별 연마량을 metallicRoughness 텍스처(G = 거칠기, B = 금속성 배율)로 칠해 같은 렌더러의 PropertyBlock에 넣는다.
/// 0% = 담금질 직후 무광, 100% = 연마 끝 광택(값은 HeatGlow). 감상 복제본은 PropertyBlock을 그대로 복사하므로 같은 상태가 보인다.</summary>
public class GrindGloss : MonoBehaviour
{
    static readonly int MetallicRoughness = Shader.PropertyToID("metallicRoughnessTexture");

    [SerializeField] OreView ore;
    [SerializeField] HeatGlow glow;
    [Tooltip("칼날 길이 방향 칸 수(숫돌 폭보다 충분히 잘게)")]
    [SerializeField, Range(8, 256)] int bins = 64;
    [Tooltip("광택 텍스처 해상도(칼날 UV 전체)")]
    [SerializeField] int textureSize = 512;
    [Tooltip("이보다 옆으로 누운 면(법선 y 성분)은 날·등의 가장자리로 보고 연마 대상에서 뺀다")]
    [SerializeField, Range(0f, 1f)] float edgeNormal = 0.3f;
    [Tooltip("텍스처를 다시 칠하는 최소 간격(초)")]
    [SerializeField, Min(0f)] float paintInterval = 0.1f;

    GrindMap _map;
    Texture2D _texture;
    Color32[] _pixels;
    int[] _cell;
    float _lastPaint = -1f;
    bool _dirty;

    /// <summary>전체 연마율(0~1).</summary>
    public float Progress => _map?.Progress ?? 0f;
    public GrindMap Map => _map;
    /// <summary>탕(손잡이에 들어가는 좁은 뿌리)이 끝나고 칼날이 시작되는 길이 비율(0~1). 진행도 아이콘이 칼날 부분만 칸에 대응할 때.</summary>
    public float BladeStart { get; private set; }

    /// <summary>지도가 있거나 지금 만들 수 있으면 true(연마 전에도 진행도를 보여 줄 때).</summary>
    public bool Ready => _map != null || Build();

    /// <summary>face 면의 칼날 길이 비율 [from, to] 띠를 전체 연마율 amount만큼 간다(처음 부를 때 지도를 만든다).</summary>
    public void Grind(int face, float from, float to, float amount)
    {
        if (_map == null && !Build()) return;
        if (_map.Apply(face, from, to, amount) > 0f) _dirty = true;
    }

    /// <summary>앞·뒷면 모든 칸을 같은 연마량(0~1)으로 두고 바로 다시 칠한다(테스트 단축키). 지도를 만들 수 없으면(원석) 무시.</summary>
    public void SetLevel(float level)
    {
        if (_map == null && !Build()) return;
        _map.Fill(level);
        _dirty = false;
        Paint();
    }

    /// <summary>연마 지도를 버리고 칼날 재질 원래 광택으로 되돌린다(테스트 단축키 1·2). 다음에 갈 때 다시 만든다.</summary>
    public void Clear()
    {
        if (_map == null) return;
        var renderer = glow.FinishedRenderer;
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        var own = renderer.sharedMaterial ? renderer.sharedMaterial.GetTexture(MetallicRoughness) : null;
        block.SetTexture(MetallicRoughness, own ? own : Texture2D.whiteTexture);   // PropertyBlock은 속성 하나만 지울 수 없어 재질 값으로 덮음
        renderer.SetPropertyBlock(block);
        glow.SetGlossMapped(false);
        Destroy(_texture);
        _texture = null;
        _map = null;
        _dirty = false;
    }

    void LateUpdate()
    {
        if (!_dirty || Time.time - _lastPaint < paintInterval) return;
        _dirty = false;
        _lastPaint = Time.time;
        Paint();
    }

    bool Build()
    {
        var renderer = glow.FinishedRenderer;
        if (!renderer || !ore.IsFinished) return false;
        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        var verts = mesh.vertices; var uvs = mesh.uv; var tris = mesh.triangles;
        var toOre = ore.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        var p = new Vector3[verts.Length];
        float root = float.MaxValue, tip = float.MinValue;
        for (int i = 0; i < verts.Length; i++) { p[i] = toOre.MultiplyPoint3x4(verts[i]); root = Mathf.Min(root, p[i].z); tip = Mathf.Max(tip, p[i].z); }
        float length = Mathf.Max(1e-4f, tip - root);
        var area = new float[bins * 2];
        BladeStart = MeasureBladeStart(p, root, length);
        _cell = new int[textureSize * textureSize];
        for (int i = 0; i < _cell.Length; i++) _cell[i] = -1;
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            var n = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
            float ny = n.y / Mathf.Max(1e-12f, n.magnitude);
            if (Mathf.Abs(ny) < edgeNormal) continue;
            int face = ny > 0f ? 1 : 0;
            area[face * bins + Bin((p[a].z + p[b].z + p[c].z) / 3f, root, length)] += n.magnitude * 0.5f;
            Raster(uvs[a], uvs[b], uvs[c], p[a].z, p[b].z, p[c].z, face, root, length);
        }
        for (int k = 0; k < 2; k++) Dilate();   // UV 섬 가장자리 번짐 방지
        _map = new GrindMap(area);
        _texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, true, true) { name = "GrindGloss", wrapMode = TextureWrapMode.Clamp };
        _pixels = new Color32[_cell.Length];
        Paint();
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetTexture(MetallicRoughness, _texture);
        renderer.SetPropertyBlock(block);
        glow.SetGlossMapped(true);
        return true;
    }

    /// <summary>칸별 가로 폭(최소~최대 x, 휜 칼날도 칸 안의 폭)이 탕 폭의 1.6배 또는 최대 폭의 20%를 처음 넘는 칸.</summary>
    float MeasureBladeStart(Vector3[] p, float root, float length)
    {
        var lo = new float[bins]; var hi = new float[bins];
        for (int b = 0; b < bins; b++) { lo[b] = float.MaxValue; hi[b] = float.MinValue; }
        foreach (var v in p) { int b = Bin(v.z, root, length); lo[b] = Mathf.Min(lo[b], v.x); hi[b] = Mathf.Max(hi[b], v.x); }
        float tang = -1f, widest = 0f;
        for (int b = 0; b < bins; b++) if (hi[b] >= lo[b]) { if (tang < 0f) tang = hi[b] - lo[b]; widest = Mathf.Max(widest, hi[b] - lo[b]); }
        float limit = Mathf.Max(tang * 1.6f, widest * 0.2f);
        for (int b = 0; b < bins; b++) if (hi[b] - lo[b] > limit) return (float)b / bins;
        return 0f;
    }

    int Bin(float z, float root, float length) => Mathf.Clamp((int)((z - root) / length * bins), 0, bins - 1);

    void Raster(Vector2 ua, Vector2 ub, Vector2 uc, float za, float zb, float zc, int face, float root, float length)
    {
        ua *= textureSize; ub *= textureSize; uc *= textureSize;
        float area = (ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y);
        if (Mathf.Abs(area) < 1e-9f) return;
        int x0 = Mathf.Max(0, (int)Mathf.Min(ua.x, Mathf.Min(ub.x, uc.x))), x1 = Mathf.Min(textureSize - 1, (int)Mathf.Max(ua.x, Mathf.Max(ub.x, uc.x)));
        int y0 = Mathf.Max(0, (int)Mathf.Min(ua.y, Mathf.Min(ub.y, uc.y))), y1 = Mathf.Min(textureSize - 1, (int)Mathf.Max(ua.y, Mathf.Max(ub.y, uc.y)));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float w0 = ((ub.x - px) * (uc.y - py) - (uc.x - px) * (ub.y - py)) / area;
                float w1 = ((uc.x - px) * (ua.y - py) - (ua.x - px) * (uc.y - py)) / area;
                float w2 = 1f - w0 - w1;
                if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                _cell[y * textureSize + x] = face * bins + Bin(w0 * za + w1 * zb + w2 * zc, root, length);
            }
    }

    void Dilate()
    {
        var src = (int[])_cell.Clone();
        for (int y = 0; y < textureSize; y++)
            for (int x = 0; x < textureSize; x++)
            {
                int i = y * textureSize + x;
                if (src[i] >= 0) continue;
                if (x > 0 && src[i - 1] >= 0) _cell[i] = src[i - 1];
                else if (x < textureSize - 1 && src[i + 1] >= 0) _cell[i] = src[i + 1];
                else if (y > 0 && src[i - textureSize] >= 0) _cell[i] = src[i - textureSize];
                else if (y < textureSize - 1 && src[i + textureSize] >= 0) _cell[i] = src[i + textureSize];
            }
    }

    /// <summary>칸 연마량 l: 거칠기 = 담금질 값 × lerp(1, 연마/담금질, l), 금속성 = 연마 값 × lerp(담금질/연마, 1, l) (계수는 HeatGlow가 담금질 거칠기·연마 금속성으로 둠).</summary>
    void Paint()
    {
        float roughRatio = glow.PolishRoughness / Mathf.Max(1e-4f, glow.QuenchRoughness);
        float metalRatio = glow.QuenchMetallic / Mathf.Max(1e-4f, glow.PolishMetallic);
        var level = _map.Level;
        for (int i = 0; i < _pixels.Length; i++)
        {
            float l = _cell[i] >= 0 ? level[_cell[i]] : 0f;
            _pixels[i] = new Color32(255, (byte)(255f * Mathf.Lerp(1f, roughRatio, l)), (byte)(255f * Mathf.Min(1f, Mathf.Lerp(metalRatio, 1f, l))), 255);
        }
        _texture.SetPixels32(_pixels);
        _texture.Apply(true);
    }

    void OnDestroy() { if (_texture) Destroy(_texture); }
}
