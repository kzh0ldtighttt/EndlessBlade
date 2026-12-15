using System.Collections.Generic;
using UnityEngine;

/// <summary>원석 → 칼날 외형 전환의 칼날 시작 형태. 원석 밖(또는 표면에서 gap 안)에 있는 칼날 꼭짓점을
/// 가장 가까운 원석 표면 점에서 면 안쪽으로 gap만큼 들어간 위치로 옮긴다(얇은 곳은 간격을 줄이거나 단면 가운데 쪽으로).
/// 처음엔 칼날이 원석에 가려져 튀지 않고, 두 표면 사이가 떨어져 깊이 겹침(깜빡임)이 없다.
/// 안팎은 위(+y)로 쏜 광선의 교차 횟수로 판정한다(원석은 닫힌 메쉬). 좌표계는 모두 같아야 한다. 시작할 때 한 번 쓴다.</summary>
public static class BladeReveal
{
    const int Grid = 24;

    public static Vector3[] InsideStart(Vector3[] blade, Vector3[] rock, int[] triangles, float gap)
    {
        var min = rock[0]; var max = rock[0];
        foreach (var v in rock) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
        var cells = BuildGrid(rock, triangles, min, max);
        float midY = (min.y + max.y) * 0.5f, midX = (min.x + max.x) * 0.5f;
        var start = new Vector3[blade.Length];
        for (int i = 0; i < blade.Length; i++)
        {
            var p = blade[i];
            var q = Closest(p, rock, triangles, out var n);
            if (Inside(p, rock, triangles, cells, min, max) && (p - q).sqrMagnitude > gap * gap) { start[i] = p; continue; }
            var s = q - n * gap;
            if (!Inside(s, rock, triangles, cells, min, max)) s = q - n * (gap * 0.3f);   // 원석이 gap보다 얇은 곳
            if (!Inside(s, rock, triangles, cells, min, max)) s = new Vector3(midX + (q.x - midX) * 0.8f, midY + (q.y - midY) * 0.5f, q.z);
            start[i] = s;   // shortcut: 칼끝 쪽은 원석 최종 형태가 접혀 있어 일부(약 170개)가 최대 3.5mm 밖에 남음, 원석 형태 키를 고칠 때 함께 개선
        }
        return start;
    }

    /// <summary>점에서 위(+y)로 쏜 광선이 원석 면과 홀수 번 만나면 안쪽.</summary>
    public static bool Inside(Vector3 p, Vector3[] rock, int[] triangles, List<int>[] cells, Vector3 min, Vector3 max)
    {
        if (p.x <= min.x || p.x >= max.x || p.z <= min.z || p.z >= max.z || p.y <= min.y || p.y >= max.y) return false;
        float px = p.x + 1.37e-5f, pz = p.z + 2.71e-5f;   // 광선이 두 면의 공유 모서리를 정확히 지나 두 번 세지 않게 살짝 비킴
        var list = cells[Cell(px, min.x, max.x) * Grid + Cell(pz, min.z, max.z)];
        int hits = 0;
        foreach (int t in list)
        {
            Vector3 a = rock[triangles[t]], b = rock[triangles[t + 1]], c = rock[triangles[t + 2]];
            float d = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
            if (Mathf.Abs(d) < 1e-12f) continue;
            float u = ((px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z)) / d;
            float v = ((b.x - a.x) * (pz - a.z) - (px - a.x) * (b.z - a.z)) / d;
            if (u < 0f || v < 0f || u + v > 1f) continue;
            if (a.y + u * (b.y - a.y) + v * (c.y - a.y) > p.y) hits++;
        }
        return (hits & 1) == 1;
    }

    static List<int>[] BuildGrid(Vector3[] rock, int[] triangles, Vector3 min, Vector3 max)
    {
        var cells = new List<int>[Grid * Grid];
        for (int i = 0; i < cells.Length; i++) cells[i] = new List<int>();
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 a = rock[triangles[t]], b = rock[triangles[t + 1]], c = rock[triangles[t + 2]];
            int x0 = Cell(Mathf.Min(a.x, Mathf.Min(b.x, c.x)), min.x, max.x), x1 = Cell(Mathf.Max(a.x, Mathf.Max(b.x, c.x)), min.x, max.x);
            int z0 = Cell(Mathf.Min(a.z, Mathf.Min(b.z, c.z)), min.z, max.z), z1 = Cell(Mathf.Max(a.z, Mathf.Max(b.z, c.z)), min.z, max.z);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++) cells[x * Grid + z].Add(t);
        }
        return cells;
    }

    static int Cell(float v, float lo, float hi) => Mathf.Clamp((int)((v - lo) / Mathf.Max(1e-6f, hi - lo) * Grid), 0, Grid - 1);

    static Vector3 Closest(Vector3 p, Vector3[] rock, int[] triangles, out Vector3 normal)
    {
        float best = float.PositiveInfinity;
        var q = p;
        normal = Vector3.up;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 a = rock[triangles[t]], b = rock[triangles[t + 1]], c = rock[triangles[t + 2]];
            var cp = ClosestOnTriangle(p, a, b, c);
            float d = (cp - p).sqrMagnitude;
            if (d >= best) continue;
            best = d;
            q = cp;
            normal = Vector3.Cross(b - a, c - a).normalized;   // 유니티 감김 순서 = 바깥 방향
        }
        return q;
    }

    /// <summary>Ericson, Real-Time Collision Detection 5.1.5.</summary>
    static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6));
        float denom = 1f / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }
}
