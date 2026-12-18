using UnityEngine;

/// <summary>조수 구경 자리 계산(씬과 무관한 순수 로직, 위에서 본 xz 평면: Vector2.x = 월드 x, Vector2.y = 월드 z).
/// 작업대는 플레이어 → 작업대 중심 방향으로 중심을 지나 반대편, 화로는 플레이어 좌우 옆. 자리가 막히면 기준 방향을 조금씩 돌려 다시 찾는다.</summary>
public static class WatchSpot
{
    /// <summary>i번째 시도의 회전 각도(도): 0, +step, -step, +2step, -2step …</summary>
    public static float Angle(int i, float step) => (i + 1) / 2 * step * (i % 2 == 1 ? 1f : -1f);

    /// <summary>플레이어에서 작업대 중심을 지나 반대편으로 가는 방향(단위)을 degrees만큼 돌린 것.</summary>
    public static Vector2 Across(Vector2 player, Vector2 center, float degrees) => Rotate((center - player).normalized, degrees);

    /// <summary>플레이어 옆 자리: 플레이어 → 불 방향의 오른쪽(side +1)·왼쪽(-1)으로 distance만큼, degrees만큼 앞뒤로 돌림.</summary>
    public static Vector2 Beside(Vector2 player, Vector2 fire, int side, float distance, float degrees)
    {
        var forward = (fire - player).normalized;
        var right = new Vector2(forward.y, -forward.x);   // +z를 보면 오른쪽 = +x
        return player + Rotate(right * side, degrees) * distance;
    }

    /// <summary>spot이 플레이어와 작업물 사이 선분에서 clearance 안이라 작업을 가로막는지.</summary>
    public static bool Blocks(Vector2 spot, Vector2 player, Vector2 work, float clearance)
    {
        var segment = work - player;
        float t = segment.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(spot - player, segment) / segment.sqrMagnitude) : 0f;
        return (player + segment * t - spot).sqrMagnitude < clearance * clearance;
    }

    public static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
