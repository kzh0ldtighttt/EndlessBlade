using NUnit.Framework;
using UnityEngine;

public class PlacementTests
{
    [Test]
    public void Footprint_RotatedBoxesOverlapOnlyWhenTouching()
    {
        var a = new Footprint(Vector2.zero, new Vector2(1f, 0.25f), 0f);
        Assert.IsTrue(a.Overlaps(new Footprint(new Vector2(1.2f, 0f), new Vector2(1f, 0.25f), 90f)), "세워 두면 긴 쪽 끝에 닿음");
        Assert.IsFalse(a.Overlaps(new Footprint(new Vector2(1.3f, 0f), new Vector2(1f, 0.25f), 90f)), "맞닿지 않게 비켜남");
        Assert.IsFalse(a.Overlaps(new Footprint(new Vector2(1.1f, 0.75f), new Vector2(0.5f, 0.1f), 45f)), "경계 상자는 겹쳐도 실제로는 떨어짐");
    }

    [Test]
    public void Footprint_AtFollowsUnityYaw()
    {
        var pose = new Pose(new Vector3(2f, 0f, 3f), Quaternion.Euler(0f, 90f, 0f));
        var f = Footprint.At(new Rect(0f, -0.1f, 2f, 0.2f), pose);   // 로컬 +x로 2m → 90도 돌면 -z로 2m
        Assert.IsTrue(f.Near(new Vector2(2f, 1.2f), 0.01f));
        Assert.IsFalse(f.Near(new Vector2(2f, 3.5f), 0.01f));
        Assert.IsTrue(f.Near(new Vector2(2.4f, 2f), 0.35f), "가장자리에서 0.3m");
    }

    [Test]
    public void RigidMove_KeepsRelativePose()
    {
        Pose from = new Pose(new Vector3(1f, 0f, 1f), Quaternion.Euler(0f, 30f, 0f)), to = new Pose(new Vector3(-2f, 0f, 4f), Quaternion.Euler(0f, 165f, 0f));
        var item = new Pose(new Vector3(1.5f, 0.8f, 0.2f), Quaternion.Euler(10f, 40f, 5f));
        var moved = new RigidMove(from, to).Of(item);
        Vector3 a = Quaternion.Inverse(from.rotation) * (item.position - from.position), b = Quaternion.Inverse(to.rotation) * (moved.position - to.position);
        Assert.Less(Vector3.Distance(a, b), 1e-4f);
        Assert.Less(Quaternion.Angle(Quaternion.Inverse(from.rotation) * item.rotation, Quaternion.Inverse(to.rotation) * moved.rotation), 0.05f);
        Assert.Less(Vector3.Distance(new RigidMove(to, from).Of(moved).position, item.position), 1e-4f, "되돌리면 제자리");
    }

    [Test]
    public void WalkGrid_BlockedCorridorIsNotReached()
    {
        var grid = new WalkGrid(new Rect(0f, 0f, 6f, 2f), 0.1f);
        grid.BlockFixed(new Footprint(new Vector2(3f, 1.6f), new Vector2(0.1f, 0.4f), 0f), 0.2f);
        grid.Begin();
        grid.Flood(new Vector2(0.5f, 1f), 0.3f);
        Assert.IsTrue(grid.Reached(new Vector2(5.5f, 1f), 0.15f), "아래로 돌아감");
        grid.Begin();
        grid.Block(new Footprint(new Vector2(3f, 0.6f), new Vector2(0.1f, 0.6f), 0f), 0.2f);
        grid.Flood(new Vector2(0.5f, 1f), 0.3f);
        Assert.IsFalse(grid.Reached(new Vector2(5.5f, 1f), 0.15f), "통로가 막힘");
        grid.Begin();
        grid.Flood(new Vector2(0.5f, 1f), 0.3f);
        Assert.IsTrue(grid.Reached(new Vector2(5.5f, 1f), 0.15f), "Begin은 움직이는 장애물을 지움");
    }

    [Test]
    public void LayoutStore_RoundTripsAndRejectsBrokenText()
    {
        Assert.IsTrue(PropLayoutStore.TryParse(PropLayoutStore.Format(new Vector2(-3.25f, 1.125f), 165f), out var at, out float yaw));
        Assert.AreEqual(new Vector2(-3.25f, 1.125f), at);
        Assert.AreEqual(165f, yaw);
        foreach (var bad in new[] { "", "1;2", "a;b;c", "NaN;0;0", "1;2;3;4" }) Assert.IsFalse(PropLayoutStore.TryParse(bad, out _, out _), bad);
    }

    [Test]
    public void SilhouetteRect_TrimsEmptyMargins()
    {
        var px = new Color32[10 * 4];
        for (int x = 3; x <= 6; x++) px[2 * 10 + x] = new Color32(255, 255, 255, 255);
        Assert.AreEqual(new Rect(0.3f, 0.5f, 0.4f, 0.25f), SilhouetteRect.Of(px, 10, 4));
        Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), SilhouetteRect.Of(new Color32[40], 10, 4), "빈 그림은 전체");
    }
}
