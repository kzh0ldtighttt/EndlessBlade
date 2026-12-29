using NUnit.Framework;

/// <summary>화로 안 장작마다 탄 정도: 새것은 0에서 시작해 오래된 것부터 다 타 없어진다.</summary>
public class BurningLogsTests
{
    [Test]
    public void OldestBurnsOutFirst_NewLogStartsFresh()
    {
        var logs = new BurningLogs(3f, 0.35f);
        Assert.AreEqual(3, logs.Count);
        Assert.Greater(logs.Burnt(0), logs.Burnt(1));
        Assert.Greater(logs.Burnt(1), logs.Burnt(2));
        int oldest = logs.Id(0);
        for (float left = 3f; left > 2.01f; left -= 0.05f) logs.Set(left);
        logs.Set(2.01f);
        Assert.AreEqual(oldest, logs.Id(0));
        Assert.Greater(logs.Burnt(0), 0.95f, "사라지기 직전");
        logs.Set(1.9f);
        Assert.AreEqual(2, logs.Count);
        logs.Set(2.9f);
        Assert.AreEqual(3, logs.Count);
        Assert.Less(logs.Burnt(2), 0.01f, "방금 넣은 장작은 새것");
        Assert.AreNotEqual(logs.Id(0), logs.Id(2));
        Assert.AreNotEqual(logs.Id(1), logs.Id(2));
    }

    [Test]
    public void Empty_ShowsNothing_AndRefills()
    {
        var logs = new BurningLogs(1f, 0f);
        logs.Set(0f);
        Assert.AreEqual(0, logs.Count);
        logs.Set(1f);
        Assert.AreEqual(1, logs.Count);
        Assert.AreEqual(0f, logs.Burnt(0), 1e-4f);
    }
}
