using UnityEngine;

/// <summary>숫돌 메시를 회전축 방향으로만 넓히는 계산(씬과 무관한 순수 로직, 메시 로컬 좌표).
/// 크랭크 쪽 면(hi)은 그대로 두고 반대쪽 면(lo)만 grow만큼 밀어낸다: 양쪽 면에서 cap 두께(면의 굴곡)는 모양 그대로 두고(반대쪽은 grow만큼 옮김)
/// 가운데 둘레 구간 [lo + cap, hi - cap]만 grow만큼 고르게 늘린다(크게 넓혀도 면이 가시처럼 늘지 않음). lo 바깥(반대쪽 면 밖으로 나온 허브)과 반대쪽 절반의 허브(축에서 hubRadius 안)는 면과 함께 옮긴다. hi 바깥(크랭크 쪽 축봉)은 그대로라 축 연결이 유지된다.
/// 법선은 역방향 비율, 접선은 같은 비율로 바꾼다.</summary>
public static class WheelStretch
{
    /// <summary>축 위 점 origin 기준 돌 부분(축에서 가장 먼 점의 stoneFraction 이상)의 축 방향 양 끝과 가장 먼 거리(reach).</summary>
    public static void Measure(Vector3[] vertices, Vector3 origin, Vector3 axis, out float lo, out float hi, out float reach, float stoneFraction = 0.5f)
    {
        float far = 0f;
        foreach (var v in vertices) far = Mathf.Max(far, Vector3.ProjectOnPlane(v - origin, axis).sqrMagnitude);
        reach = Mathf.Sqrt(far);
        lo = float.MaxValue; hi = float.MinValue;
        float limit = far * stoneFraction * stoneFraction;
        foreach (var v in vertices)
        {
            if (Vector3.ProjectOnPlane(v - origin, axis).sqrMagnitude < limit) continue;
            float a = Vector3.Dot(v - origin, axis);
            lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a);
        }
        if (hi < lo) lo = hi = 0f;
    }

    /// <summary>src를 반대쪽으로 grow만큼 넓힌 모양을 dst에 쓴다(grow = 0이면 그대로).</summary>
    public static void Apply(Vector3[] src, Vector3[] srcNormals, Vector4[] srcTangents, Vector3 axis, Vector3 origin, float lo, float hi, float grow, float hubRadius, float cap,
        Vector3[] dst, Vector3[] dstNormals, Vector4[] dstTangents)
    {
        cap = Mathf.Clamp(cap, 0f, (hi - lo) * 0.4f);
        float from = lo + cap, to = hi - cap, k = (to - from + grow) / Mathf.Max(1e-6f, to - from), mid = (lo + hi) * 0.5f, hub = hubRadius * hubRadius;
        for (int i = 0; i < src.Length; i++)
        {
            var p = src[i] - origin;
            float a = Vector3.Dot(p, axis);
            bool shifted = a < from || (a < mid && (p - axis * a).sqrMagnitude < hub);
            bool stretched = !shifted && a <= to;
            float na = shifted ? a - grow : stretched ? from - grow + (a - from) * k : a;
            dst[i] = src[i] + axis * (na - a);
            if (srcNormals != null && i < srcNormals.Length) dstNormals[i] = stretched ? Scale(srcNormals[i], axis, 1f / k).normalized : srcNormals[i];
            if (srcTangents != null && i < srcTangents.Length)
            {
                var t = srcTangents[i];
                var d = new Vector3(t.x, t.y, t.z);
                if (stretched) d = Scale(d, axis, k).normalized;
                dstTangents[i] = new Vector4(d.x, d.y, d.z, t.w);
            }
        }
    }

    static Vector3 Scale(Vector3 v, Vector3 axis, float k) => v + axis * (Vector3.Dot(v, axis) * (k - 1f));
}
