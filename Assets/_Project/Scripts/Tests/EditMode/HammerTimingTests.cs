using NUnit.Framework;

public class HammerTimingTests
{
    // 겹침 = 0.9~0.99초, 다 사라짐 = 1.17초
    static HammerTiming Started()
    {
        var t = new HammerTiming(1.2f, 0.9f, 0.18f, 0.1f);
        t.Tick(true, 0f);
        return t;
    }

    [TestCase(0.85f, false, TestName = "닿기 직전")]
    [TestCase(0.92f, true, TestName = "겹치는 중")]
    public void Strike_HitsOnlyWhileOverlapping(float at, bool hit)
    {
        var t = Started();
        t.Tick(true, at);
        Assert.AreEqual(hit, t.Strike());
        Assert.AreEqual(hit ? HammerTiming.Result.Hit : HammerTiming.Result.Miss, t.Outcome);
        Assert.IsFalse(t.Strike(), "한 쌍에 한 번");
    }

    [Test]
    public void Overlap_BetweenFrames_StillHits()
    {
        var t = Started();
        t.Tick(true, 0.88f);
        t.Tick(true, 0.15f);
        Assert.IsTrue(t.Strike());
    }

    [Test]
    public void PassedPair_FadesWithoutOutcome()
    {
        var t = Started();
        t.Tick(true, 1f);
        t.Tick(true, 0.05f);
        Assert.IsFalse(t.Strike());
        Assert.AreEqual(HammerTiming.Result.None, t.Outcome);
        Assert.Less(t.Alpha, 1f);
    }

    [TestCase(0.3f)]
    [TestCase(0.95f)]
    public void NextPair_KeepsSchedule(float struckAt)
    {
        var t = Started();
        t.Tick(true, struckAt);
        t.Strike();
        t.Tick(true, 1.19f - struckAt);
        Assert.AreEqual(1f, t.OutcomeProgress, "연출은 다음 쌍 전에 끝남");
        t.Tick(true, 0.02f);
        Assert.AreEqual(HammerTiming.Result.None, t.Outcome);
        Assert.AreEqual(0.01f / 0.9f, t.Progress, 1e-3f);
    }

    [Test]
    public void Paused_Freezes_InactiveClears()
    {
        var t = Started();
        t.Tick(true, 0.5f);
        t.Strike();
        t.Tick(true, 0.05f);
        float at = t.OutcomeProgress;
        t.Tick(true, 0f);
        Assert.AreEqual(at, t.OutcomeProgress);
        t.Tick(false, 0.1f);
        Assert.IsFalse(t.Running);
        Assert.IsFalse(t.Strike());
        t.Tick(true, 0.1f);
        Assert.AreEqual(0f, t.Progress, "새 쌍부터");
    }
}
