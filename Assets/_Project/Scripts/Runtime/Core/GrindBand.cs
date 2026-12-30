using UnityEngine;

/// <summary>숫돌 접촉 띠 계산(씬과 무관한 순수 로직): 숫돌 연마면 폭 측정, 칼날 길이(밑동 0 ~ 칼끝 1) 안으로 자른 접촉 띠, 기준 폭 대비 연마율 배율.</summary>
public static class GrindBand
{
    /// <summary>숫돌 돌 부분의 회전축 방향 폭(m). points = 축 위 한 점 기준 월드 오프셋, axle = 회전축(단위).
    /// 축에서 가장 먼 점의 stoneFraction 이상 떨어진 점만 돌로 본다(축봉·허브 제외).</summary>
    public static float WheelWidth(Vector3[] points, Vector3 axle, float stoneFraction = 0.5f) =>
        WheelSpan(points, axle, out float min, out float max, stoneFraction) ? max - min : 0f;

    /// <summary>숫돌 돌 부분의 회전축 방향 양 끝(m, points 기준점에서 axle 방향 거리). 돌이 없으면 false.</summary>
    public static bool WheelSpan(Vector3[] points, Vector3 axle, out float min, out float max, float stoneFraction = 0.5f)
    {
        float reach = 0f;
        foreach (var p in points) reach = Mathf.Max(reach, Vector3.ProjectOnPlane(p, axle).sqrMagnitude);
        min = float.MaxValue; max = float.MinValue;
        float limit = reach * stoneFraction * stoneFraction;
        foreach (var p in points)
        {
            if (Vector3.ProjectOnPlane(p, axle).sqrMagnitude < limit) continue;
            float a = Vector3.Dot(p, axle);
            min = Mathf.Min(min, a); max = Mathf.Max(max, a);
        }
        return max > min;
    }

    /// <summary>가운데 u, 폭 width(m)인 띠를 칼날 길이 length(m)의 날 몸체(슴베 경계 tang ~ 칼끝) 안으로 자른 [from, to](0~1)와 실제로 겹친 폭(m).</summary>
    public static float Contact(float u, float width, float length, out float from, out float to, float tang = 0f)
    {
        float half = width * 0.5f / length;
        from = Mathf.Max(tang, u - half);
        to = Mathf.Min(1f, u + half);
        return Mathf.Max(0f, to - from) * length;
    }

    /// <summary>길이 칸 bin의 가운데가 슴베에 있음: 연마율에서 빼고 아이콘엔 처음부터 완료로 보인다(두 곳이 같은 판정).</summary>
    public static bool InTang(int bin, int bins, float tang) => (bin + 0.5f) / bins < tang;

    /// <summary>이번 프레임 전체 연마율 증가량: ratePerSecond × 회전 속도 비율 × dt × (겹친 폭 / 기준 폭).</summary>
    public static float Amount(float ratePerSecond, float speedRatio, float dt, float overlap, float referenceWidth) =>
        ratePerSecond * speedRatio * dt * overlap / Mathf.Max(1e-4f, referenceWidth);
}
