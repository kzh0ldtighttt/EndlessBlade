using UnityEngine;

/// <summary>떨어진 물건이 바닥에 닿은 뒤의 반동: 작게 두 번 튀며 긴 축의 양 끝이 번갈아 들썩이다 정착 자세로 가라앉는다. 바닥 아래로는 내려가지 않는다.</summary>
public static class LandingSettle
{
    /// <param name="rest">정착 자세</param>
    /// <param name="body">물건 상자(물건 기준 m)</param>
    /// <param name="hop">튀는 높이 기준(m)</param>
    /// <param name="tilt">들썩이는 각도 기준(도)</param>
    /// <param name="k">닿은 순간 0 → 정착 1</param>
    public static Pose At(Pose rest, Bounds body, float hop, float tilt, float k)
    {
        if (k >= 1f) return rest;
        float fade = (1f - k) * (1f - k);
        var axis = body.size.x > body.size.z ? Vector3.forward : Vector3.right;   // 긴 축의 양 끝이 오르내리게
        var rotation = rest.rotation * Quaternion.AngleAxis(tilt * fade * Mathf.Sin(3f * Mathf.PI * k), axis);
        float lift = Mathf.Max(0f, Depth(rotation, body.extents) - Depth(rest.rotation, body.extents)) + hop * fade * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * k));
        return new Pose(rest.position + rest.rotation * body.center + Vector3.up * lift - rotation * body.center, rotation);
    }

    /// <summary>상자 가운데에서 가장 낮은 모서리까지의 깊이.</summary>
    static float Depth(Quaternion r, Vector3 e) =>
        Mathf.Abs((r * Vector3.right).y) * e.x + Mathf.Abs((r * Vector3.up).y) * e.y + Mathf.Abs((r * Vector3.forward).y) * e.z;
}
