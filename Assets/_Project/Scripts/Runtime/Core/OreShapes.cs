using UnityEngine;

/// <summary>원석 형태 키 4개(원석 → 납작 → 길쭉 → 칼날)를 만들고 진행도(0~1)로 보간한다.
/// 좌표는 원석 피벗 기준(+z = 칼끝, +y = 위, x = 폭). 바닥면은 항상 칼날 바닥(floor) 높이에 맞춘다.</summary>
public static class OreShapes
{
    public const int KeyCount = 4;

    public static Vector3[][] BuildKeys(Vector3[] rock, Vector3 flatSize, Vector3 barSize, BladeProfile blade)
    {
        var keys = new Vector3[KeyCount][];
        for (int k = 0; k < KeyCount; k++) keys[k] = new Vector3[rock.Length];
        var b = new Bounds(rock[0], Vector3.zero);
        foreach (var p in rock) b.Encapsulate(p);
        var ext = Vector3.Max(b.extents, Vector3.one * 1e-5f);
        float zc = blade.CenterZ;
        for (int i = 0; i < rock.Length; i++)
        {
            var d = rock[i] - b.center;
            var n = new Vector3(d.x / ext.x, d.y / ext.y, d.z / ext.z);   // 대략 단위 구 안
            float u = 1f - Mathf.Acos(Mathf.Clamp(n.z, -1f, 1f)) / Mathf.PI;   // 길이 방향 0~1, 고르게 퍼지도록 각도 기준
            float r = Mathf.Sqrt(Mathf.Max(1e-4f, 1f - n.z * n.z));
            float sx = Mathf.Clamp(n.x / r, -1f, 1f), sy = Mathf.Clamp(n.y / r, -1f, 1f);   // 단면 안 위치

            keys[0][i] = new Vector3(d.x, rock[i].y, d.z + zc);
            keys[1][i] = new Vector3(n.x * flatSize.x, n.y * flatSize.y, n.z * flatSize.z) * 0.5f + new Vector3(0f, 0f, zc);
            keys[2][i] = new Vector3(sx * barSize.x * 0.5f, sy * barSize.y * 0.5f, zc + (u - 0.5f) * barSize.z);
            blade.Sample(u, out var range, out float z);
            float taper = 1f - 0.7f * sx * sx;   // 가장자리로 갈수록 얇게(날)
            keys[3][i] = new Vector3(Mathf.Lerp(range.x, range.y, (sx + 1f) * 0.5f), (range.z + range.w) * 0.5f + sy * (range.w - range.z) * 0.5f * taper, z);
        }
        return keys;
    }

    /// <summary>진행도의 형태를 into에 쓰고(바닥 = floor) 그 범위를 돌려준다. 키 사이는 부드럽게(smoothstep) 잇는다.</summary>
    public static Bounds Evaluate(Vector3[][] keys, float progress, float floor, Vector3[] into)
    {
        float s = Mathf.Clamp01(progress) * (KeyCount - 1);
        int k = Mathf.Min((int)s, KeyCount - 2);
        float t = s - k;
        t = t * t * (3f - 2f * t);
        Vector3[] a = keys[k], c = keys[k + 1];
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = -min;
        for (int i = 0; i < into.Length; i++)
        {
            var v = Vector3.LerpUnclamped(a[i], c[i], t);
            into[i] = v;
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        float dy = floor - min.y;
        for (int i = 0; i < into.Length; i++) into[i].y += dy;
        min.y += dy; max.y += dy;
        var bounds = new Bounds();
        bounds.SetMinMax(min, max);
        return bounds;
    }
}
