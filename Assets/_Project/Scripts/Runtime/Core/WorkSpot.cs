using UnityEngine;

/// <summary>긴 작업대(모루) 앞에 설 자리: 들어온 쪽 넓은 면 앞에서, 위에서 봤을 때 좌우축이 본체의 긴 축과 평행하게 작업대를 바라본다(씬과 무관한 순수 계산).</summary>
public static class WorkSpot
{
    /// <param name="center">본체 위치</param>
    /// <param name="axis">본체 긴 축(로컬 x)</param>
    /// <param name="stand">기준 설 자리(한쪽 면). 긴 축 방향 위치와 면에서 떨어진 거리를 그대로 쓰고 면만 들어온 쪽으로 고른다</param>
    /// <param name="feet">지금 발 위치</param>
    public static Pose Facing(Vector3 center, Vector3 axis, Vector3 stand, Vector3 feet)
    {
        axis.y = 0f;
        axis.Normalize();
        var normal = new Vector3(-axis.z, 0f, axis.x);
        var toStand = stand - center;
        float along = Vector3.Dot(toStand, axis), gap = Mathf.Abs(Vector3.Dot(toStand, normal));
        float side = Vector3.Dot(feet - center, normal) < 0f ? -1f : 1f;
        var position = center + axis * along + normal * (side * gap);
        position.y = feet.y;
        return new Pose(position, Quaternion.LookRotation(-normal * side, Vector3.up));
    }
}
