using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>손에서 던진 물건이 바닥에 닿을 때까지 날아가는 길(순수 로직). 던지는 순간 끝까지 계산해 두고 시간에 맞춰 꺼내 쓴다.
/// 손을 떠난 순간의 회전을 끝까지 유지한다. 중력으로 떨어지다 옆면에 부딪히면 조금 튕겨 그대로 떨어지고, 받칠 수 있는 윗면(top)에 닿으면 그 높이에서 끝난다. 받칠 수 없는 윗면에 얹히거나 처음부터 겹쳐 있으면 던진 사람 쪽으로 미끄러져 내려온다.
/// 어느 길도 놓은 높이 위로 솟지 않는다.</summary>
public sealed class TossFlight
{
    public const float Step = 1f / 90f;
    const float MaxSeconds = 2.5f, Bounce = 0.25f, SlideSpeed = 1.5f;
    const float Dip = 0.25f;          // 놓는 순간의 가장 느린 아래쪽 속도(m/s): 위를 보고 던져도 손에서부터 내려감
    const float Unhurried = 1.8f;     // Down의 시간을 재는 세로 속도(m/s): 낙차가 작아도 순간 이동처럼 빠르지 않게

    readonly List<Vector3> _path = new List<Vector3>();   // Step마다 물건 가운데
    readonly Quaternion _rotation;
    int _freed;   // 마지막으로 부딪힌 자리(없으면 0): 휠 때 여기까지는 그대로 둠

    TossFlight(Quaternion rotation) => _rotation = rotation;

    public float Seconds => (_path.Count - 1) * Step;
    /// <summary>바닥에 닿은 순간의 물건 가운데.</summary>
    public Vector3 End => _path[_path.Count - 1];

    /// <summary>세로 속도 up으로 던진 것이 height만큼 떨어지는 시간(초).</summary>
    public static float FallSeconds(float height, float up, float gravity) => (up + Mathf.Sqrt(Mathf.Max(0f, up * up + 2f * gravity * height))) / gravity;

    /// <summary>위로 솟지 않게 고친 던지는 속도. height 아래 평지에 닿는 거리는 velocity로 던진 것과 같다.</summary>
    public static Vector3 Level(Vector3 velocity, float height, float gravity)
    {
        if (velocity.y <= -Dip) return velocity;
        float reach = FallSeconds(height, velocity.y, gravity) / Mathf.Max(Step, FallSeconds(height, -Dip, gravity));
        return new Vector3(velocity.x * reach, -Dip, velocity.z * reach);
    }

    /// <summary>아래를 보고 놓을수록(30도부터 완전히) 앞으로 나가는 힘이 빨리 죽어 거의 수직으로 떨어진다. 닿는 거리는 같다.</summary>
    static float Near(Vector3 velocity) => Mathf.InverseLerp(0f, 0.5f, -velocity.normalized.y);

