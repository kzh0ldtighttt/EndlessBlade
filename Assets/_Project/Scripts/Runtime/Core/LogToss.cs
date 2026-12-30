using UnityEngine;

/// <summary>손을 떠난 장작 하나의 길(순수 로직, 어느 좌표계든 y = 위). 떠나는 속도(Velocity, 낮은 자리로는 수평)로 시작해 중력으로 빨라지며 to에 떨어진다. 걸리는 시간은 낙차와 중력이 정하고 수평 빠르기를 거기에 맞춘다.
/// straight m를 가는 동안은 떠날 때 방향 그대로이고(좁은 구멍을 길이로 지나감), 그 뒤에 놓일 방향으로 돈다.</summary>
public readonly struct LogToss
{
    const float MinSeconds = 0.12f;   // 낙차가 거의 없는 자리(약 7cm 아래)에서 순간 이동처럼 보이지 않게

    public readonly Pose from, to;
    public readonly float seconds;
    /// <summary>떠나는 순간의 속도(m/s). 손이 이 속도로 밀어 내면 이어져 보인다.</summary>
    public readonly Vector3 Velocity;
    readonly float _gravity, _turnFrom;

    /// <param name="axis">놓일 때 길이 방향(앞뒤는 덜 도는 쪽)</param>
    public LogToss(Pose from, Vector3 at, Vector3 axis, float gravity, float straight = 0f)
    {
        var way = at - from.position;
        float flat = new Vector2(way.x, way.z).magnitude;
        float drop = Mathf.Max(0f, -way.y);
        seconds = Mathf.Max(MinSeconds, Mathf.Sqrt(2f * drop / gravity));
        _gravity = drop > 0f ? 2f * drop / (seconds * seconds) : gravity;   // 놓는 곳보다 높은 더미뿐일 때만 살짝 던져 올림(ForgeLogs.Aim이 피함)
        Velocity = way / seconds + Vector3.up * (0.5f * _gravity * seconds);
        _turnFrom = flat > 0f ? Mathf.Min(0.95f, straight / flat) : 0f;
        var forward = from.rotation * Vector3.forward;
        this.from = from;
        to = new Pose(at, Quaternion.FromToRotation(forward, Vector3.Dot(forward, axis) < 0f ? -axis : axis) * from.rotation);
    }

    /// <summary>날아간 비율 k(0~1) 때의 자세.</summary>
    public Pose At(float k)
    {
        float t = k * seconds;
        return new Pose(from.position + Velocity * t + Vector3.down * (0.5f * _gravity * t * t),
            Quaternion.Slerp(from.rotation, to.rotation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_turnFrom, 1f, k))));
    }

    /// <summary>도는 빠르기의 평균(도/초).</summary>
    public float Spin => Quaternion.Angle(from.rotation, to.rotation) / Mathf.Max(0.01f, (1f - _turnFrom) * seconds);

    /// <summary>날아가는 내내 화구 벽·턱에 가장 깊이 파고드는 깊이(m). 0 = 지나감.</summary>
    public float Overlap(in HearthShape shape, float length, float radius)
    {
        float most = 0f;
        for (int i = 0; i <= 16; i++) most = Mathf.Max(most, shape.Overlap(At(i / 16f), length, radius));
        return most;
    }

    /// <summary>멈춘 from에서 gate까지 밀어, 닿는 순간 속도가 velocity가 되는 길의 비율 k(0~1) 자리.</summary>
    public static Vector3 Push(Vector3 from, Vector3 gate, Vector3 velocity, float seconds, float k) =>
        Vector3.LerpUnclamped(from, gate, k * k * (3f - 2f * k)) + velocity * (seconds * k * k * (k - 1f));
}
