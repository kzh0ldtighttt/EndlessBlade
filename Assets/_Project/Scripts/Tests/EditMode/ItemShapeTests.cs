using NUnit.Framework;
using UnityEngine;

public class ItemShapeTests
{
    /// <summary>자루가 가늘고 +x 끝만 두꺼운 망치 모양.</summary>
    static ItemShape Hammer()
    {
        var shape = new ItemShape(new Bounds(Vector3.zero, new Vector3(0.4f, 0.12f, 0.04f)));
        shape.Edge(new Vector3(-0.2f, -0.01f, -0.01f), new Vector3(0.14f, 0.01f, 0.01f));
        shape.Edge(new Vector3(0.15f, -0.06f, -0.02f), new Vector3(0.2f, 0.06f, 0.02f));
        return shape;
    }

    static readonly ItemShape Cube = ItemShape.Block(new Bounds(Vector3.zero, Vector3.one * 0.04f));

    [Test]
    public void LongHandle_IsSolidBetweenItsVertices() => Assert.IsTrue(Hammer().Overlaps(Pose.identity, Cube, new Pose(new Vector3(-0.05f, 0f, 0f), Quaternion.identity), 0.003f));

    [Test]
    public void EmptyCornerBesideTheHandle_IsNotAHit()
    {
        Assert.IsFalse(Hammer().Overlaps(Pose.identity, Cube, new Pose(new Vector3(-0.1f, 0.045f, 0f), Quaternion.identity), 0.003f));
        Assert.IsTrue(Hammer().Overlaps(Pose.identity, Cube, new Pose(new Vector3(0.18f, 0.045f, 0f), Quaternion.identity), 0.003f));
    }

    [Test]
    public void Overlap_FollowsTheRotation()
    {
        var turned = new Pose(Vector3.zero, Quaternion.Euler(0f, 0f, 90f));   // 머리가 +y로
        Assert.IsTrue(Hammer().Overlaps(turned, Cube, new Pose(new Vector3(0f, 0.18f, 0f), Quaternion.identity), 0.003f));
        Assert.IsFalse(Hammer().Overlaps(turned, Cube, new Pose(new Vector3(0.18f, 0f, 0f), Quaternion.identity), 0.003f));
        Assert.AreEqual(0.2f, Hammer().Depth(turned.rotation), 0.02f);
    }
}
