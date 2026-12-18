using NUnit.Framework;
using UnityEngine;

public class WatchSpotTests
{
    [Test]
    public void Angle_AlternatesOutward()
    {
        Assert.AreEqual(new[] { 0f, 15f, -15f, 30f, -30f }, new[] { WatchSpot.Angle(0, 15f), WatchSpot.Angle(1, 15f), WatchSpot.Angle(2, 15f), WatchSpot.Angle(3, 15f), WatchSpot.Angle(4, 15f) });
    }

    [Test]
    public void Across_PointsPastCenterAwayFromPlayer()
    {
        var dir = WatchSpot.Across(new Vector2(0.25f, -0.62f), new Vector2(0f, 0.1f), 0f);
        Assert.Less(Vector2.Distance(dir, new Vector2(-0.25f, 0.72f).normalized), 1e-4f, "플레이어 → 중심 방향 그대로 반대편");
        var turned = WatchSpot.Across(new Vector2(0f, -1f), Vector2.zero, 30f);
        Assert.AreEqual(30f, Vector2.Angle(Vector2.up, turned), 1e-3f);
    }

    [Test]
    public void Beside_StandsLeftOrRightOfPlayer_NotInFront()
    {
        var player = new Vector2(-0.88f, 1.39f);
        var fire = new Vector2(-1.32f, 2.27f);
        var forward = (fire - player).normalized;
        foreach (int side in new[] { 1, -1 })
        {
            var spot = WatchSpot.Beside(player, fire, side, 1.05f, 0f);
            Assert.AreEqual(1.05f, Vector2.Distance(spot, player), 1e-4f);
            Assert.AreEqual(0f, Vector2.Dot(spot - player, forward), 1e-4f, "불 쪽 앞뒤로 치우치지 않음");
            Assert.IsFalse(WatchSpot.Blocks(spot, player, fire, 0.5f));
        }
        Assert.Greater(WatchSpot.Beside(new Vector2(0f, 0f), new Vector2(0f, 1f), 1, 1f, 0f).x, 0.99f, "+z를 보면 오른쪽 = +x");
    }

    [Test]
    public void Blocks_OnlyBetweenPlayerAndWork()
    {
        Assert.IsTrue(WatchSpot.Blocks(new Vector2(0.1f, 0.5f), Vector2.zero, Vector2.up, 0.3f), "사이");
        Assert.IsFalse(WatchSpot.Blocks(new Vector2(1f, 0.5f), Vector2.zero, Vector2.up, 0.3f), "옆");
        Assert.IsFalse(WatchSpot.Blocks(new Vector2(0f, 2f), Vector2.zero, Vector2.up, 0.3f), "작업대 너머");
    }
}
