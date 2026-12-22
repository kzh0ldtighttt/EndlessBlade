using UnityEngine;

/// <summary>눈에서 본 수평 사각형(작업대 상판) 안으로 시선을 가두는 판정(순수 로직). 눈은 사각형 바깥 위쪽에 있어야 한다.
/// 좌우를 먼저 사각형이 보이는 각도로, 위아래를 그 방향에서 사각형을 지나는 구간으로 막아 가장자리에서 옆으로 밀리지 않는다.
/// 시선 = 도(x 좌우 월드 yaw, y 아래가 +).</summary>
public readonly struct GazeArea
{
    readonly Vector2 _min, _max;   // 눈 기준 사각형(월드 x·z)
    readonly float _drop;          // 눈에서 사각형 높이까지(m)

    public GazeArea(Vector3 eye, Bounds top, float height, float margin)
    {
        _min = new Vector2(top.min.x - eye.x - margin, top.min.z - eye.z - margin);
        _max = new Vector2(top.max.x - eye.x + margin, top.max.z - eye.z + margin);
        _drop = eye.y - height;
    }

    public Vector2 Clamp(Vector2 gaze)
    {
        float mid = Yaw((_min.x + _max.x) * 0.5f, (_min.y + _max.y) * 0.5f);
        float a = Mathf.DeltaAngle(mid, Yaw(_min.x, _min.y)), b = Mathf.DeltaAngle(mid, Yaw(_min.x, _max.y));
        float c = Mathf.DeltaAngle(mid, Yaw(_max.x, _min.y)), d = Mathf.DeltaAngle(mid, Yaw(_max.x, _max.y));
        float turn = Mathf.DeltaAngle(mid, gaze.x);
        float yaw = Mathf.Clamp(turn, Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)), Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d)));

        float rad = (mid + yaw) * Mathf.Deg2Rad, near = 0f, far = float.MaxValue;
        Slab(Mathf.Sin(rad), _min.x, _max.x, ref near, ref far);
        Slab(Mathf.Cos(rad), _min.y, _max.y, ref near, ref far);
        far = Mathf.Max(near, far);   // 모서리를 스치는 방향의 계산 오차
        return new Vector2(gaze.x + yaw - turn, Mathf.Clamp(gaze.y, Pitch(far), Pitch(near)));
    }

    static float Yaw(float x, float z) => Mathf.Atan2(x, z) * Mathf.Rad2Deg;
    float Pitch(float distance) => Mathf.Atan2(_drop, distance) * Mathf.Rad2Deg;

    static void Slab(float dir, float min, float max, ref float near, ref float far)
    {
        if (Mathf.Abs(dir) < 1e-5f) return;
        float a = min / dir, b = max / dir;
        near = Mathf.Max(near, Mathf.Min(a, b));
        far = Mathf.Min(far, Mathf.Max(a, b));
    }
}
