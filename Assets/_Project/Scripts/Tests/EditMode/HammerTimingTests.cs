using NUnit.Framework;

public class HammerTimingTests
{
    static HammerTiming Started()
    {
        var t = new HammerTiming(1.2f, 0.9f, 0.12f);
        t.Tick(true, 0f);
        return t;
    }

    [Test]
    public void Strike_InWindow_PaysOncePerPair()
    {
        var t = Started();
        t.Tick(true, 0.85f);
        Assert.IsTrue(t.Strike());
        Assert.IsFalse(t.Shown);
        Assert.IsFalse(t.Strike(), "한 쌍에 한 번");
    }

    [Test]
    public void Miss_HidesPair_NextKeepsSchedule()
    {
        var t = Started();
        t.Tick(true, 0.3f);
        Assert.IsFalse(t.Strike());
        Assert.IsFalse(t.Shown);
        t.Tick(true, 0.6f);
        Assert.IsFalse(t.Strike(), "빗나간 쌍은 가운데 시각에도 보너스 없음");
        t.Tick(true, 0.29f);
        Assert.IsFalse(t.Shown);
        t.Tick(true, 0.02f);
        Assert.IsTrue(t.Shown, "1.2초에 다음 쌍");
        Assert.AreEqual(0.01f / 0.9f, t.Progress, 1e-3f);
    }

    [Test]
    public void Paused_Freezes_InactiveClears()
    {
        var t = Started();
        t.Tick(true, 0.5f);
        float at = t.Progress;
        t.Tick(true, 0f);
        Assert.AreEqual(at, t.Progress);
        t.Tick(false, 0.1f);
        Assert.IsFalse(t.Running);
        Assert.IsFalse(t.Strike());
        t.Tick(true, 0.1f);
        Assert.AreEqual(0f, t.Progress, "새 쌍부터");
        Assert.IsTrue(t.Shown);
    }
}
