using NUnit.Framework;

public class AimRulesTests
{
    [TestCase(AimKind.Station, HandState.Empty, true, AimAction.Use)]
    [TestCase(AimKind.Station, HandState.ToolsWithMaterial, true, AimAction.Use)]
    [TestCase(AimKind.Display, HandState.Empty, false, AimAction.None)]   // 진열대는 빈손이면 무반응
    [TestCase(AimKind.Display, HandState.Material, false, AimAction.PutDown)]
    [TestCase(AimKind.Display, HandState.Tools, false, AimAction.PutDown)]
    [TestCase(AimKind.Material, HandState.Empty, false, AimAction.PickByHand)]
    [TestCase(AimKind.Material, HandState.Empty, true, AimAction.None)]   // 뜨거운 재료는 빈손이면 무반응
    [TestCase(AimKind.Material, HandState.Tools, true, AimAction.PickWithTongs)]
    [TestCase(AimKind.Material, HandState.Tools, false, AimAction.PickWithTongs)]
    [TestCase(AimKind.Tools, HandState.Empty, false, AimAction.PickTools)]
    [TestCase(AimKind.Tools, HandState.Material, false, AimAction.None)]
    [TestCase(AimKind.None, HandState.Empty, false, AimAction.None)]
    public void Decide(AimKind aimed, HandState hands, bool hot, AimAction expected) => Assert.AreEqual(expected, AimRules.Decide(aimed, hands, hot));

    [Test]
    public void ItemOnItsStation_WinsOverTheStationBox_ButNotThroughAnother()
    {
        Assert.IsTrue(AimRules.ItemWins(1.2f, 1.0f, true), "놓인 작업대의 상자가 먼저 맞아도 재료");
        Assert.IsFalse(AimRules.ItemWins(1.2f, 1.0f, false), "다른 작업대 뒤의 재료는 가려짐");
        Assert.IsTrue(AimRules.ItemWins(0.8f, 1.0f, false));
    }
}
