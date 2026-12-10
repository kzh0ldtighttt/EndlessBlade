using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 에디터 미리보기용 꼬리 띠 메쉬. 미리보기 공간에선 TrailRenderer 굵기가 0으로 계산돼 안 그려지므로,
/// 같은 설정(굵기 곡선·색 그라디언트)으로 카메라를 향한 띠를 직접 만든다. u = 0 머리(최신) → 1 꼬리.
/// </summary>
public class VfxTrailRibbon : System.IDisposable
{
    public readonly Mesh Mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
    readonly List<Vector3> _v = new List<Vector3>();
    readonly List<Color> _c = new List<Color>();
    readonly List<Vector2> _uv = new List<Vector2>();
    readonly List<int> _tri = new List<int>();

    /// <param name="pts">오래된 점 → 최신 점 순서(월드 좌표)</param>
    public void Build(TrailRenderer tr, List<Vector3> pts, Vector3 camPos)
    {
        _v.Clear(); _c.Clear(); _uv.Clear(); _tri.Clear();
        Mesh.Clear();
        int n = pts.Count;
        if (n < 2) return;
        float dist = 0f;   // 머리에서부터 잰 거리(Tile 모드 텍스처 좌표)
        for (int i = n - 1; i > 0; i--) dist += Vector3.Distance(pts[i], pts[i - 1]);
        for (int i = 0; i < n; i++)
        {
            float u = (n - 1 - i) / (float)(n - 1);
            var p = pts[i];
            var dir = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
            var side = Vector3.Cross(dir, camPos - p).normalized * (tr.widthMultiplier * tr.widthCurve.Evaluate(u) * 0.5f);
            var col = tr.colorGradient.Evaluate(u);
            _v.Add(p - side); _v.Add(p + side);
            _c.Add(col); _c.Add(col);
            float x = tr.textureMode == LineTextureMode.Tile ? dist * tr.textureScale.x : u;
            if (i < n - 1) dist -= Vector3.Distance(pts[i], pts[i + 1]);
            _uv.Add(new Vector2(x, 0f)); _uv.Add(new Vector2(x, 1f));
            if (i == 0) continue;
            int a = (i - 1) * 2;
            _tri.Add(a); _tri.Add(a + 2); _tri.Add(a + 1);
            _tri.Add(a + 1); _tri.Add(a + 2); _tri.Add(a + 3);
            _tri.Add(a); _tri.Add(a + 1); _tri.Add(a + 2);          // 뒷면도(머티리얼이 뒷면을 버려도 보이게)
            _tri.Add(a + 1); _tri.Add(a + 3); _tri.Add(a + 2);
        }
        Mesh.SetVertices(_v); Mesh.SetColors(_c); Mesh.SetUVs(0, _uv); Mesh.SetTriangles(_tri, 0);
        Mesh.RecalculateBounds();
    }

    public void Dispose() => Object.DestroyImmediate(Mesh);
}
