using UnityEngine;

/// <summary>떨어진 물건이 닿은 뒤의 반동: 닿은 자리에서 회전은 그대로 두고 위로만 작게 두 번 튀다 가라앉는다.</summary>
public static class LandingSettle
{
    /// <param name="hop">튀는 높이 기준(m)</param>
    /// <param name="k">닿은 순간 0 → 정착 1</param>
    /// <returns>정착 자리에서 떠 있는 높이(m)</returns>
    public static float Lift(float hop, float k) => k >= 1f ? 0f : hop * (1f - k) * (1f - k) * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * k));
}
