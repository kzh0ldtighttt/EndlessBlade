using NUnit.Framework;

public class AimRulesTests
{
    [TestCase(AimKind.Station, HandState.Empty, true, AimAction.Use)]
    [TestCase(AimKind.Station, HandState.Tongs | HandState.TongsMaterial | HandState.Hammer, true, AimAction.Use)]
    [TestCase(AimKind.Material, HandState.Empty, false, AimAction.PickByHand)]
    [TestCase(AimKind.Material, HandState.Empty, true, AimAction.None)]   // 뜨거운 재료는 빈손이면 무반응
    [TestCase(AimKind.Material, HandState.Tongs, true, AimAction.PickWithTongs)]
    [TestCase(AimKind.Material, HandState.Tongs | HandState.Hammer, false, AimAction.PickWithTongs)]
    [TestCase(AimKind.Material, HandState.Hammer, false, AimAction.None)]   // 오른손에 망치, 집게 없음
    [TestCase(AimKind.Tongs, HandState.Empty, false, AimAction.PickTongs)]
    [TestCase(AimKind.Tongs, HandState.Hammer | HandState.HandMaterial, false, AimAction.PickTongs)]   // 왼손은 비어 있음
    [TestCase(AimKind.Tongs, HandState.Tongs, false, AimAction.None)]
    [TestCase(AimKind.Hammer, HandState.Empty, false, AimAction.PickHammer)]
    [TestCase(AimKind.Hammer, HandState.Tongs | HandState.TongsMaterial, false, AimAction.PickHammer)]
    [TestCase(AimKind.Hammer, HandState.HandMaterial, false, AimAction.None)]   // 오른손이 재료를 듦
    [TestCase(AimKind.Hammer, HandState.Hammer, false, AimAction.None)]
    [TestCase(AimKind.None, HandState.Empty, false, AimAction.None)]
    [TestCase(AimKind.Assistant, HandState.Empty, false, AimAction.Interact)]
    [TestCase(AimKind.Assistant, HandState.Tongs, false, AimAction.Interact)]
    [TestCase(AimKind.Assistant, HandState.Hammer, false, AimAction.Interact)]
    [TestCase(AimKind.Assistant, HandState.Tongs | HandState.TongsMaterial | HandState.Hammer, true, AimAction.Interact)]   // 뜨거운 재료를 물고 있어도
    [TestCase(AimKind.Assistant, HandState.Hammer | HandState.PartStack, false, AimAction.None)]
    [TestCase(AimKind.Assistant, HandState.HandMaterial, false, AimAction.None)]
    [TestCase(AimKind.Assistant, HandState.Log, false, AimAction.None)]
    [TestCase(AimKind.Woodpile, HandState.Tongs | HandState.TongsMaterial, false, AimAction.PickLog)]   // 왼손 집게는 상관없음
    [TestCase(AimKind.Woodpile, HandState.Hammer, false, AimAction.None)]
    [TestCase(AimKind.Woodpile, HandState.Log, false, AimAction.ReturnLog)]
    [TestCase(AimKind.FallenLog, HandState.Tongs, false, AimAction.PickLog)]
    [TestCase(AimKind.Woodpile, HandState.LogStack, false, AimAction.ReturnLog)]
    [TestCase(AimKind.FallenLog, HandState.Log, false, AimAction.PickLog)]   // 두 번째부터 왼손바닥에 쌓음
    [TestCase(AimKind.FallenLog, HandState.LogStack, false, AimAction.PickLog)]
    [TestCase(AimKind.FallenLog, HandState.Log | HandState.Tongs, false, AimAction.None)]   // 왼손이 집게를 들면 하나까지
    [TestCase(AimKind.FallenLog, HandState.Log | HandState.PartStack, false, AimAction.None)]
    [TestCase(AimKind.Forge, HandState.LogStack, false, AimAction.AddFuel)]
    [TestCase(AimKind.Tongs, HandState.LogStack, false, AimAction.None)]
    [TestCase(AimKind.Hammer, HandState.LogStack, false, AimAction.None)]
    [TestCase(AimKind.Part, HandState.LogStack, false, AimAction.None)]
    [TestCase(AimKind.Assistant, HandState.LogStack, false, AimAction.None)]
    [TestCase(AimKind.Forge, HandState.Empty, false, AimAction.None)]
    [TestCase(AimKind.Forge, HandState.Log | HandState.Tongs, false, AimAction.AddFuel)]
    [TestCase(AimKind.Hammer, HandState.Log, false, AimAction.None)]   // 오른손이 장작을 듦
    [TestCase(AimKind.Material, HandState.Log, false, AimAction.None)]
    [TestCase(AimKind.Part, HandState.Empty, false, AimAction.PickPart)]
    [TestCase(AimKind.Part, HandState.Tongs, false, AimAction.PickPart)]   // 첫 파츠는 집게를 들어도 오른손으로
    [TestCase(AimKind.Part, HandState.Tongs | HandState.Part, false, AimAction.None)]   // 두 번째는 왼손이 빌 때까지 못 집음
    [TestCase(AimKind.Part, HandState.Part, false, AimAction.PickPart)]
    [TestCase(AimKind.Part, HandState.PartStack, false, AimAction.PickPart)]
    [TestCase(AimKind.Part, HandState.PartStack | HandState.Hammer, false, AimAction.None)]
    [TestCase(AimKind.Part, HandState.Hammer, false, AimAction.None)]
    [TestCase(AimKind.Part, HandState.Log, false, AimAction.None)]
    [TestCase(AimKind.Tongs, HandState.PartStack, false, AimAction.None)]   // 왼손이 파츠를 쌓아 듦
    [TestCase(AimKind.Tongs, HandState.Part, false, AimAction.PickTongs)]
    [TestCase(AimKind.Hammer, HandState.Part, false, AimAction.None)]
    [TestCase(AimKind.Assistant, HandState.Part, false, AimAction.None)]
    public void Decide(AimKind aimed, HandState hands, bool hot, AimAction expected) => Assert.AreEqual(expected, AimRules.Decide(aimed, hands, hot));

