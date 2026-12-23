using NUnit.Framework;

public class DisplayNumberTests
{
    [Test]
    public void CountUp_ContinuesFromShownValue_AndEndsOnTarget()
    {
        var c = new CountUp();
        c.Snap(0);
        c.To(100);
        c.Tick(0.1f, 0.4f);
        int mid = c.Shown;
        Assert.That(mid, Is.InRange(1, 99));
        c.To(30);   // 도중에 목표가 바뀜
        Assert.AreEqual(mid, c.Shown, "튀지 않고 보이던 값에서");
        c.Tick(1f, 0.4f);
        Assert.AreEqual(30, c.Shown);
        Assert.IsTrue(c.Done);
    }

    [TestCase(0f, 0)]
    [TestCase(0.29f, 29)]
    [TestCase(0.3f, 30)]
    [TestCase(0.996f, 99)]
    [TestCase(0.9999f, 99)]
    [TestCase(1f, 100)]
    public void Percent_ReachesHundredOnlyWhenComplete(float progress, int shown) => Assert.AreEqual(shown, GrindMap.Percent(progress));

    [Test]
    public void EveryBinGround_IsCompleteDespiteRounding()
    {
        var area = new float[128];
        for (int i = 0; i < area.Length; i++) area[i] = 0.1f + i * 0.0137f;
        var map = new GrindMap(area);
        for (int n = 0; n < 20000 && !map.IsComplete; n++) map.Apply(n % 2, (n % 13) / 13f, (n % 13 + 1) / 13f, 0.0007f);
        Assert.IsTrue(map.IsComplete);
        Assert.AreEqual(1f, map.Progress);
    }
}
