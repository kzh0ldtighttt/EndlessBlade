using NUnit.Framework;
using UnityEngine;

public class TeaseTimerTests
{
    [Test]
    public void Unseen_EndsAfterLimit()
    {
        var t = new TeaseTimer(new Vector2(2f, 5f), 4f, new System.Random(1));
        t.Begin();
        Assert.IsFalse(t.Tick(3.9f, false));
        Assert.IsTrue(t.Tick(0.2f, false));
        Assert.IsFalse(t.Active);
        Assert.IsFalse(t.Seen);
    }

    [Test]
    public void Seen_HoldsRandom2To5_NotResetByLookingAgain()
    {
        var t = new TeaseTimer(new Vector2(2f, 5f), 4f, new System.Random(7));
        t.Begin();
        t.Tick(3.5f, false);
        t.Tick(0.01f, true);
        float hold = t.HoldSeconds;
        Assert.That(hold, Is.InRange(2f, 5f));
        float spent = 0.01f;
        t.Tick(0.5f, false); spent += 0.5f;   // 시선을 돌렸다가
        t.Tick(0.5f, true); spent += 0.5f;    // 다시 봐도 이어서 잼
        Assert.AreEqual(hold, t.HoldSeconds);
        bool ended = false;
        while (!ended && spent < 10f) { ended = t.Tick(0.05f, true); spent += 0.05f; }
        Assert.IsTrue(ended);
        Assert.AreEqual(hold, spent, 0.06f);
    }
}
