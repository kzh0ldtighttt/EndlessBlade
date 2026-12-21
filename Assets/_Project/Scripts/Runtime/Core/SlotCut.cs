using System.Collections.Generic;
using UnityEngine;

/// <summary>메시에서 축 정렬 상자 안 부분을 잘라 낸다(씬과 무관한 순수 로직). 상자와 겹치는 삼각형만 상자 면 6개로 차례로 나눠
/// 바깥 조각은 남기고 마지막 안쪽 조각은 버린다(볼록 상자라 정확한 차집합). 위치·법선·UV·접선은 잘린 변에서 선형 보간한다.
/// 상자와 안 겹치는 삼각형과 원래 꼭짓점 번호는 그대로 둔다.</summary>
public static class SlotCut
{
    struct V { public Vector3 p, n; public Vector2 uv; public Vector4 t; }

    public static void Cut(Vector3[] pos, Vector3[] nrm, Vector2[] uv, Vector4[] tan, int[] tris, Bounds box,
        List<Vector3> oPos, List<Vector3> oNrm, List<Vector2> oUv, List<Vector4> oTan, List<int> oTris)
    {
        bool hasN = nrm != null && nrm.Length == pos.Length, hasUv = uv != null && uv.Length == pos.Length, hasT = tan != null && tan.Length == pos.Length;
        oPos.Clear(); oNrm.Clear(); oUv.Clear(); oTan.Clear(); oTris.Clear();
        oPos.AddRange(pos);
        if (hasN) oNrm.AddRange(nrm);
        if (hasUv) oUv.AddRange(uv);
        if (hasT) oTan.AddRange(tan);
        var cur = new List<V>(8); var inside = new List<V>(8); var outside = new List<V>(8);
        for (int i = 0; i < tris.Length; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            var tb = new Bounds(pos[a], Vector3.zero); tb.Encapsulate(pos[b]); tb.Encapsulate(pos[c]);
            if (!tb.Intersects(box)) { oTris.Add(a); oTris.Add(b); oTris.Add(c); continue; }
            cur.Clear();
            foreach (int k in new[] { a, b, c })
                cur.Add(new V { p = pos[k], n = hasN ? nrm[k] : Vector3.up, uv = hasUv ? uv[k] : Vector2.zero, t = hasT ? tan[k] : Vector4.zero });
            for (int plane = 0; plane < 6 && cur.Count >= 3; plane++)
            {
                int axis = plane >> 1;
                float sign = (plane & 1) == 0 ? 1f : -1f, value = (plane & 1) == 0 ? box.min[axis] : box.max[axis];
                Split(cur, axis, value, sign, inside, outside);
                if (outside.Count >= 3) Emit(outside, hasN, hasUv, hasT, oPos, oNrm, oUv, oTan, oTris);
                cur.Clear(); cur.AddRange(inside);
            }
        }
    }

    // sign × (p[axis] − value) ≥ 0 = 상자 안쪽
    static void Split(List<V> poly, int axis, float value, float sign, List<V> inside, List<V> outside)
    {
        inside.Clear(); outside.Clear();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            float da = sign * (a.p[axis] - value), db = sign * (b.p[axis] - value);
            if (da >= 0f) inside.Add(a); else outside.Add(a);
            if ((da >= 0f) != (db >= 0f))
            {
                float t = da / (da - db);
                var m = new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t).normalized, uv = Vector2.Lerp(a.uv, b.uv, t), t = Vector4.Lerp(a.t, b.t, t) };
                inside.Add(m); outside.Add(m);
            }
        }
    }

    static void Emit(List<V> poly, bool hasN, bool hasUv, bool hasT, List<Vector3> oPos, List<Vector3> oNrm, List<Vector2> oUv, List<Vector4> oTan, List<int> oTris)
    {
        int start = oPos.Count;
        foreach (var v in poly)
        {
            oPos.Add(v.p);
            if (hasN) oNrm.Add(v.n);
            if (hasUv) oUv.Add(v.uv);
            if (hasT) oTan.Add(v.t);
        }
        for (int i = 1; i + 1 < poly.Count; i++) { oTris.Add(start); oTris.Add(start + i); oTris.Add(start + i + 1); }
    }
}
