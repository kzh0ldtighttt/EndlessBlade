using NUnit.Framework;
using UnityEngine;

public class ContractJudgeTests
{
    SwordContract _terms;
    SwordOrder _o;
    PartDefinition _a, _b;

    [SetUp]
    public void SetUp()
    {
        _a = ScriptableObject.CreateInstance<PartDefinition>();
        _b = ScriptableObject.CreateInstance<PartDefinition>();
        _terms = ScriptableObject.CreateInstance<SwordContract>();   // 기본값: 100G, 보너스 10%/30%, 만족 명성 2, 보석 40G·1, 구간 120초씩, 시간 보너스 50%/20%, 소진 뒤 50%
        _o = new SwordOrder(_terms, _a, 30, 80, 1, 3);
        _o.Tick(240f);   // 3구간: 시간 보너스도 감액도 없음
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_a); Object.DestroyImmediate(_b); Object.DestroyImmediate(_terms);
    }

    SwordFacts F(int grind, int quench, PartDefinition design = null) => new SwordFacts { design = design ? design : _a, grindPercent = grind, quenches = quench };

    [Test]
    public void WrongDesign_OrBelowMinimum_IsRefused_WithAllReasons()
    {
        Assert.AreEqual(Refusal.WrongDesign, ContractJudge.Judge(_o, F(90, 3, _b)).refusal);
        Assert.AreEqual(Refusal.LowGrind, ContractJudge.Judge(_o, F(29, 3)).refusal, "최소 직전");
        Assert.AreEqual(Refusal.LowQuench, ContractJudge.Judge(_o, F(90, 0)).refusal);
        var r = ContractJudge.Judge(_o, F(0, 0, _b));
        Assert.AreEqual(Refusal.WrongDesign | Refusal.LowGrind | Refusal.LowQuench, r.refusal);
        Assert.AreEqual(0, r.Total);
        Assert.AreEqual(0, r.fame);
    }

    [TestCase(30, 1, 10, 10, 0)]
    [TestCase(79, 2, 10, 10, 0)]   // 목표 직전
    [TestCase(80, 1, 30, 10, 0)]
    [TestCase(30, 3, 10, 30, 0)]
    [TestCase(80, 3, 30, 30, 2)]
    public void FullBasePay_AndEachItemHasItsOwnLowOrHighBonus(int grind, int quench, int grindBonus, int quenchBonus, int fame)
    {
        var r = ContractJudge.Judge(_o, F(grind, quench));
        Assert.AreEqual(Refusal.None, r.refusal);
        Assert.AreEqual(100, r.basePay);
        Assert.AreEqual(grindBonus, r.grindBonus);
        Assert.AreEqual(quenchBonus, r.quenchBonus);
        Assert.AreEqual(100 + grindBonus + quenchBonus, r.Total);
        Assert.AreEqual(fame, r.fame);
    }

    [Test]
    public void Gem_AddsPayAndFame()
    {
        var f = F(80, 3);
        f.gem = true;
        var r = ContractJudge.Judge(_o, f);
        Assert.AreEqual(200, r.Total);
        Assert.AreEqual(3, r.fame);
    }

    [TestCase(0f, 0, 100, 50)]
    [TestCase(119.9f, 0, 100, 50)]
    [TestCase(120f, 1, 100, 20)]
    [TestCase(239.9f, 1, 100, 20)]
    [TestCase(240f, 2, 100, 0)]
    [TestCase(359.9f, 2, 100, 0)]
    [TestCase(360f, 3, 50, 0)]
    [TestCase(9999f, 3, 50, 0)]
    public void Time_ChangesOnlyBasePayAndTimeBonus(float seconds, int section, int basePay, int timeBonus)
    {
        var o = new SwordOrder(_terms, _a, 30, 80, 1, 3);
        o.Tick(seconds);
        var f = F(80, 3);
        f.gem = true;
        var r = ContractJudge.Judge(o, f);
        Assert.AreEqual(section, o.Section);
        Assert.AreEqual(Refusal.None, r.refusal);
        Assert.AreEqual(basePay, r.basePay);
        Assert.AreEqual(timeBonus, r.timeBonus);
        Assert.AreEqual(30, r.grindBonus);
        Assert.AreEqual(30, r.quenchBonus);
        Assert.AreEqual(40, r.gemPay);
        Assert.AreEqual(basePay + timeBonus + 100, r.Total);
        Assert.AreEqual(3, r.fame);
    }

    [Test]
    public void Bar_EmptiesSectionBySection_AndNextOrderStartsFull()
    {
        var o = new SwordOrder(_terms, _a, 30, 80, 1, 3);
        o.Tick(60f);
        Assert.AreEqual(0.5f, o.Left(0), 1e-4f);
        o.Tick(60f);
        Assert.AreEqual(0f, o.Left(0));
        Assert.AreEqual(1f, o.Left(1));
        o.Tick(240f);
        Assert.AreEqual(0f, o.Left(2));
        var next = SwordOrder.Draw(_terms, new[] { _a }, 3, new System.Random(1));
        Assert.AreEqual(0, next.Section);
        for (int i = 0; i < SwordOrder.Sections; i++) Assert.AreEqual(1f, next.Left(i));
    }

    [Test]
    public void Draw_StaysInRange_GoalAboveMinimum_AndLeavesTermsAlone()
    {
        string before = JsonUtility.ToJson(_terms);
        var designs = new[] { _a, _b };
        var rng = new System.Random(1);
        bool sawA = false, sawB = false;
        for (int i = 0; i < 2000; i++)
        {
            var o = SwordOrder.Draw(_terms, designs, 3, rng);
            sawA |= o.design == _a; sawB |= o.design == _b;
            Assert.That(o.minGrind, Is.InRange(_terms.minGrind.x, _terms.minGrind.y));
            Assert.That(o.goalGrind, Is.GreaterThan(o.minGrind).And.LessThanOrEqualTo(100));
            Assert.That(o.minQuench, Is.InRange(1, 2));
            Assert.That(o.goalQuench, Is.GreaterThan(o.minQuench).And.LessThanOrEqualTo(3));
        }
        Assert.IsTrue(sawA && sawB);
        Assert.AreEqual(before, JsonUtility.ToJson(_terms));
    }
}
