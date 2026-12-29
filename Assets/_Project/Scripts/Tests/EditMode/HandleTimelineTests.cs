using NUnit.Framework;

public class HandleTimelineTests
{
    [TestCase(true, HandleStep.FloorGrab)]
    [TestCase(false, HandleStep.BenchGrab)]
    public void Contact_ComesOnce_WhileGrabbing(bool floor, HandleStep grab)
    {
        var t = new HandleTimeline();
        Assert.IsTrue(t.Done);
        for (int round = 0; round < 2; round++)
        {
            t.Begin(floor);
            Assert.AreEqual(HandleStep.Stand, t.Step);
            int contacts = 0;
            for (int i = 0; i < 1000 && !t.Done; i++)
                if (t.Tick(0.016f)) { contacts++; Assert.AreEqual(grab, t.Step); }
            Assert.IsTrue(t.Done);
            Assert.AreEqual(1, contacts);
            Assert.AreEqual(HandleStep.Stand, t.Step);
            Assert.IsFalse(t.Tick(1f), "끝난 뒤에는 다시 닿지 않음");
        }
    }

    [Test]
    public void LongFrame_StillReportsContactOnce()
    {
        var t = new HandleTimeline();
        t.Begin(true);
        Assert.IsTrue(t.Tick(10f));
        Assert.IsTrue(t.Done);
    }

    [Test]
    public void CarryWalk_KeepsFrameOrder_FromItsOwnPhase()
    {
        for (int i = 0; i < 8; i++)
        {
            Assert.AreEqual(i % 4, AssistantCarrySet.Side.Index(i / 4f + 0.01f, 0f, 4));
            Assert.AreEqual((i + 2) % 4, AssistantCarrySet.Side.Index(i / 4f + 0.01f, 0.5f, 4), "반대 발을 먼저 그린 방향");
        }
    }
}
