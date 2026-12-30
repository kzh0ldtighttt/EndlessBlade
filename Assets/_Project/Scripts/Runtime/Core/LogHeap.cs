using System.Collections.Generic;
using UnityEngine;

/// <summary>화구 바닥에 아무렇게나 던져 쌓은 장작 더미(순수 로직, 화구 기준 m, y = 위). 장작마다 바닥과 먼저 놓인 장작에 걸쳐지는 높이·기울기를 셈하므로 뜨거나 서로 파고들지 않고,
/// 아래 것이 빠지면 나머지는 놓인 자리·방향 그대로(받침이 없어진 쪽으로 구르기만) 내려앉는다.</summary>
public sealed class LogHeap
{
    /// <summary>놓인 장작 하나: 가운데, 수평 방향(라디안, 0 = +z), 길이 방향 기울기(높이/수평 거리).</summary>
    public struct Lying
    {
        public Vector3 at;
        public float yaw, slope;
        /// <summary>길이 방향(단위 벡터).</summary>
        public Vector3 Axis => new Vector3(Mathf.Sin(yaw), slope, Mathf.Cos(yaw)).normalized;
    }

    const int Samples = 13, Middle = Samples / 2, MaxRolls = 40;
    const float RollStep = 0.006f, Tiny = 1e-4f;

    readonly Rect _bed;
    readonly float _floor, _length, _radius;
    readonly List<Lying> _logs = new List<Lying>();   // 놓인 순서(뒤의 것이 앞의 것 위에 얹힘)
    readonly List<float> _thick = new List<float>();  // _logs와 같은 순서: 남은 두께(1 = 새 장작). 타서 낮아져도 아랫면은 그대로
    readonly float[] _along = new float[Samples], _under = new float[Samples];

    /// <param name="bed">장작이 벗어나지 않을 바닥 범위(x, z)</param>
    /// <param name="floor">바닥 높이</param>
    public LogHeap(Rect bed, float floor, float length, float radius)
    {
        _bed = bed;
        _floor = floor;
        _length = length;
        _radius = radius;
        for (int i = 0; i < Samples; i++) _along[i] = ((float)i / Middle - 1f) * (length * 0.5f - radius * 0.3f);
    }

    public int Count => _logs.Count;
    public Lying this[int i] => _logs[i];

    /// <summary>던진 장작이 멎을 자리. 무작위로 tries번 골라 가장 낮게 놓이는 것(더미가 높이 솟지 않게). 더미에 넣지는 않는다. within = 가운데가 있을 범위(x, z, 비우면 바닥 전체).</summary>
    public Lying Throw(System.Random rng, int tries, Rect? within = null)
    {
        var best = default(Lying);
        float lowest = float.MaxValue;
        for (int i = 0; i < Mathf.Max(1, tries); i++)
        {
            float yaw = (float)rng.NextDouble() * Mathf.PI;
            var room = Room(yaw);
            if (within is Rect w) room = Rect.MinMaxRect(Mathf.Clamp(w.xMin, room.xMin, room.xMax), Mathf.Clamp(w.yMin, room.yMin, room.yMax), Mathf.Clamp(w.xMax, room.xMin, room.xMax), Mathf.Clamp(w.yMax, room.yMin, room.yMax));
            var log = Settle(new Vector2(Mathf.Lerp(room.xMin, room.xMax, (float)rng.NextDouble()), Mathf.Lerp(room.yMin, room.yMax, (float)rng.NextDouble())), yaw, _logs.Count);
            float top = log.at.y + Mathf.Abs(log.slope) * _length * 0.5f;
            if (top >= lowest - Tiny) continue;
            lowest = top;
            best = log;
        }
        return best;
    }

    /// <summary>장작을 더미 맨 뒤에 넣는다. 날아오는 사이 더미가 바뀌었을 수 있어 높이는 다시 셈한다.</summary>
    public void Add(Lying log)
    {
        _logs.Add(Settle(new Vector2(log.at.x, log.at.z), log.yaw, _logs.Count));
        _thick.Add(1f);
    }

    /// <summary>i번째 장작이 타서 두께가 thick(0~1)만 남음: 그 위에 얹힌 것이 내려앉는다.</summary>
    public void Thin(int i, float thick)
    {
        if (_thick[i] == thick) return;
        _thick[i] = thick;
        Resettle(i + 1);
    }

