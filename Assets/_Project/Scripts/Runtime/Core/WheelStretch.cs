using UnityEngine;

/// <summary>숫돌 메시를 회전축 방향으로만 늘리는 계산(씬과 무관한 순수 로직, 메시 로컬 좌표).
/// 돌 두께 구간(축 위 점 origin에서 축 방향 center ± half) 안의 점만 가운데 기준 factor배로 늘리고, 구간 밖(돌 밖으로 나온 축봉·허브)은 그대로 둔다.
/// 돌 안쪽 축봉 점도 같이 늘지만 늘어난 돌 면 안쪽이라 보이지 않는다. 법선은 역방향 비율, 접선은 같은 비율로 바꾼다.</summary>
public static class WheelStretch
{
    /// <summary>축 위 한 점(origin = 꼭짓점 평균, 원판·축봉이 축 대칭이라 축 위)과 돌 부분(축에서 가장 먼 점의 stoneFraction 이상)의 축 방향 가운데·반폭.</summary>
    public static void Measure(Vector3[] vertices, Vector3 axis, out Vector3 origin, out float center, out float half, float stoneFraction = 0.5f)
    {
        origin = Vector3.zero;
        foreach (var v in vertices) origin += v;
        origin /= Mathf.Max(1, vertices.Length);
        float reach = 0f;
        foreach (var v in vertices) reach = Mathf.Max(reach, Vector3.ProjectOnPlane(v - origin, axis).sqrMagnitude);
        float min = float.MaxValue, max = float.MinValue, limit = reach * stoneFraction * stoneFraction;
        foreach (var v in vertices)
        {
            if (Vector3.ProjectOnPlane(v - origin, axis).sqrMagnitude < limit) continue;
            float a = Vector3.Dot(v - origin, axis);
            min = Mathf.Min(min, a); max = Mathf.Max(max, a);
        }
        center = (min + max) * 0.5f;
        half = Mathf.Max(0f, (max - min) * 0.5f);
    }

    /// <summary>src를 factor배(돌 구간만) 늘려 dst에 쓴다. radial = 축에 수직 방향 배율(미리보기를 실제 숫돌보다 살짝 키울 때, 1 = 그대로).</summary>
    public static void Apply(Vector3[] src, Vector3[] srcNormals, Vector4[] srcTangents, Vector3 axis, Vector3 origin, float center, float half, float factor, float radial,
        Vector3[] dst, Vector3[] dstNormals, Vector4[] dstTangents)
    {
        float edge = half + 1e-5f;
        for (int i = 0; i < src.Length; i++)
        {
            var p = src[i] - origin;
            float a = Vector3.Dot(p, axis);
            bool stone = Mathf.Abs(a - center) <= edge;
            dst[i] = origin + (p - axis * a) * radial + axis * (stone ? center + (a - center) * factor : a);
            if (srcNormals != null && i < srcNormals.Length) dstNormals[i] = stone ? Scale(srcNormals[i], axis, 1f / factor).normalized : srcNormals[i];
            if (srcTangents != null && i < srcTangents.Length)
            {
                var t = srcTangents[i];
                var d = new Vector3(t.x, t.y, t.z);
                if (stone) d = Scale(d, axis, factor).normalized;
                dstTangents[i] = new Vector4(d.x, d.y, d.z, t.w);
            }
        }
    }

    static Vector3 Scale(Vector3 v, Vector3 axis, float k) => v + axis * (Vector3.Dot(v, axis) * (k - 1f));
}
