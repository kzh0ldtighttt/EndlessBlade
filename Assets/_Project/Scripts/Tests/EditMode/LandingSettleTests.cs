using NUnit.Framework;
using UnityEngine;

public class LandingSettleTests
{
    [TestCase(0.1f, 1f)]    // 칼날처럼 z로 긴 것
    [TestCase(0.6f, 0.2f)]  // 망치처럼 x로 긴 것
    public void StaysAboveFloor_StartsAndEndsAtRest(float width, float length)
    {
        var body = new Bounds(new Vector3(0.02f, 0.05f, 0.1f), new Vector3(width, 0.1f, length));
        var rest = new Pose(new Vector3(1f, 0f, 2f), Quaternion.Euler(0f, 30f, 0f));   // 상자 바닥 = y 0
        Assert.AreEqual(0f, Vector3.Distance(rest.position, LandingSettle.At(rest, body, 0.02f, 4f, 0f).position), 1e-4f, "닿은 순간 이어짐");
        Assert.AreEqual(rest, LandingSettle.At(rest, body, 0.02f, 4f, 1f), "정착 자세 그대로");
        float top = 0f;
        for (float k = 0f; k < 1f; k += 0.05f)
        {
            var pose = LandingSettle.At(rest, body, 0.02f, 4f, k);
            for (int i = 0; i < 8; i++)
            {
                var corner = body.center + Vector3.Scale(body.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Assert.GreaterOrEqual((pose.position + pose.rotation * corner).y, -1e-4f, "바닥을 뚫지 않음");
            }
            top = Mathf.Max(top, (pose.position + pose.rotation * body.center).y - body.center.y);
        }
        Assert.Greater(top, 0.005f, "튀어 오름");
    }
}
