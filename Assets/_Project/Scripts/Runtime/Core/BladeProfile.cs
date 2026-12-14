using UnityEngine;

/// <summary>칼날 메쉬의 길이(z) 방향 구간별 폭(x)·두께(y) 범위. 원석의 마지막 형태가 완성 칼날과 같은 윤곽이 되도록 잰다.</summary>
public sealed class BladeProfile
{
    readonly float _zMin, _zMax;
    readonly Vector4[] _bins;   // (xMin, xMax, yMin, yMax)

    /// <summary>가장 낮은 y(바닥면).</summary>
    public float Floor { get; }
    public float CenterZ => (_zMin + _zMax) * 0.5f;

    BladeProfile(float zMin, float zMax, Vector4[] bins, float floor) { _zMin = zMin; _zMax = zMax; _bins = bins; Floor = floor; }

    public static BladeProfile Measure(Vector3[] points, int binCount)
    {
        float zMin = float.MaxValue, zMax = float.MinValue, floor = float.MaxValue;
        foreach (var p in points) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); floor = Mathf.Min(floor, p.y); }
        var bins = new Vector4[binCount];
        var filled = new bool[binCount];
        float len = Mathf.Max(1e-5f, zMax - zMin);
        foreach (var p in points)
        {
            int i = Mathf.Min(binCount - 1, (int)((p.z - zMin) / len * binCount));
            var b = filled[i] ? bins[i] : new Vector4(p.x, p.x, p.y, p.y);
            bins[i] = new Vector4(Mathf.Min(b.x, p.x), Mathf.Max(b.y, p.x), Mathf.Min(b.z, p.y), Mathf.Max(b.w, p.y));
            filled[i] = true;
        }
        for (int i = 0; i < binCount; i++)   // 점이 없는 구간은 가장 가까운 구간 값으로
            if (!filled[i])
                for (int d = 1; d < binCount; d++)
                {
                    if (i - d >= 0 && filled[i - d]) { bins[i] = bins[i - d]; break; }
                    if (i + d < binCount && filled[i + d]) { bins[i] = bins[i + d]; break; }
                }
        return new BladeProfile(zMin, zMax, bins, floor);
    }

    /// <summary>길이 비율 u(0 = 뿌리, 1 = 끝)에서의 폭·두께 범위와 z.</summary>
    public void Sample(float u, out Vector4 range, out float z)
    {
        z = Mathf.Lerp(_zMin, _zMax, u);
        float f = Mathf.Clamp(u * _bins.Length - 0.5f, 0f, _bins.Length - 1);   // 구간 가운데 사이를 선형 보간
        int i = Mathf.Min((int)f, _bins.Length - 2);
        range = i < 0 ? _bins[0] : Vector4.Lerp(_bins[i], _bins[i + 1], f - i);
    }
}
