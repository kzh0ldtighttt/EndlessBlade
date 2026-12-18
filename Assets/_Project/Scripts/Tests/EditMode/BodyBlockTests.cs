using NUnit.Framework;
using UnityEngine;

public class BodyBlockTests
{
    [Test]
    public void BlocksSegmentPassingThrough_NotJustEndpoint()
    {
        Assert.IsTrue(BodyBlock.Blocks(new Vector2(-1f, 0f), new Vector2(1f, 0f), Vector2.zero, 0.4f), "끝점은 멀어도 구간이 관통");
        Assert.IsFalse(BodyBlock.Blocks(new Vector2(-1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, 0.4f), "옆으로 지나감");
    }

    [Test]
    public void OverlappingCanMoveAway_AndSlideKeepsDistance()
    {
        Assert.IsFalse(BodyBlock.Blocks(new Vector2(0.2f, 0f), new Vector2(0.3f, 0f), Vector2.zero, 0.4f), "겹친 채 멀어지기는 허용");
        var slid = BodyBlock.Slide(new Vector2(0.5f, 0f), new Vector2(0.3f, 0.1f), Vector2.zero, 0.4f);
        Assert.AreEqual(0.5f, slid.x, 1e-4f, "가까워지는 성분은 빠짐");
        Assert.AreEqual(0.1f, slid.y, 1e-4f);
    }
}
