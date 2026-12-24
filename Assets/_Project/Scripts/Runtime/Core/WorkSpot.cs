using UnityEngine;

/// <summary>긴 작업대(모루) 앞에 설 자리: 들어온 쪽 넓은 면의 상판 가운데 앞에서, 위에서 봤을 때 좌우축이 본체의 긴 축과 평행하게 작업대를 바라본다(씬과 무관한 순수 계산).</summary>
public static class WorkSpot
{
    /// <param name="top">상판 가운데(긴 축 위의 점). 설 자리는 이 점의 정면</param>
    /// <param name="axis">본체 긴 축(로컬 x)</param>
    /// <param name="stand">기준 설 자리(한쪽 면). 면에서 떨어진 거리만 쓰고 면은 들어온 쪽으로 고른다</param>
    /// <param name="feet">지금 발 위치</param>
    public static Pose Facing(Vector3 top, Vector3 axis, Vector3 stand, Vector3 feet)
    {
        axis.y = 0f;
        axis.Normalize();
        var normal = new Vector3(-axis.z, 0f, axis.x);
        float gap = Mathf.Abs(Vector3.Dot(stand - top, normal));
        float side = Vector3.Dot(feet - top, normal) < 0f ? -1f : 1f;
        var position = top + normal * (side * gap);
        position.y = feet.y;
        return new Pose(position, Quaternion.LookRotation(-normal * side, Vector3.up));
    }

    /// <summary>놓을 자리 자세 spot(+z = 칼끝)을, 칼끝이 right(작업자 오른쪽)를 향하게 필요하면 수직축으로 뒤집은 회전.</summary>
    public static Quaternion TipRight(Quaternion spot, Vector3 right) =>
        Vector3.Dot(spot * Vector3.forward, right) < 0f ? Quaternion.AngleAxis(180f, Vector3.up) * spot : spot;
}