    /// <param name="center">물건 가운데(월드)</param>
    /// <param name="restY">그 회전으로 바닥에 닿았을 때 가운데 높이</param>
    /// <param name="home">던진 사람의 발</param>
    /// <param name="blocked">물건 가운데가 여기면 벽이나 설비와 겹침</param>
    /// <param name="top">(앞 자리, 다음 자리)로 내려오다 닿는 상판이 받쳐 줄 때의 가운데 높이. 없으면 NaN</param>
    /// <returns>바닥이나 상판에 닿지 못하면 null</returns>
    public static TossFlight Throw(Vector3 center, Quaternion rotation, Vector3 velocity, float gravity, float restY, Vector3 home, Func<Vector3, bool> blocked, Func<Vector3, Vector3, float> top = null)
    {
        float near = Near(velocity);
        velocity = Level(velocity, center.y - restY, gravity);
        float fall = Mathf.Max(Step, FallSeconds(center.y - restY, velocity.y, gravity));
        var flight = new TossFlight(rotation);
        flight._path.Add(center);
        var p = center;
        var v = velocity;
        for (int i = 1; i * Step <= MaxSeconds; i++)
        {
            v.y -= gravity * Step;
            float push = Mathf.Lerp(1f, Mathf.Max(0f, 2f - 2f * (i - 0.5f) * Step / fall), near);
            var next = p + new Vector3(v.x * push, v.y, v.z * push) * Step;
            float onTop = top == null ? float.NaN : top(p, next);
            if (!float.IsNaN(onTop))
            {
                flight._path.Add(Crossing(p, next, onTop));
                return flight;
            }
            if (blocked(next))
            {
                flight._freed = i;
                near = 0f;   // 부딪힌 뒤엔 튕기거나 미끄러지는 속도 그대로
                var down = new Vector3(p.x, next.y, p.z);
                if (!blocked(down))
                {
                    v = new Vector3(-v.x * Bounce, v.y, -v.z * Bounce);
                    next = down;
                }
                else
                {
                    var back = new Vector3(home.x - p.x, 0f, home.z - p.z);
                    if (back.sqrMagnitude < 1e-3f) return null;
                    v = back.normalized * SlideSpeed;
                    next = p + v * Step;
                }
            }
            if (next.y <= restY) next.y = restY;
            flight._path.Add(next);
            if (next.y <= restY) return flight;
            p = next;
        }
        return null;
    }

    /// <summary>from에서 to로 내려가다 높이 y를 지나는 점.</summary>
    public static Vector3 Crossing(Vector3 from, Vector3 to, float y)
    {
        var p = Vector3.Lerp(from, to, Mathf.InverseLerp(from.y, to.y, y));
        p.y = y;
        return p;
    }

    /// <summary>from에서 짧게 앞으로 나아가며 떨어져 to에 거의 수직으로 닿는 길(작업대에서 집어 옆 바닥으로 떨구기). to는 from보다 높지 않아야 한다.</summary>
    public static TossFlight Down(Vector3 from, Vector3 to, Quaternion rotation, float gravity)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(FallSeconds(from.y - to.y, Unhurried, gravity) / Step));
        var flight = new TossFlight(rotation);
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            var p = Vector3.Lerp(from, to, k * (2f - k));
            p.y = Mathf.Lerp(from.y, to.y, k * k);
            flight._path.Add(p);
        }
        flight._path.Add(to);
        return flight;
    }

    /// <summary>가는 길이 blocked와 겹침.</summary>
    public bool Hits(Func<Vector3, bool> blocked)
    {
        for (int i = 0; i < _path.Count; i++) if (blocked(_path[i])) return true;
        return false;
    }

    /// <summary>t초의 물건 가운데와 회전.</summary>
    public Pose At(float t)
    {
        float k = Mathf.Clamp(t / Step, 0f, _path.Count - 1);
        int i = Mathf.Min((int)k, _path.Count - 1), n = Mathf.Min(i + 1, _path.Count - 1);
        return new Pose(Vector3.Lerp(_path[i], _path[n], k - i), _rotation);
    }

    /// <summary>끝이 offset만큼 옮겨지도록 휘어진 길. 부딪힌 적이 있으면 거기서 벗어난 뒤부터 휜다.</summary>
    public TossFlight Bent(Vector3 offset)
    {
        var bent = new TossFlight(_rotation);
        for (int i = 0; i < _path.Count; i++) bent._path.Add(_path[i] + offset * Mathf.Clamp01((i - _freed) / Mathf.Max(1f, _path.Count - 1f - _freed)));
        return bent;
    }

    /// <summary>휘면서 원래 길에는 없던 장애물과 새로 겹치지 않음.</summary>
    public bool ClearerThan(TossFlight original, Func<Vector3, bool> blocked)
    {
        for (int i = 1; i < _path.Count; i++)
            if (blocked(_path[i]) && !blocked(original._path[i])) return false;
        return true;
    }
}
