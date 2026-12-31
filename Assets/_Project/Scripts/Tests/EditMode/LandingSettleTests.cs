using NUnit.Framework;
using UnityEngine;

public class LandingSettleTests
{
    [Test]
    public void Hops_StartsAndEndsOnTheSurface()
    {
        Assert.AreEqual(0f, LandingSettle.Lift(0.02f, 0f), 1e-5f, "닿은 순간 이어짐");
        Assert.AreEqual(0f, LandingSettle.Lift(0.02f, 1f), "정착 자리 그대로");
        float top = 0f;
        for (float k = 0f; k < 1f; k += 0.05f)
        {
            Assert.GreaterOrEqual(LandingSettle.Lift(0.02f, k), 0f, "면을 뚫지 않음");
            top = Mathf.Max(top, LandingSettle.Lift(0.02f, k));
        }
        Assert.Greater(top, 0.005f, "튀어 오름");
    }

    // 세운 막대(길이 1m, 0.1 x 0.1): 위에서 본 영역은 단면뿐이고, 수평으로 누우면 전과 같은 영역
    [Test]
    public void Shadow_FollowsTheKeptRotation()
    {
        var box = new Bounds(new Vector3(0f, 0f, 0.3f), new Vector3(0.1f, 0.1f, 1f));
        var flat = Footprint.Shadow(box, Quaternion.Euler(0f, 40f, 0f));
        Assert.AreEqual(1f, flat.height, 1e-3f);
        Assert.AreEqual(0.3f, flat.center.y, 1e-3f);
        var tilted = Footprint.Shadow(box, Quaternion.Euler(60f, 40f, 0f));
        Assert.AreEqual(0.5f + 0.1f * Mathf.Sin(60f * Mathf.Deg2Rad), tilted.height, 1e-3f);
        Assert.AreEqual(0.15f, tilted.center.y, 1e-3f);
    }
}
