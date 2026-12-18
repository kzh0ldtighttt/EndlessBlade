using System;
using UnityEngine;

/// <summary>원석 형태 키 4개(원석 → 납작 → 길쭉 → 칼날)를 만들고 진행도(0~1)로 보간한다.
/// 좌표는 원석 피벗 기준(+z = 칼끝, +y = 위, x = 폭). 바닥면은 항상 칼날 바닥(floor) 높이에 맞춘다.
/// 단조 순서(ForgeTiming): ① 초반 — 전체가 납작해짐 ② 중반 — 끝부분이 좁아져 칼끝이 잡힘(단면은 계속 조금씩 얇아짐)
/// ③ 후반 — 칼끝 쪽부터 몸통 쪽으로 날 단면이 잡힘. 길이(z)는 단계와 따로 타격마다 늘고(후반에 조금 빨라짐), 단면(x·y)과 길이의 진행을 따로 둔다.
/// 키 사이는 선형으로 이어 키 경계에서 변화가 멈췄다가 몰리지 않게 한다.
public static class OreShapes
{
    public const int KeyCount = 4;

    public static Vector3[][] BuildKeys(Vector3[] rock, Vector3 flatSize, Vector3 barSize, BladeProfile blade) => BuildKeys(rock, flatSize, barSize, blade, out _);

    /// <param name="lengthU">꼭짓점별 길이 비율(0 = 뿌리, 1 = 칼끝). 길이 방향 순위로 고르게 나눠 칼끝에도 꼭짓점이 충분히 간다.</param>
    public static Vector3[][] BuildKeys(Vector3[] rock, Vector3 flatSize, Vector3 barSize, BladeProfile blade, out float[] lengthU)
    {
        var keys = new Vector3[KeyCount][];
        for (int k = 0; k < KeyCount; k++) keys[k] = new Vector3[rock.Length];
        var b = new Bounds(rock[0], Vector3.zero);
        foreach (var p in rock) b.Encapsulate(p);
        var ext = Vector3.Max(b.extents, Vector3.one * 1e-5f);
        lengthU = RankU(rock, b.center.z, ext.z);
        float zc = blade.CenterZ;
        for (int i = 0; i < rock.Length; i++)
        {
            var d = rock[i] - b.center;
            var n = new Vector3(d.x / ext.x, d.y / ext.y, d.z / ext.z);
            float u = lengthU[i];
            float r = Mathf.Sqrt(Mathf.Max(1e-4f, 1f - n.z * n.z));
            float sx = Mathf.Clamp(n.x / r, -1f, 1f), sy = Mathf.Clamp(n.y / r, -1f, 1f);

            keys[0][i] = new Vector3(d.x, rock[i].y, d.z + zc);
            keys[1][i] = new Vector3(n.x * flatSize.x, n.y * flatSize.y, n.z * flatSize.z) * 0.5f + new Vector3(0f, 0f, zc);
            keys[2][i] = new Vector3(sx * barSize.x * 0.5f, sy * barSize.y * 0.5f, zc + (u - 0.5f) * barSize.z);
            blade.Sample(u, out var range, out float z);
            float taper = 1f - 0.7f * sx * sx;
            keys[3][i] = new Vector3(Mathf.Lerp(range.x, range.y, (sx + 1f) * 0.5f), (range.z + range.w) * 0.5f + sy * (range.w - range.z) * 0.5f * taper, z);
        }
        return keys;
    }

    /// <summary>길이(z) 순위로 0~1을 고르게 배정. 같은 z(UV 이음매로 겹친 꼭짓점)는 같은 값이라 틈이 생기지 않는다.</summary>
    static float[] RankU(Vector3[] rock, float zc, float ez)
    {
        int n = rock.Length;
        var order = new int[n];
        for (int i = 0; i < n; i++) order[i] = i;
        Array.Sort(order, (a, c) => rock[a].z.CompareTo(rock[c].z));
        var u = new float[n];
        for (int s = 0; s < n;)
        {
            int e = s;
            while (e + 1 < n && rock[order[e + 1]].z == rock[order[s]].z) e++;
            float v = n > 1 ? (s + e) * 0.5f / (n - 1) : 0.5f;
            for (int j = s; j <= e; j++) u[order[j]] = v;
            s = e + 1;
        }
        return u;
    }

    /// <summary>모든 꼭짓점이 같은 진행도인 형태(단계 구분 없음).</summary>
    public static Bounds Evaluate(Vector3[][] keys, float progress, float floor, Vector3[] into)
    {
        float s = Mathf.Clamp01(progress) * (KeyCount - 1);
        for (int i = 0; i < into.Length; i++) into[i] = At(keys, i, s);
        return SitOnFloor(into, floor);
    }

