using NUnit.Framework;

public class FireFuelTests
{
    static FireFuel New(int startLogs) { var f = new FireFuel(60f, 1f, 5, startLogs); f.Fill(); return f; }

    [Test]
    public void MoreLogs_BurnStrongerAndLonger()
    {
        var one = New(1);
        var three = New(3);
        Assert.Less(one.Flame, three.Flame);
        Assert.Less(one.HeatRate, three.HeatRate);
        one.Burn(60f); three.Burn(60f);
        Assert.IsFalse(one.Burning);
        Assert.AreEqual(120f, three.Left, 0.01f);
    }

    [Test]
    public void AddingWhileBurning_KeepsWhatIsLeft()
    {
        var f = New(2);
        f.Burn(30f);
        Assert.IsTrue(f.Add());
        Assert.AreEqual(150f, f.Left, 0.01f);
    }

    [Test]
    public void Full_RefusesUntilOneLogFits()
    {
        var f = New(5);
        Assert.IsFalse(f.Add());
        f.Burn(59f);
        Assert.IsFalse(f.CanAdd);
        f.Burn(1f);
        Assert.IsTrue(f.Add());
        Assert.AreEqual(300f, f.Left, 0.01f);
    }

    [Test]
    public void Empty_StopsFlameAndHeat_AndRelights()
    {
        var f = New(1);
        f.Burn(1000f);
        Assert.AreEqual(0f, f.Left);
        Assert.AreEqual(0f, f.Flame);
        Assert.AreEqual(0f, f.HeatRate);
        f.Add();
        Assert.Greater(f.Flame, 0f);
        Assert.Greater(f.HeatRate, 0f);
    }

    [Test]
    public void Session_HeatsBySpeedOfFire_AndCoolsWhenOut()
    {
        ForgingSession s = new ForgingSession(10, 30, 5, 10, 60f, 0.25f, 1.5f, 3f, new System.Random(1));
        foreach (var t in new[] { ForgeTarget.Tongs, ForgeTarget.Ore }) { s.TryBegin(t); s.Finish(); }
        s.Tick(0.1f, inFire: true, fireHeat: 0.5f);
        float half = s.Heat;
        s.Tick(0.1f, inFire: true, fireHeat: 1f);
        Assert.AreEqual(half * 3f, s.Heat, 0.001f);
        float before = s.Heat;
        s.Tick(0.1f, inFire: true, fireHeat: 0f);
        Assert.Less(s.Heat, before);
    }
}
