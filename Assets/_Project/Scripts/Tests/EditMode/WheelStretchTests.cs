using NUnit.Framework;
using UnityEngine;

public class WheelStretchTests
{
    // 축 = x, 축 위 점 = (0, 0.18, 0)(바닥 피벗). 돌: 반지름 0.18, 두께 ±0.042. 축봉: 반지름 0.025, x 0.3까지.
    static readonly Vector3 Up = new Vector3(0f, 0.18f, 0f);
    static Vector3[] Wheel() => new[]
    {
        Up + new Vector3(-0.042f, 0.18f, 0f), Up + new Vector3(0.042f, -0.18f, 0f), Up + new Vector3(-0.042f, 0f, 0.18f), Up + new Vector3(0.042f, 0f, -0.18f),
        Up + new Vector3(0.3f, 0.025f, 0f), Up + new Vector3(-0.3f, -0.025f, 0f),
    };

    [Test]
    public void Measure_FindsStoneOnly()
    {
        WheelStretch.Measure(Wheel(), Vector3.right, out var origin, out float center, out float half);
        Assert.AreEqual(0.084f, half * 2f, 1e-5f);
        Assert.AreEqual(0f, center, 1e-5f);
        Assert.AreEqual(0.18f, origin.y, 1e-5f);
    }

    [Test]
    public void Apply_StretchesStoneAndKeepsRodEnds()
    {
        var src = Wheel(); var dst = new Vector3[src.Length];
        WheelStretch.Measure(src, Vector3.right, out var origin, out float center, out float half);
        WheelStretch.Apply(src, null, null, Vector3.right, origin, center, half, 2f, 1f, dst, null, null);
        Assert.AreEqual(-0.084f, dst[0].x, 1e-5f);
        Assert.AreEqual(0.084f, dst[1].x, 1e-5f);
        Assert.AreEqual(src[0].y, dst[0].y, 1e-6f);   // 반지름 그대로
        Assert.AreEqual(0.3f, dst[4].x, 1e-6f);       // 축봉 끝 그대로
        Assert.AreEqual(-0.3f, dst[5].x, 1e-6f);
    }

    [Test]
    public void WidthChange_GrownIsOnlyIncrease()
    {
        Assert.AreEqual(0.02f, new WheelWidthChange(0.084f, 0.104f).Grown, 1e-6f);
        Assert.AreEqual(0f, new WheelWidthChange(0.104f, 0.094f).Grown);
        Assert.IsFalse(new WheelWidthChange(0.1f, 0.1f).Changed);
    }

    [Test]
    public void EasedCrank_StartsSlowerAndStopsSooner()
    {
        var before = new CrankSpin(4f, 2f, 0.25f, 0.3f);
        var after = new CrankSpin(4f, 2f, 0.25f, 0.3f, 1.2f, true);
        before.Tick(0.1f, 0.02f); after.Tick(0.1f, 0.02f);
        Assert.Less(after.Speed, before.Speed + 1e-6f);
        for (int i = 0; i < 2000; i++) { before.Tick(1f / 60f, 1f / 60f); after.Tick(1f / 60f, 1f / 60f); }
        Assert.AreEqual(1f, after.Ratio, 1e-4f);   // 최고 속도는 그대로 닿음
        float b = 0f, a = 0f;
        while (before.Speed > 0f) { before.Tick(1f / 60f, 0f, false); b += 1f / 60f; }
        while (after.Speed > 0f) { after.Tick(1f / 60f, 0f, false); a += 1f / 60f; }
        Assert.Less(a, b);
    }
}