    /// <summary>단조 순서(timing)대로 진행도의 형태를 into에 쓰고(바닥 = floor) 그 범위를 돌려준다.</summary>
    public static Bounds Evaluate(Vector3[][] keys, float[] lengthU, float progress, ForgeTiming timing, float floor, Vector3[] into)
    {
        progress = Mathf.Clamp01(progress);
        float last = KeyCount - 1;
        float rough = timing.roughStage * EaseOut(progress / Mathf.Max(1e-4f, timing.tipEnd));   // 단면: 첫 타격부터 보이고 칼끝을 잡는 동안에도 조금씩 얇아짐
        float tip = Phase(progress, timing.roughEnd, timing.tipEnd), body = Phase(progress, timing.tipEnd, 1f);
        float sz = LengthStage(keys, Mathf.Lerp(progress, progress * progress, timing.lengthCurve));   // 길이: 타격마다 실제 길이가 고르게(후반에 조금 더) 늚
        for (int i = 0; i < into.Length; i++)
        {
            float u = lengthU[i];
            Vector2 roughXY = Linear(keys, i, rough), bladeXY = keys[KeyCount - 1][i];
            float t = Mathf.Clamp01((u - timing.tipStart) / Mathf.Max(1e-4f, 1f - timing.tipStart));   // 끝 구간 안 위치(0 시작, 1 끝)
            float wt = Smooth(t);
            var tipXY = new Vector2(roughXY.x * (1f - tip * t), roughXY.y * (1f - 0.4f * tip * t));   // 칼끝: 지금 길이 그대로, 끝 구간을 창끝처럼 곧게 좁히고 조금 얇게
            float lp = LocalProgress(body, u, timing.frontWidth);   // 후반 단면: 칼끝 쪽 → 몸통 쪽
            var bodyXY = Vector2.Lerp((Vector2)Linear(keys, i, Mathf.Lerp(rough, last, lp)), bladeXY, wt);   // 잡힌 칼끝은 그대로
            var xy = Vector2.Lerp(tipXY, bodyXY, lp);
            into[i] = new Vector3(xy.x, xy.y, Linear(keys, i, sz).z);
        }
        return SitOnFloor(into, floor);
    }

    /// <summary>progress 타격이 두드릴 길이 비율: 초반 몸통 가운데 근처, 중반 끝부분, 후반 칼끝 쪽 → 몸통 쪽.</summary>
    public static float StrikeU(float progress, ForgeTiming timing)
    {
        progress = Mathf.Clamp01(progress);
        if (progress < timing.roughEnd) return 0.5f + 0.12f * Mathf.Sin(progress * 37f);
        if (progress < timing.tipEnd) return Mathf.Lerp(0.95f, Mathf.Max(0.5f, timing.tipStart + 0.1f), Phase(progress, timing.roughEnd, timing.tipEnd));
        return Mathf.Min(timing.tipStart, FrontU(Phase(progress, timing.tipEnd, 1f), timing.frontWidth));
    }

