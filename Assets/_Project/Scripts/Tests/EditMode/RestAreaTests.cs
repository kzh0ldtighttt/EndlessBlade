using NUnit.Framework;
using UnityEngine;

/// <summary>설비 윗면에 물건이 떨어지지 않고 놓이는지, 매대 기둥에 쌓을 자리를 고르는지.</summary>
public class RestAreaTests
{
    static readonly Vector2 Half = new Vector2(0.5f, 0.2f);
    static readonly Rect Log = new Rect(-0.045f, -0.18f, 0.09f, 0.36f);

    [Test]
    public void Middle_Holds_EdgeAndOutside_DoNot()
    {
        Assert.IsTrue(RestArea.Stable(Half, Log, Vector2.zero, 0f));
        Assert.IsTrue(RestArea.Stable(Half, Log, new Vector2(0.45f, 0f), 0f), "옆이 걸쳐도 대부분 받쳐짐");
        Assert.IsFalse(RestArea.Stable(Half, Log, new Vector2(0f, 0.19f), 0f), "가운데는 안이지만 절반이 밖");
        Assert.IsFalse(RestArea.Stable(Half, Log, new Vector2(0.6f, 0f), 0f), "가운데가 밖");
    }

    [Test]
    public void Turning_ChangesWhatIsHeld()
    {
        Assert.IsTrue(RestArea.Stable(new Vector2(0.5f, 0.06f), Log, Vector2.zero, 90f), "좁은 윗면에 길이로 나란히");
        Assert.IsFalse(RestArea.Stable(new Vector2(0.5f, 0.06f), Log, Vector2.zero, 0f), "가로질러 놓으면 양 끝이 밖");
    }

    [Test]
    public void Stack_GoesToTheLowestColumn_UntilFull()
    {
        Assert.AreEqual(0, StackRoom.Pick(new[] { 0f, 0f }, 0.1f, 0.4f));
        Assert.AreEqual(1, StackRoom.Pick(new[] { 0.2f, 0.1f }, 0.1f, 0.4f));
        Assert.AreEqual(-1, StackRoom.Pick(new[] { 0.35f, 0.35f }, 0.1f, 0.4f));
        Assert.AreEqual(0, StackRoom.Pick(new[] { 0f }, 0.5f, 0.4f), "빈 기둥에는 높은 것도 하나");
    }
}