    /// <summary>가장 먼저 놓인 것을 빼고 나머지를 내려앉힌다.</summary>
    public void RemoveOldest()
    {
        _logs.RemoveAt(0);
        _thick.RemoveAt(0);
        Resettle(0);
    }

    void Resettle(int from)
    {
        for (int i = from; i < _logs.Count; i++) _logs[i] = Settle(new Vector2(_logs[i].at.x, _logs[i].at.z), _logs[i].yaw, i);
    }

    /// <summary>yaw 방향 장작의 가운데가 있을 수 있는 범위(양 끝까지 바닥 안).</summary>
    Rect Room(float yaw)
    {
        float s = Mathf.Abs(Mathf.Sin(yaw)), c = Mathf.Abs(Mathf.Cos(yaw));
        float x = s * _length * 0.5f + c * _radius, z = c * _length * 0.5f + s * _radius;
        return Rect.MinMaxRect(_bed.xMin + x, _bed.yMin + z, _bed.xMax - x, _bed.yMax - z);
    }

    /// <summary>at에 놓인 장작이 옆으로 구르다 더 낮아지지 않는 곳에서 멎는다. 먼저 놓인 below개만 받친다.</summary>
    Lying Settle(Vector2 at, float yaw, int below)
    {
        var side = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)) * RollStep;
        var room = Room(yaw);
        var log = Rest(at, yaw, below);
        for (int i = 0; i < MaxRolls; i++)
        {
            var a = room.Contains(at + side) ? Rest(at + side, yaw, below) : log;
            var b = room.Contains(at - side) ? Rest(at - side, yaw, below) : log;
            bool toA = a.at.y <= b.at.y;
            var next = toA ? a : b;
            if (next.at.y > log.at.y - Tiny) break;
            at += toA ? side : -side;
            log = next;
        }
        return log;
    }

    /// <summary>at에 그대로 얹었을 때의 높이와 기울기: 길이를 따라 받치는 높이를 재고, 무게중심 양쪽에서 받치는 두 점에 걸친다.</summary>
    Lying Rest(Vector2 at, float yaw, int below)
    {
        var dir = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        for (int i = 0; i < Samples; i++) _under[i] = Support(at + dir * _along[i], below);
        float y = _under[Middle];
        for (int i = 0; i < Middle; i++)
            for (int j = Middle + 1; j < Samples; j++)
                y = Mathf.Max(y, (_under[i] * _along[j] - _under[j] * _along[i]) / (_along[j] - _along[i]));
        float low = float.MinValue, high = float.MaxValue;   // 가운데 하나로만 받치면 기울기가 정해지지 않음: 덜 기우는 쪽 끝이 닿을 때까지
        for (int j = Middle + 1; j < Samples; j++) low = Mathf.Max(low, (_under[j] - y) / _along[j]);
        for (int i = 0; i < Middle; i++) high = Mathf.Min(high, (_under[i] - y) / _along[i]);
        return new Lying { at = new Vector3(at.x, y, at.y), yaw = yaw, slope = Mathf.Abs(low) < Mathf.Abs(high) ? low : high };
    }

    /// <summary>수평 위치 p에서 장작 가운데 축이 내려갈 수 있는 가장 낮은 높이.</summary>
    float Support(Vector2 p, int below)
    {
        float y = _floor + _radius, end = _along[Samples - 1];
        for (int i = 0; i < below; i++)
        {
            var o = _logs[i];
            var dir = new Vector2(Mathf.Sin(o.yaw), Mathf.Cos(o.yaw));
            var center = new Vector2(o.at.x, o.at.z);
            float t = Mathf.Clamp(Vector2.Dot(p - center, dir), -end, end);
            float gap = (p - center - dir * t).sqrMagnitude;
            float reach = _radius * (1f + _thick[i]);   // 낮아진 장작은 아랫면이 같은 더 가는 장작으로 봄
            if (gap < reach * reach) y = Mathf.Max(y, o.at.y - _radius * (1f - _thick[i]) + o.slope * t + Mathf.Sqrt(reach * reach - gap));
        }
        return y;
    }
}
