using NUnit.Framework;
using UnityEngine;

public class ContractJudgeTests
{
    SwordContract _c;
    PartDefinition _a, _b;

    [SetUp]
    public void SetUp()
    {
        _a = ScriptableObject.CreateInstance<PartDefinition>();
        _b = ScriptableObject.CreateInstance<PartDefinition>();
        _c = ScriptableObject.CreateInstance<SwordContract>();
        _c.design = _a;   // 기본값: 연마 30/80, 담금질 1/3, 100G, 불만족 70%, 만족 명성 2, 보너스 30/30, 세트 1, 보석 40G·1
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_a); Object.DestroyImmediate(_b); Object.DestroyImmediate(_c);
    }

    SwordFacts F(int grind, int quench, PartDefinition design = null) => new SwordFacts { design = design ? design : _a, grindPercent = grind, quenches = quench };

    [Test]
    public void WrongDesign_OrBelowMinimum_IsRefused_WithAllReasons()
    {
        Assert.AreEqual(Refusal.WrongDesign, ContractJudge.Judge(_c, F(90, 3, _b)).refusal);
        Assert.AreEqual(Refusal.LowGrind, ContractJudge.Judge(_c, F(29, 3)).refusal, "최저 직전");
        Assert.AreEqual(Refusal.LowQuench, ContractJudge.Judge(_c, F(90, 0)).refusal);
        var r = ContractJudge.Judge(_c, F(0, 0, _b));
        Assert.AreEqual(Refusal.WrongDesign | Refusal.LowGrind | Refusal.LowQuench, r.refusal);
        Assert.AreEqual(0, r.Total);
        Assert.AreEqual(0, r.fame);
    }

    [Test]
    public void AtMinimum_IsUnsatisfied_ReducedPay_NoBonus()
    {
        var r = ContractJudge.Judge(_c, F(30, 1));
        Assert.AreEqual(Refusal.None, r.refusal);
        Assert.IsFalse(r.satisfied);
        Assert.AreEqual(70, r.basePay);
        Assert.AreEqual(70, r.Total);
        Assert.AreEqual(0, r.fame);
    }

    [Test]
    public void EachRequirement_GivesItsOwnBonus_BothMeansSatisfied()
    {
        var grindOnly = ContractJudge.Judge(_c, F(80, 1));
        Assert.IsFalse(grindOnly.satisfied);
        Assert.AreEqual(30, grindOnly.grindBonus);
        Assert.AreEqual(0, grindOnly.quenchBonus);
        var both = ContractJudge.Judge(_c, F(80, 3));
        Assert.IsTrue(both.satisfied);
        Assert.AreEqual(160, both.Total);
        Assert.AreEqual(2, both.fame);
    }

    [Test]
    public void MatchingConcepts_AddFame_GemAddsPayAndFame()
    {
        var f = F(80, 3);
        f.guard = PartConcept.C; f.handle = PartConcept.C; f.gem = true;
        var r = ContractJudge.Judge(_c, f);
        Assert.AreEqual(200, r.Total);
        Assert.AreEqual(4, r.fame);
        f.handle = PartConcept.D;
        Assert.AreEqual(3, ContractJudge.Judge(_c, f).fame, "콘셉트 다르면 세트 없음");
        f.guard = f.handle = PartConcept.None;
        Assert.AreEqual(3, ContractJudge.Judge(_c, f).fame, "분류 없음끼리는 세트 아님");
    }
}
