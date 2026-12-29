using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>손에서 던진 물건이 바닥에 닿을 때까지 날아가는 길(순수 로직). 던지는 순간 끝까지 계산해 두고 시간에 맞춰 꺼내 쓴다.
/// 중력으로 떨어지다 옆면에 부딪히면 조금 튕겨 그대로 떨어지고, 윗면에 얹히거나 처음부터 겹쳐 있으면 던진 사람 쪽으로 미끄러져 내려온다.</summary>
public sealed class TossFlight
{
    public const float Step = 1f / 90f;
    const float MaxSeconds = 2.5f, Bounce = 0.25f, SlideSpeed = 1.5f;

    readonly List<Vector3> _path = new List<Vector3>();   // Step마다 물건 가운데
    readonly Quaternion _from, _to;
    readonly float _turn;   // 눕는 데 걸리는 시간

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
    public static float FallSeconds(float height, float up, float gravity) => (up + Mathf.Sqrt(up * up + 2f * gravity * Mathf.Max(0f, height))) / gravity;

    /// <param name="center">물건 가운데(월드)</param>
    /// <param name="to">바닥에 누운 회전</param>
    /// <param name="restY">바닥에 누웠을 때 가운데 높이</param>
    /// <param name="home">던진 사람의 발</param>
    /// <param name="blocked">물건 가운데·회전이 벽이나 설비와 겹침</param>
    /// <returns>바닥에 닿지 못하면 null</returns>
    public static TossFlight Throw(Vector3 center, Quaternion from, Quaternion to, Vector3 velocity, float gravity, float restY, Vector3 home, Func<Vector3, Quaternion, bool> blocked)
    {
        var flight = new TossFlight(from, to, Mathf.Max(Step, FallSeconds(center.y - restY, velocity.y, gravity)));
        flight._path.Add(center);
        var p = center;
        var v = velocity;
        for (int i = 1; i * Step <= MaxSeconds; i++)
        {
            var rotation = flight.Rotation(i * Step);
            v.y -= gravity * Step;
            var next = p + v * Step;
            if (blocked(next, rotation))
            {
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