    static float Phase(float p, float from, float to) => Mathf.Clamp01((p - from) / Mathf.Max(1e-4f, to - from));
    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }

    /// <summary>키 단계 s 사이를 직선으로 이은 i번 꼭짓점(키 경계에서 속도가 0이 되지 않음).</summary>
    static Vector3 Linear(Vector3[][] keys, int i, float s)
    {
        int k = Mathf.Clamp((int)s, 0, KeyCount - 2);
        return Vector3.LerpUnclamped(keys[k][i], keys[k + 1][i], s - k);
    }

    /// <summary>원석 길이에서 칼날 길이까지 fraction(0~1)만큼 늘어난 길이가 되는 키 단계(키 사이 길이는 선형으로 봄).</summary>
    static float LengthStage(Vector3[][] keys, float fraction)
    {
        float first = KeyLength(keys[0]), target = Mathf.Lerp(first, KeyLength(keys[KeyCount - 1]), Mathf.Clamp01(fraction)), from = first;
        for (int k = 0; k < KeyCount - 1; k++)
        {
            float to = KeyLength(keys[k + 1]);
            if (target <= to || k == KeyCount - 2) return k + (to - from > 1e-5f ? Mathf.Clamp01((target - from) / (to - from)) : 1f);
            from = to;
        }
        return KeyCount - 1;
    }

    static float KeyLength(Vector3[] key)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in key) { lo = Mathf.Min(lo, p.z); hi = Mathf.Max(hi, p.z); }
        return hi - lo;
    }

    /// <summary>키 단계 s(0 ~ KeyCount-1) 사이를 부드럽게 이은 i번 꼭짓점.</summary>
    static Vector3 At(Vector3[][] keys, int i, float s)
    {
        int k = Mathf.Clamp((int)s, 0, KeyCount - 2);
        return Vector3.LerpUnclamped(keys[k][i], keys[k + 1][i], Smooth(s - k));
    }

    static Bounds SitOnFloor(Vector3[] into, float floor)
    {
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = -min;
        foreach (var v in into) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
        float dy = floor - min.y;
        for (int i = 0; i < into.Length; i++) into[i].y += dy;
        min.y += dy; max.y += dy;
        var bounds = new Bounds();
        bounds.SetMinMax(min, max);
        return bounds;
    }

    /// <summary>길이 비율 u 위치의 진행도. 칼끝(u = 1)은 progress = width/(1+width)에 완성, 뿌리(u = 0)는 1에 완성.</summary>
    public static float LocalProgress(float progress, float u, float width) =>
        width <= 0f ? Mathf.Clamp01(progress) : Mathf.Clamp01((Mathf.Clamp01(progress) * (1f + width) - (1f - u)) / width);

    /// <summary>progress에서 성형 중인 전선 가운데의 길이 비율(이 위치를 두드림).</summary>
    public static float FrontU(float progress, float width) => Mathf.Clamp01(1f - Mathf.Clamp01(progress) * (1f + width) + width * 0.5f);

    /// <summary>길이 비율 u 근처(±band) 점들의 가운데 x·z와 가장 높은 y(윗면). 점이 없으면 전체 가운데.</summary>
    public static Vector3 PointAt(Vector3[] points, float[] lengthU, float u, float band)
    {
        float x = 0f, z = 0f, top = float.MinValue;
        int count = 0;
        for (int i = 0; i < points.Length; i++)
        {
            if (Mathf.Abs(lengthU[i] - u) > band) continue;
            x += points[i].x; z += points[i].z; top = Mathf.Max(top, points[i].y);
            count++;
        }
        return count > 0 ? new Vector3(x / count, top, z / count) : PointAt(points, lengthU, u, band * 2f + 0.01f);
    }

    /// <summary>z 근처(±band) 점들의 두께(y 범위). 집게가 물 두께.</summary>
    /// <summary>center를 지나는 수평 방향 dir의 뒤쪽 가장자리에서 inset만큼 안으로 들어온 점(높이 = 그곳 두께의 가운데)과 두께. 표본은 band 안의 꼭짓점.</summary>
    public static Vector3 EdgePoint(Vector3[] points, Vector3 center, Vector3 dir, float inset, float band, ref float thickness)
    {
        var side = new Vector3(dir.z, 0f, -dir.x);
        float edge = 0f;
        foreach (var p in points)
            if (Mathf.Abs(Vector3.Dot(p - center, side)) < band) edge = Mathf.Min(edge, Vector3.Dot(p - center, dir));
        var at = center + dir * Mathf.Min(0f, edge + inset);
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in points)
        {
            if ((p.x - at.x) * (p.x - at.x) + (p.z - at.z) * (p.z - at.z) > band * band) continue;
            lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y);
        }
        if (hi <= lo) return at;
        thickness = hi - lo;
        at.y = (lo + hi) * 0.5f;
        return at;
    }

    public static float ThicknessNear(Vector3[] points, float z, float band)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in points)
        {
            if (Mathf.Abs(p.z - z) > band) continue;
            lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y);
        }
        return hi > lo ? hi - lo : 0f;
    }
}

/// <summary>단조 단계 구간(진행도 0~1 기준).</summary>
[Serializable]
public struct ForgeTiming
{
    [Tooltip("초반(덩어리 → 납작·조금 길어짐)이 끝나는 진행도")] [Range(0.05f, 0.9f)] public float roughEnd;
    [Tooltip("중반(끝부분 칼끝 잡기)이 끝나는 진행도")] [Range(0.1f, 0.95f)] public float tipEnd;
    [Tooltip("초반이 끝났을 때 형태 단계(0 원석, 1 납작, 2 길쭉, 3 칼날). 이전 구현의 같은 시점 ≈ 1")] [Range(0f, 2f)] public float roughStage;
    [Tooltip("칼끝으로 좁히는 구간의 시작(길이 비율, 1 = 끝)")] [Range(0.3f, 0.95f)] public float tipStart;
    [Tooltip("후반 날 단면이 잡히는 전선 폭(길이 비율)")] [Range(0.05f, 1f)] public float frontWidth;
    [Tooltip("길이가 후반에 더 늘어나는 정도(0 = 타격마다 같은 길이, 1 = 갈수록 빨라짐)")] [Range(0f, 1f)] public float lengthCurve;

    public static ForgeTiming Default => new ForgeTiming { roughEnd = 0.35f, tipEnd = 0.6f, roughStage = 1.05f, tipStart = 0.7f, frontWidth = 0.4f, lengthCurve = 0.4f };
}
