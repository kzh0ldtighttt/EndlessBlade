using UnityEngine;

/// <summary>바닥에서 차지하는 돌아간 사각형(x, z 평면, m). 설비·벽·기둥이 서로 겹치는지와 사람이 너무 가까운지를 본다.</summary>
public readonly struct Footprint
{
    public readonly Vector2 Center, Half;
    readonly Vector2 _x, _y;   // 사각형의 두 축(단위)

    public Footprint(Vector2 center, Vector2 half, float yaw)
    {
        Center = center;
        Half = half;
        float r = yaw * Mathf.Deg2Rad;
        _x = new Vector2(Mathf.Cos(r), -Mathf.Sin(r));   // Unity의 y축 회전과 같은 방향
        _y = new Vector2(Mathf.Sin(r), Mathf.Cos(r));
    }

    /// <summary>로컬 영역 local(x, z)을 pose(수평 회전만)에 놓은 자리.</summary>
    public static Footprint At(Rect local, Pose pose)
    {
        var c = pose.position + pose.rotation * new Vector3(local.center.x, 0f, local.center.y);
        return new Footprint(new Vector2(c.x, c.z), local.size * 0.5f, pose.rotation.eulerAngles.y);
    }

    /// <summary>바닥에 누운 판정 상자의 자리.</summary>
    public static Footprint Of(BoxCollider box)
    {
        var t = box.transform;
        Vector3 c = Vector3.Scale(box.center, t.lossyScale), s = Vector3.Scale(box.size, t.lossyScale);
        return At(new Rect(c.x - s.x * 0.5f, c.z - s.z * 0.5f, s.x, s.z), new Pose(t.position, t.rotation));
    }

    /// <summary>높이 y에 놓인 물건이 설비 위가 아니라 바닥에 있음.</summary>
    public static bool OnFloor(float y) => y < 0.3f;

    /// <summary>둘을 가르는 축이 하나도 없으면 겹침.</summary>
    public bool Overlaps(in Footprint o) => !Split(_x, o) && !Split(_y, o) && !Split(o._x, o) && !Split(o._y, o);

    /// <summary>점 p가 사각형 안이거나 radius보다 가까움.</summary>
    public bool Near(Vector2 p, float radius)
    {
        var d = p - Center;
        float x = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(d, _x)) - Half.x), y = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(d, _y)) - Half.y);
        return x * x + y * y < radius * radius || (x == 0f && y == 0f);
    }

    bool Split(Vector2 axis, in Footprint o) => Mathf.Abs(Vector2.Dot(o.Center - Center, axis)) >= Extent(axis) + o.Extent(axis);
    float Extent(Vector2 axis) => Half.x * Mathf.Abs(Vector2.Dot(_x, axis)) + Half.y * Mathf.Abs(Vector2.Dot(_y, axis));
}
