using UnityEngine;

/// <summary>플레이어·조수 몸끼리 통과하지 않게 하는 이동 판정(순수 로직, 바닥 평면 x·z). 두 몸 중심 사이가 distance보다 가까워지는 이동 구간은 막는다.
/// 이미 겹친 상태에서 멀어지거나 옆으로 비켜 가는 이동은 허용해 끼어 멈추지 않는다. 서로 밀어내지는 않는다.</summary>
public static class BodyBlock
{
    /// <summary>from → to 이동 구간이 다른 몸(other)과 distance 안으로 들어가며 가까워지면 true.</summary>
    public static bool Blocks(Vector2 from, Vector2 to, Vector2 other, float distance)
    {
        var step = to - from;
        float t = step.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector2.Dot(other - from, step) / step.sqrMagnitude) : 0f;
        if ((from + step * t - other).sqrMagnitude >= distance * distance) return false;
        return (to - other).sqrMagnitude < (from - other).sqrMagnitude;
    }

    /// <summary>막힌 이동 대신 다른 몸 둘레를 따라 비켜 가는 위치(가까워지는 성분을 뺀 접선 이동). 그것도 막히면 from.</summary>
    public static Vector2 Slide(Vector2 from, Vector2 to, Vector2 other, float distance)
    {
        var away = from - other;
        if (away.sqrMagnitude < 1e-12f) return from;
        away.Normalize();
        var step = to - from;
        var next = from + step - away * Vector2.Dot(step, away);
        return Blocks(from, next, other, distance) ? from : next;
    }

    /// <summary>world 점의 바닥 평면 좌표.</summary>
    public static Vector2 Flat(Vector3 world) => new Vector2(world.x, world.z);
}
