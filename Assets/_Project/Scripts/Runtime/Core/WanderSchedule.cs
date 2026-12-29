using UnityEngine;

/// <summary>걷기·대기 시간을 각각 무작위로 정해 번갈아 돌리고, 플레이어가 가까우면 대기로 붙잡는다(순수 로직).
/// 가까워짐(near 안)과 멀어짐(far 밖)의 거리를 달리해 경계에서 상태가 떨리지 않게 한다. 멀어지면 걷기부터 다시.</summary>
public class WanderSchedule
{
    readonly Vector2 _walkSeconds, _idleSeconds;
    readonly float _near, _far;
    readonly System.Random _rng;
    float _left;

    public bool Walking { get; private set; }
    public bool PlayerNear { get; private set; }

    public WanderSchedule(Vector2 walkSeconds, Vector2 idleSeconds, float near, float far, System.Random rng)
    {
        _walkSeconds = walkSeconds;
        _idleSeconds = idleSeconds;
        _near = near;
        _far = Mathf.Max(near, far);
        _rng = rng;
        Begin(false);
    }

    /// <summary>매 프레임. playerDistance = 플레이어까지 수평 거리(m).</summary>
    public void Tick(float dt, float playerDistance)
    {
        if (PlayerNear)
        {
            if (playerDistance <= _far) return;
            PlayerNear = false;
            Begin(true);
            return;
        }
        if (playerDistance < _near)
        {
            PlayerNear = true;
            Walking = false;
            return;
        }
        if ((_left -= dt) <= 0f) Begin(!Walking);
    }

    /// <summary>갈 곳이 없거나 도착했을 때 대기로 넘김.</summary>
    public void Rest() => Begin(false);

    /// <summary>쉬는 시간을 기다리지 않고 걷기 시작.</summary>
    public void Walk() => Begin(true);

    void Begin(bool walk)
    {
        Walking = walk;
        var range = walk ? _walkSeconds : _idleSeconds;
        _left = Mathf.Lerp(range.x, range.y, (float)_rng.NextDouble());
    }
}