    [TestCase(HandState.Empty, false, AimAction.PickLog)]
    [TestCase(HandState.Log, true, AimAction.PickLog)]
    [TestCase(HandState.LogStack, true, AimAction.PickLog)]
    [TestCase(HandState.LogStack, false, AimAction.ReturnLog)]
    [TestCase(HandState.Log | HandState.Tongs, true, AimAction.ReturnLog)]   // 더 들 손이 없음
    public void Woodpile_PicksMoreOrReturns(HandState hands, bool more, AimAction expected) => Assert.AreEqual(expected, AimRules.Decide(AimKind.Woodpile, hands, false, moreLogs: more));

    [TestCase(HandState.Empty, AimAction.PickByHand)]
    [TestCase(HandState.Tongs, AimAction.PickByHand)]   // 왼손 빈 집게여도 오른손 맨손
    [TestCase(HandState.Hammer, AimAction.None)]
    [TestCase(HandState.Tongs | HandState.Hammer, AimAction.None)]
    [TestCase(HandState.HandMaterial, AimAction.None)]
    public void HiltedSword_OnlyByEmptyRightHand(HandState hands, AimAction expected) => Assert.AreEqual(expected, AimRules.Decide(AimKind.Material, hands, false, true));

    [Test]
    public void ItemOnItsStation_WinsOverTheStationBox_ButNotThroughAnother()
    {
        Assert.IsTrue(AimRules.ItemWins(1.2f, 1.0f, true), "놓인 작업대의 상자가 먼저 맞아도 재료");
        Assert.IsFalse(AimRules.ItemWins(1.2f, 1.0f, false), "다른 작업대 뒤의 재료는 가려짐");
        Assert.IsTrue(AimRules.ItemWins(0.8f, 1.0f, false));
    }
}
