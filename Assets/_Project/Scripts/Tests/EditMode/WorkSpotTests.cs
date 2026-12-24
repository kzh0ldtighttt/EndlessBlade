using NUnit.Framework;
using UnityEngine;

public class WorkSpotTests
{
    static readonly Vector3 Center = new Vector3(0.162f, 0.758f, 0.194f), Axis = new Vector3(-0.866f, 0f, -0.5f), Stand = new Vector3(0.25f, 0f, -0.62f);

    [Test]
    public void Facing_InFrontOfTopCenter_KeepsGapAndAlignsRightAxis()
    {
        var pose = WorkSpot.Facing(Center, Axis, Stand, new Vector3(0.6f, 0f, -0.9f));
        var normal = new Vector3(-Axis.normalized.z, 0f, Axis.normalized.x);
        Assert.AreEqual(0f, Vector3.Dot(pose.position - Center, Axis.normalized), 1e-3f, "긴 축 위치 = 상판 가운데");
        Assert.AreEqual(Vector3.Dot(Stand - Center, normal), Vector3.Dot(pose.position - Center, normal), 1e-3f, "면 거리는 기준 자리와 같음");
        Assert.AreEqual(0f, pose.position.y, 1e-5f, "발 높이");
        Assert.Greater(Mathf.Abs(Vector3.Dot(pose.rotation * Vector3.right, Axis.normalized)), 0.9999f, "좌우축 = 긴 축");
        Assert.Greater(Vector3.Dot(pose.rotation * Vector3.forward, Center - pose.position), 0f, "작업대를 바라봄");
    }

    [Test]
    public void Facing_OtherSideMirrorsAcrossLongAxis()
    {
        var pose = WorkSpot.Facing(Center, Axis, Stand, new Vector3(-0.5f, 0f, 1.2f));
        var normal = new Vector3(-Axis.normalized.z, 0f, Axis.normalized.x);
        Assert.AreEqual(0f, Vector3.Dot(pose.position - Center, Axis.normalized), 1e-3f, "긴 축 위치 = 상판 가운데");
        Assert.AreEqual(-Vector3.Dot(Stand - Center, normal), Vector3.Dot(pose.position - Center, normal), 1e-3f, "면에서 떨어진 거리는 반대쪽으로 같음");
        Assert.Greater(Mathf.Abs(Vector3.Dot(pose.rotation * Vector3.right, Axis.normalized)), 0.9999f);
        Assert.Greater(Vector3.Dot(pose.rotation * Vector3.forward, Center - pose.position), 0f);
    }

    [Test]
    public void TipRight_RootPointsAtHornFromExactlyOneSide([Values(0f, 60f, 135f, 270f)] float yaw)
    {
        var turn = Quaternion.Euler(0f, yaw, 0f);   // 배치로 모루를 돌린 각도
        var axis = turn * Axis;
        var spot = turn * Quaternion.LookRotation(-Axis);
        Vector3 top = turn * Center, normal = new Vector3(-axis.z, 0f, axis.x);
        bool OverHorn(float side)
        {
            var stand = WorkSpot.Facing(top, axis, turn * Stand, top + normal * side);
            var placed = WorkSpot.TipRight(spot, stand.right);
            Assert.Greater(Vector3.Dot(placed * Vector3.forward, stand.right), 0.99f, "칼끝 = 작업자 오른쪽");
            return Vector3.Dot(placed * Vector3.back, axis) > 0f;
        }
        Assert.AreNotEqual(OverHorn(1f), OverHorn(-1f));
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
