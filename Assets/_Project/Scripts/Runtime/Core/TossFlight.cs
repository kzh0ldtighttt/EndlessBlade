using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>손에서 던진 물건이 바닥에 닿을 때까지 날아가는 길(순수 로직). 던지는 순간 끝까지 계산해 두고 시간에 맞춰 꺼내 쓴다.
/// 중력으로 떨어지다 옆면에 부딪히면 조금 튕겨 그대로 떨어지고, 받칠 수 있는 윗면(top)에 닿으면 그 높이에서 끝난다. 받칠 수 없는 윗면에 얹히거나 처음부터 겹쳐 있으면 던진 사람 쪽으로 미끄러져 내려온다.
/// 어느 길도 놓은 높이 위로 솟지 않는다.</summary>
public sealed class TossFlight
{
    public const float Step = 1f / 90f;
    const float MaxSeconds = 2.5f, Bounce = 0.25f, SlideSpeed = 1.5f;
    const float Dip = 0.25f;          // 놓는 순간의 가장 느린 아래쪽 속도(m/s): 위를 보고 던져도 손에서부터 내려감
    const float Unhurried = 1.8f;     // Down의 시간을 재는 세로 속도(m/s): 낙차가 작아도 순간 이동처럼 빠르지 않게
    const float EarlyTurn = 0.7f;     // Down에서 눕기를 마치는 때(비율): 긴 물건의 끝이 윗면에 먼저 박히지 않게

    readonly List<Vector3> _path = new List<Vector3>();   // Step마다 물건 가운데
    readonly Quaternion _from, _to;
    float _turn;   // 눕는 데 걸리는 시간

    TossFlight(Quaternion from, Quaternion to, float turn)
    {
        _from = from;
        _to = to;
        _turn = turn;
    }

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
    /// <param name="to">바닥에 누운 회전</param>
    /// <param name="restY">바닥에 누웠을 때 가운데 높이</param>
    /// <param name="home">던진 사람의 발</param>
    /// <param name="blocked">물건 가운데·회전이 벽이나 설비와 겹침</param>
    /// <param name="top">(앞 자리, 다음 자리)로 내려오다 닿는 상판에 누웠을 때의 가운데 높이. 없으면 NaN</param>
    /// <returns>바닥이나 상판에 닿지 못하면 null</returns>
    public static TossFlight Throw(Vector3 center, Quaternion from, Quaternion to, Vector3 velocity, float gravity, float restY, Vector3 home, Func<Vector3, Quaternion, bool> blocked, Func<Vector3, Vector3, float> top = null)
    {
        float near = Near(velocity);
        velocity = Level(velocity, center.y - restY, gravity);
        float fall = Mathf.Max(Step, FallSeconds(center.y - restY, velocity.y, gravity));
        var flight = new TossFlight(from, to, fall);
        flight._path.Add(center);
        var p = center;
        var v = velocity;
        for (int i = 1; i * Step <= MaxSeconds; i++)
        {
            var rotation = flight.Rotation(i * Step);
            v.y -= gravity * Step;
            float push = Mathf.Lerp(1f, Mathf.Max(0f, 2f - 2f * (i - 0.5f) * Step / fall), near);
            var next = p + new Vector3(v.x * push, v.y, v.z * push) * Step;
            float onTop = top == null ? float.NaN : top(p, next);
            if (!float.IsNaN(onTop))
            {
                next.y = onTop;
                flight._path.Add(next);
                flight._turn = flight.Seconds;
                return flight;
            }
            if (blocked(next, rotation))
            {
                near = 0f;   // 부딪힌 뒤엔 튕기거나 미끄러지는 속도 그대로
                var down = new Vector3(p.x, next.y, p.z);
                if (!blocked(down, rotation))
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

    /// <summary>from에서 짧게 앞으로 나아가며 떨어져 to에 거의 수직으로 닿는 길(윗면에 내려놓기, 작업대에서 집어 옆 바닥으로 떨구기). to는 from보다 높지 않아야 한다.</summary>
    public static TossFlight Down(Vector3 from, Quaternion fromRotation, Vector3 to, Quaternion toRotation, float gravity)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(FallSeconds(from.y - to.y, Unhurried, gravity) / Step));
        var flight = new TossFlight(fromRotation, toRotation, n * Step * EarlyTurn);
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
    public bool Hits(Func<Vector3, Quaternion, bool> blocked)
    {
        for (int i = 0; i < _path.Count; i++) if (blocked(_path[i], Rotation(i * Step))) return true;
        return false;
    }

    /// <summary>t초의 물건 가운데와 회전.</summary>
    public Pose At(float t)
    {
        float k = Mathf.Clamp(t / Step, 0f, _path.Count - 1);
        int i = Mathf.Min((int)k, _path.Count - 1), n = Mathf.Min(i + 1, _path.Count - 1);
        return new Pose(Vector3.Lerp(_path[i], _path[n], k - i), Rotation(t));
    }

    /// <summary>끝이 offset만큼 옮겨지고 to로 눕도록 휘어진 길.</summary>
    public TossFlight Bent(Vector3 offset, Quaternion to)
    {
        var bent = new TossFlight(_from, to, _turn);
        for (int i = 0; i < _path.Count; i++) bent._path.Add(_path[i] + offset * (i / Mathf.Max(1f, _path.Count - 1f)));
        return bent;
    }

    /// <summary>휘면서 원래 길에는 없던 장애물과 새로 겹치지 않음.</summary>
    public bool ClearerThan(TossFlight original, Func<Vector3, Quaternion, bool> blocked)
    {
        for (int i = 1; i < _path.Count; i++)
            if (blocked(_path[i], Rotation(i * Step)) && !blocked(original._path[i], original.Rotation(i * Step))) return false;
        return true;
    }

    Quaternion Rotation(float t) => Quaternion.Slerp(_from, _to, t / _turn);
}
