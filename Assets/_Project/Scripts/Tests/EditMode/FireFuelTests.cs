using NUnit.Framework;
using UnityEngine;

public class FireFuelTests
{
    static FireFuel New(int startLogs) { var f = new FireFuel(60f, 1f, 10, startLogs); f.Fill(); return f; }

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
        var f = New(10);
        Assert.IsFalse(f.Add());
        f.Burn(59f);
        Assert.IsFalse(f.CanAdd);
        f.Burn(1f);
        Assert.IsFalse(f.Fits(2), "두 개가 함께 날아오면 하나만");
        Assert.IsTrue(f.Add());
        Assert.AreEqual(600f, f.Left, 0.01f);
    }

    [Test]
    public void Share_KeepsAssistantUnderHalf()
    {
        var f = New(5);
        Assert.IsFalse(f.Fits(1, 0.5f), "이미 절반");
        Assert.IsTrue(f.Fits(1), "시키면 가득까지");
        f.Burn(60f);
        Assert.IsTrue(f.Fits(1, 0.5f));
        Assert.IsFalse(f.Fits(2, 0.5f));
        Assert.IsFalse(New(0).Fits(1, 0f), "0이면 스스로 넣지 않음");
    }

    [Test]
    public void HeatRate_SameAsBeforeUpToFive_ThenOnlyBrighterAndLonger()
    {
        for (int n = 1; n <= 5; n++) Assert.AreEqual(Mathf.Lerp(0.3f, 1f, n / 5f), New(n).HeatRate, 0.001f, n + "개");
        for (int n = 6; n <= 10; n++)
        {
            Assert.AreEqual(New(5).HeatRate, New(n).HeatRate, 0.0001f, n + "개는 5개와 같은 빠르기");
            Assert.Greater(New(n).Flame, New(n - 1).Flame);
            Assert.Greater(New(n).Fill01, New(n - 1).Fill01);
        }
        Assert.AreEqual(1f, New(10).Flame, 0.001f);
    }

    [Test]
    public void Default_StartsWithFiveOfTen()
    {
        var f = new FireFuel();
        f.Fill();
        Assert.AreEqual(5f, f.Logs, 0.001f);
        for (int i = 0; i < 5; i++) Assert.IsTrue(f.Add());
        Assert.IsFalse(f.Add());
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
