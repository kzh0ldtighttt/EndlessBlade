using System.Collections.Generic;
using UnityEngine;

/// <summary>물건의 부피(순수 로직): 긴 축을 여덟 토막으로 나눠 토막마다 꼭 맞는 상자를 둔다. 망치 자루 곁이나 집게 끝처럼 전체 상자로는 비어 있는 곳을 겹침으로 보지 않는다.</summary>
public sealed class ItemShape
{
    public readonly struct Box
    {
        public readonly Vector3 Center, Half;
        public Box(Vector3 center, Vector3 half) { Center = center; Half = half; }
    }

    const int Slices = 8;

    readonly Vector3[] _min = new Vector3[Slices], _max = new Vector3[Slices];
    readonly bool[] _used = new bool[Slices];
    readonly int _axis;
    readonly float _start, _thick;
    Box[] _boxes;

    /// <summary>물건 전체 상자(물건 기준 m).</summary>
    public Bounds Bounds { get; }
    /// <summary>긴 축(물건 기준).</summary>
    public Vector3 Long { get; }

    public ItemShape(Bounds bounds)
    {
        Bounds = bounds;
        var s = bounds.size;
        _axis = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
        var along = Vector3.zero;
        along[_axis] = 1f;
        Long = along;
        _start = bounds.min[_axis];
        _thick = Mathf.Max(1e-4f, s[_axis] / Slices);
    }

    /// <summary>속이 찬 상자 하나.</summary>
    public static ItemShape Block(Bounds bounds) => new ItemShape(bounds) { _boxes = new[] { new Box(bounds.center, bounds.extents) } };

    /// <summary>겉면의 모서리 하나를 지나는 토막마다 더한다(가운데에 꼭짓점이 없는 긴 자루도 비지 않게).</summary>
    public void Edge(Vector3 a, Vector3 b)
    {
        if (a[_axis] > b[_axis]) (a, b) = (b, a);
        float u = a[_axis], w = b[_axis];
        for (int s = Slot(u), last = Slot(w); s <= last; s++)
        {
            Include(s, w - u > 1e-6f ? Vector3.Lerp(a, b, (_start + s * _thick - u) / (w - u)) : a);
            Include(s, w - u > 1e-6f ? Vector3.Lerp(a, b, (_start + (s + 1) * _thick - u) / (w - u)) : b);
        }
    }

    int Slot(float at) => Mathf.Clamp((int)((at - _start) / _thick), 0, Slices - 1);

    void Include(int s, Vector3 p)
    {
        _min[s] = _used[s] ? Vector3.Min(_min[s], p) : p;
        _max[s] = _used[s] ? Vector3.Max(_max[s], p) : p;
        _used[s] = true;
    }

    /// <summary>토막 상자들(모서리를 다 더한 뒤에 부를 것).</summary>
    public Box[] Boxes
    {
        get
        {
            if (_boxes != null) return _boxes;
            var list = new List<Box>();
            for (int s = 0; s < Slices; s++) if (_used[s]) list.Add(new Box((_min[s] + _max[s]) * 0.5f, (_max[s] - _min[s]) * 0.5f));
            return _boxes = list.ToArray();
        }
    }

    /// <summary>rotation만큼 돌렸을 때 전체 상자 가운데에서 토막 상자의 가장 낮은 모서리까지.</summary>
    public float Depth(Quaternion rotation)
    {
        float low = 0f;
        Vector3 x = rotation * Vector3.right, y = rotation * Vector3.up, z = rotation * Vector3.forward;
        foreach (var b in Boxes)
            low = Mathf.Max(low, Mathf.Abs(x.y) * b.Half.x + Mathf.Abs(y.y) * b.Half.y + Mathf.Abs(z.y) * b.Half.z - (rotation * (b.Center - Bounds.center)).y);
        return low;
    }

    /// <summary>at에 놓인 이 물건과 otherAt에 놓인 other의 부피가 skin보다 깊게 겹침.</summary>
    public bool Overlaps(Pose at, ItemShape other, Pose otherAt, float skin)
    {
        var back = Quaternion.Inverse(at.rotation);
        var turn = back * otherAt.rotation;
        var shift = back * (otherAt.position - at.position);
        float reach = Bounds.extents.magnitude + other.Bounds.extents.magnitude;
        if ((shift + turn * other.Bounds.center - Bounds.center).sqrMagnitude > reach * reach) return false;
        Vector3 x = turn * Vector3.right, y = turn * Vector3.up, z = turn * Vector3.forward;
        foreach (var a in Boxes)
            foreach (var b in other.Boxes)
            {
                var d = shift + turn * b.Center - a.Center;
                float r = a.Half.magnitude + b.Half.magnitude;
                if (d.sqrMagnitude <= r * r && Meet(a.Half, b.Half, d, x, y, z, skin)) return true;
            }
        return false;
    }

    /// <summary>두 상자를 가르는 축이 하나도 없음(a는 축에 나란하고 b의 축은 x·y·z, d = a에서 b까지).</summary>
    static bool Meet(Vector3 a, Vector3 b, Vector3 d, Vector3 x, Vector3 y, Vector3 z, float skin)
    {
        for (int i = 0; i < 3; i++)
        {
            var e = Vector3.zero;
            e[i] = 1f;
            var f = i == 0 ? x : i == 1 ? y : z;
            if (Split(e, a, b, d, x, y, z, skin) || Split(f, a, b, d, x, y, z, skin)
                || Split(Vector3.Cross(e, x), a, b, d, x, y, z, skin) || Split(Vector3.Cross(e, y), a, b, d, x, y, z, skin) || Split(Vector3.Cross(e, z), a, b, d, x, y, z, skin)) return false;
        }
        return true;
    }

    static bool Split(Vector3 axis, Vector3 a, Vector3 b, Vector3 d, Vector3 x, Vector3 y, Vector3 z, float skin)
    {
        float length = axis.magnitude;
        if (length < 1e-4f) return false;   // 나란한 모서리
        float reach = Mathf.Abs(axis.x) * a.x + Mathf.Abs(axis.y) * a.y + Mathf.Abs(axis.z) * a.z
            + Mathf.Abs(Vector3.Dot(axis, x)) * b.x + Mathf.Abs(Vector3.Dot(axis, y)) * b.y + Mathf.Abs(Vector3.Dot(axis, z)) * b.z;
        return Mathf.Abs(Vector3.Dot(axis, d)) >= reach - skin * length;
    }
}
