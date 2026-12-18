using NUnit.Framework;
using UnityEngine;

public class WorkSpotTests
{
    static readonly Vector3 Center = new Vector3(0f, 0f, 0.1f), Axis = new Vector3(-0.866f, 0f, -0.5f), Stand = new Vector3(0.25f, 0f, -0.62f);

    [Test]
    public void Facing_SameSideKeepsStandAndAlignsRightAxis()
    {
        var pose = WorkSpot.Facing(Center, Axis, Stand, new Vector3(0.6f, 0f, -0.9f));
        Assert.Less(Vector3.Distance(pose.position, Stand), 1e-3f, "들어온 쪽이 기준 면이면 기준 자리");
        Assert.Greater(Mathf.Abs(Vector3.Dot(pose.rotation * Vector3.right, Axis.normalized)), 0.9999f, "좌우축 = 긴 축");
        Assert.Greater(Vector3.Dot(pose.rotation * Vector3.forward, Center - pose.position), 0f, "작업대를 바라봄");
    }

    [Test]
    public void Facing_OtherSideMirrorsAcrossLongAxis()
    {
        var pose = WorkSpot.Facing(Center, Axis, Stand, new Vector3(-0.5f, 0f, 1.2f));
        var normal = new Vector3(-Axis.normalized.z, 0f, Axis.normalized.x);
        Assert.AreEqual(Vector3.Dot(Stand - Center, Axis.normalized), Vector3.Dot(pose.position - Center, Axis.normalized), 1e-3f, "긴 축 위치는 같음");
        Assert.AreEqual(-Vector3.Dot(Stand - Center, normal), Vector3.Dot(pose.position - Center, normal), 1e-3f, "면에서 떨어진 거리는 반대쪽으로 같음");
        Assert.Greater(Mathf.Abs(Vector3.Dot(pose.rotation * Vector3.right, Axis.normalized)), 0.9999f);
        Assert.Greater(Vector3.Dot(pose.rotation * Vector3.forward, Center - pose.position), 0f);
    }

    [Test]
    public void HandMirror_FlipsSideAndIsItsOwnInverse()
    {
        var body = Quaternion.Euler(0f, 37f, 0f);
        var origin = new Vector3(1f, 1.6f, 2f);
        var right = new Pose(origin + body * new Vector3(0.35f, -0.57f, 0.01f), body * Quaternion.Euler(278f, 200f, 52f));
        var left = HandMirror.Mirror(right, origin, body);
        Assert.AreEqual(-0.35f, (Quaternion.Inverse(body) * (left.position - origin)).x, 1e-4f);
        var back = HandMirror.Mirror(left, origin, body);
        Assert.Less(Vector3.Distance(back.position, right.position), 1e-4f);
        Assert.Less(Quaternion.Angle(back.rotation, right.rotation), 0.01f);
        var thumb = Vector3.Normalize(new Vector3(-0.3f, 0.1f, 0.95f));   // 오른손 축을 반전하면 왼손 모델의 같은 축(x 반전)과 맞음
        var mirroredAxis = Quaternion.Inverse(body) * (left.rotation * new Vector3(-thumb.x, thumb.y, thumb.z));
        var rightAxis = Quaternion.Inverse(body) * (right.rotation * thumb);
        Assert.Less(Vector3.Distance(mirroredAxis, new Vector3(-rightAxis.x, rightAxis.y, rightAxis.z)), 1e-4f);
    }
}
