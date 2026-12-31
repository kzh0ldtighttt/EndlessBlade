using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ForgingSessionTests
{
    static ForgingSession New(int seed = 1) => new ForgingSession(10, 30, 5, 10, 60f, 0.25f, 1.5f, 3f, new System.Random(seed));

    static void Do(ForgingSession s, ForgeTarget t)
    {
        Assert.IsTrue(s.TryBegin(t), t + " 시작");
        s.Finish();
    }

    /// <summary>불에 닿은 채 끝까지 달군다.</summary>
    static void HeatUp(ForgingSession s)
    {
        Assert.AreEqual(ForgeTarget.None, s.Next, "달구기 전엔 다른 행동 없음");
        int n = 0;
        do s.Tick(0.1f, inFire: true); while (s.Heat < 1f && ++n < 100);
        Assert.AreEqual(1f, s.Heat);
    }

    static ForgingSession ReadyToStrike()
    {
        var s = New();
        Do(s, ForgeTarget.Tongs); Do(s, ForgeTarget.Ore);
        HeatUp(s);
        Do(s, ForgeTarget.Anvil);
        Assert.AreEqual(ForgeTarget.Ore, s.Next);
        return s;
    }

    [Test]
    public void TargetHits_AreDrawnOncePerPhaseWithinBothEnds()
    {
        bool saw10 = false, saw30 = false, saw5 = false, saw10s = false;
        for (int seed = 0; seed < 2000; seed++)
        {
            var s = New(seed);
            Assert.That(s.LengthHits, Is.InRange(10, 30));
            Assert.That(s.ShapeHits, Is.InRange(5, 10));
            Assert.AreEqual(s.LengthHits + s.ShapeHits, s.TargetHits);
            saw10 |= s.LengthHits == 10; saw30 |= s.LengthHits == 30; saw5 |= s.ShapeHits == 5; saw10s |= s.ShapeHits == 10;
        }
        Assert.IsTrue(saw10 && saw30 && saw5 && saw10s, "양 끝 포함");
    }

    [Test]
    public void WrongOrderTouches_AreIgnored()
    {
        var s = New();
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Anvil));
        Assert.IsTrue(s.TryBegin(ForgeTarget.Tongs));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Tongs), "움직이는 중 같은 대상 다시 눌러도 무시");
    }

    [Test]
    public void LiftFromAnvil_KeepsProgress_AndAsksToPlaceAgain()
    {
        var s = ReadyToStrike();
        for (int i = 0; i < 3; i++) { s.TryBegin(ForgeTarget.Ore); s.RegisterHit(); s.Finish(); }
        s.Lift();
        Assert.IsFalse(s.OreOnAnvil);
        Assert.AreEqual(3, s.Hits);
        Assert.AreEqual(ForgeTarget.Anvil, s.Next, "다시 모루에 올려야 타격");
        Do(s, ForgeTarget.Anvil);
        Assert.AreEqual(ForgeTarget.Ore, s.Next);
        s.Tick(46f);
        s.Lift();
        s.Tick(0.01f, inFire: true);
        Assert.IsTrue(s.NeedsFire, "하한을 넘기 전에 빼면 다시 불로");
        Assert.AreEqual(ForgeTarget.None, s.Next);
        Assert.AreEqual(3, s.Hits);
    }

    static void Shape(ForgingSession s)
    {
        for (int i = 0; i < s.TargetHits; i++) { s.TryBegin(ForgeTarget.Ore); s.RegisterHit(); s.Finish(); }
    }

    /// <summary>담금질 회차: 끝까지 재가열 → 모루 → 추가 타격 10회 → 담금질 준비 완료.</summary>
    static void Temper(ForgingSession s)
    {
        int n = 0;
        do s.Tick(0.1f, inFire: true); while (s.Heat < 1f && ++n < 100);
        Assert.AreEqual(ForgeStep.ToAnvil, s.Step, "다 달구면 모루에서 추가 타격");
        Do(s, ForgeTarget.Anvil);
        for (int i = 0; i < 10; i++)
        {
            Assert.IsFalse(s.QuenchReady);
            Assert.IsTrue(s.TryBegin(ForgeTarget.Ore)); s.RegisterHit(); s.Finish();
        }
        Assert.IsTrue(s.QuenchReady);
        Assert.AreEqual(10, s.TemperHits);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "11번째 타격은 시작 안 됨");
        Assert.AreEqual(ForgeTarget.Quench, s.Next, "10회면 담금질 준비 완료");
    }

    static void Quench(ForgingSession s)
    {
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench)); s.BeginQuench(); s.Tick(3f); s.Finish();
    }

    [Test]
    public void AfterShaping_ReheatQuench_RaisesDurabilityOnce_ThenGrindOrBench()
    {
        var s = ReadyToStrike();
        Shape(s);
        Assert.AreEqual(ForgeStep.ToForge, s.Step, "1차 끝 → 화로로");
        Assert.IsTrue(s.NeedsFire, "형태 완성 뒤엔 가열부터");
        Assert.IsFalse(s.CanComplete);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Complete));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Quench), "가열 없이 담금질 안 됨");
        s.Tick(61f);
        Assert.AreEqual(0f, s.Heat, "완성 직후 화로 밖에 둔 칼날은 맨손으로 집을 수 있게 식음");
        s.Tick(0.3f, inFire: true);
        Assert.Greater(s.Heat, 0f);
        s.Tick(61f);
        Assert.AreEqual(0f, s.Heat, "부분 재가열 후에도 식음");
        s.Lift();
        Temper(s);
        Assert.AreEqual(ForgeStep.ToQuench, s.Step, "추가 타격을 마치면 담금질");
        Assert.AreEqual(0, s.Durability);
        Assert.AreEqual(s.TargetHits, s.Hits, "추가 타격은 형태 타수에 안 들어감");
        s.Lift();
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench));
        s.BeginQuench();
        s.Tick(3f);
        s.Finish();
        Assert.AreEqual(1, s.Durability, "담금질을 마치면 내구도 +1");
        Assert.AreEqual(ForgeStep.ToGrind, s.Step, "담금질 뒤엔 연마대로(모루 아님)");
        Assert.AreEqual(ForgeTarget.Grind, s.Next);
        Assert.IsFalse(s.CanComplete, "연마 전엔 진열대에 놓아도 완료 아님");
        Assert.IsFalse(s.TryBegin(ForgeTarget.Complete));
        s.Finish();
        Assert.AreEqual(1, s.Durability, "끝난 뒤 다시 불러도 한 번만");
        Assert.IsTrue(s.TryBegin(ForgeTarget.Grind));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Grind), "올리는 동작 중 중복 입력 막힘");
        s.Finish();
        Assert.AreEqual(ForgeStep.Grinding, s.Step, "연마대에 올리면 3차 작업");
        Assert.IsFalse(s.IsDone, "올린 것만으로 완료가 아님");
        Assert.AreEqual(1, s.Durability);
        Assert.AreEqual(s.TargetHits, s.Hits, "형태 타수는 그대로");
        Assert.IsTrue(s.SetGrind(0.4f));
        Assert.AreEqual(0.4f, s.Grind, 1e-6f);
        Assert.AreEqual(ForgeStep.Grinding, s.Step, "덜 갈리면 연마 중");
        s.Lift();
        Assert.IsFalse(s.OnGrinder, "집게에 문 채 연마대를 떠남");
        Assert.IsFalse(s.SetGrind(0.9f), "연마대를 떠난 칼날은 연마 없음");
        Assert.AreEqual(ForgeTarget.Grind, s.Next, "다시 들어와 이어서 연마");
        Do(s, ForgeTarget.Grind);
        Assert.AreEqual(0.4f, s.Grind, 1e-6f, "연마율 유지");
        s.SetGrind(0.2f);
        Assert.AreEqual(0.4f, s.Grind, 1e-6f, "연마율은 줄지 않음");
        s.SetGrind(1f);
        Assert.AreEqual(ForgeStep.Ground, s.Step, "100%면 연마 완료");
        Assert.AreEqual(ForgeTarget.None, s.Next, "연마 완료 뒤엔 연마대 작업 없음");
        Assert.IsFalse(s.CanComplete, "연마대 위에서는 진열대 완료 없음");
        s.Lift();
        Assert.IsTrue(s.CanComplete);
        Assert.AreEqual(1f, s.Grind, "회수 뒤에도 연마율 유지");
        Assert.AreEqual(1f, s.QuenchProgress, "담금질 진행도 유지");
        Do(s, ForgeTarget.Complete);
        Assert.AreEqual(ForgeStep.Done, s.Step);
        Assert.IsTrue(s.IsDone);
    }

    [Test]
    public void AfterQuench_BenchDoesNotComplete_UntilGround()
    {
        var s = ReadyToStrike();
        Shape(s);
        s.Lift();
        Temper(s);
        s.Lift();
        Quench(s);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Complete), "담금질만 한 칼날은 놓아도 완료 아님");
        Do(s, ForgeTarget.Grind);
        s.SetGrind(0.5f);
        s.Lift();
        Assert.IsFalse(s.TryBegin(ForgeTarget.Complete), "덜 간 칼날도 완료 아님");
        Do(s, ForgeTarget.Grind);
        s.SetGrind(1f);
        s.Lift();
        Do(s, ForgeTarget.Complete);
        Assert.AreEqual(ForgeStep.Done, s.Step);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Grind), "완료한 뒤엔 연마대 없음");
    }

    [Test]
    public void Assemble_AllowedAfterQuench_AtZeroGrind_AndKeepsGrind()
    {
        var s = ReadyToStrike();
        Shape(s);
        Assert.IsFalse(s.CanAssemble, "담금질 전엔 조립 불가");
        s.Lift();
        Temper(s);
        s.Lift();
        Quench(s);
        Assert.IsTrue(s.CanAssemble, "연마 0%여도 담금질 뒤 조립 가능");
        s.Tick(0.1f, inFire: true);
        Assert.IsFalse(s.CanAssemble, "다시 달군 칼날은 조립 불가");
        int n = 0;
        do s.Tick(1f); while (s.Heat > 0f && ++n < 200);
        Assert.IsTrue(s.CanAssemble, "식으면 다시 조립 가능");
        Assert.IsFalse(s.CanComplete, "조립 가능과 연마 완료는 별개");
        Assert.AreEqual(0f, s.Grind);
        Do(s, ForgeTarget.Grind);
        Assert.IsFalse(s.CanAssemble, "연마대 위에선 조립 불가");
        s.SetGrind(0.4f);
        s.Lift();
        Assert.IsTrue(s.CanAssemble);
        Assert.AreEqual(0.4f, s.Grind, 1e-4f);
    }

    [Test]
    public void SectionNear_FollowsCurvedRoot_NotBoundsCenter()
    {
        // 뿌리(z 0)는 x 0.05~0.09, 칼끝 쪽(z 1)은 x -0.1~0.1: 외곽 상자 가운데 x 0은 뿌리 단면 밖
        var pts = new[] { new Vector3(0.05f, -0.003f, 0f), new Vector3(0.09f, 0.003f, 0.01f), new Vector3(-0.1f, 0f, 1f), new Vector3(0.1f, 0f, 1f) };
        Assert.IsTrue(OreShapes.SectionNear(pts, 0.005f, 0.02f, out var c, out float t));
        Assert.AreEqual(0.07f, c.x, 1e-4f);
        Assert.AreEqual(0f, c.y, 1e-4f);
        Assert.AreEqual(0.006f, t, 1e-4f);
        Assert.IsFalse(OreShapes.SectionNear(pts, 0.5f, 0.02f, out _, out _), "점이 없으면 false");
    }

    [Test]
    public void Quench_CoolsOnlyInOil_AndLiftOutOnlyWhenCold()
    {
        var s = ReadyToStrike();
        Shape(s);
        s.Lift();
        Temper(s);
        s.Lift();
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Quench), "담금질 중 중복 입력 막힘");
        s.BeginQuench();
        s.Tick(0.25f, shapeReady: false);
        Assert.AreEqual(1f, s.Heat, "변형이 끝나기 전엔 냉각 시작 안 함");
        s.Tick(1.5f);
        Assert.AreEqual(0.5f, s.Heat, 1e-4f, "3초 동안 선형으로 식음");
        s.Finish();
        Assert.IsTrue(s.Busy, "다 식기 전에 꺼내지 않음");
        s.Tick(1.5f);
        s.Finish();
        Assert.AreEqual(ForgeStep.ToGrind, s.Step);
        Assert.AreEqual(0f, s.Heat);
    }

    [Test]
    public void TemperCycle_CooledReadyNeedsOnlyReheat_GrindFromOne_CapAtThree()
    {
        var s = ReadyToStrike();
        Shape(s);
        s.Lift();
        Assert.IsFalse(s.TryBegin(ForgeTarget.Grind), "담금질 전엔 연마 없음");
        Temper(s);
        s.Lift();
        s.Tick(60f);
        Assert.IsTrue(s.NeedsReheat, "준비 완료 뒤 식으면 재가열");
        Assert.IsFalse(s.TryBegin(ForgeTarget.Quench), "식은 칼날은 담금질 막힘");
        Assert.AreEqual(10, s.TemperHits, "10회 완료는 유지");
        s.Tick(0.5f, inFire: true);
        Assert.IsFalse(s.NeedsReheat);
        Assert.AreEqual(ForgeTarget.Quench, s.Next, "재가열만으로 담금질 가능");
        Quench(s);
        Assert.AreEqual(1, s.Durability);
        Assert.AreEqual(0, s.TemperHits, "담금질하면 다음 회차 타격은 처음부터");
        Assert.AreEqual(ForgeTarget.Grind, s.Next, "1회부터 연마 가능");
        for (int k = 2; k <= 3; k++)
        {
            Temper(s);
            s.Lift();
            Quench(s);
            Assert.AreEqual(k, s.Durability);
        }
        s.Tick(2f, inFire: true);
        Assert.AreEqual(0f, s.Heat, "3회 뒤엔 더 달구지 않음");
        Assert.AreEqual(3, s.Durability, "최대 3회");
        Assert.AreEqual(ForgeTarget.Grind, s.Next);
    }

    [Test]
    public void StageDone_OnlyOnFinishingHitOrFullGrind_UntilLifted()
    {
        var s = ReadyToStrike();
        for (int i = 0; i < s.TargetHits; i++)
        {
            Assert.IsFalse(s.StageDone, "마지막 타격 전엔 모루에 둠");
            s.TryBegin(ForgeTarget.Ore); s.RegisterHit(); s.Finish();
        }
        Assert.IsTrue(s.StageDone, "칼날 형태 완성");
        s.Lift();
        Assert.IsFalse(s.StageDone, "들면 꺼져 회수는 한 번");
        Temper(s);
        Assert.IsTrue(s.StageDone, "담금질 준비 완료");
        s.Lift();
        Quench(s);
        Assert.IsFalse(s.StageDone, "담금질 통은 자동 종료 대상이 아님");
        Do(s, ForgeTarget.Grind);
        s.SetGrind(0.99f);
        Assert.IsFalse(s.StageDone);
        s.SetGrind(1f);
        Assert.IsTrue(s.StageDone, "연마 100%");
        s.Lift();
        Assert.IsFalse(s.StageDone);
    }

    [Test]
    public void AfterGrindStarts_NoMoreTempering()
    {
        var s = ReadyToStrike();
        Shape(s);
        s.Lift();
        Temper(s);
        s.Lift();
        Quench(s);
        Do(s, ForgeTarget.Grind);
        s.SetGrind(0.3f);
        s.Lift();
        s.Tick(2f, inFire: true);
        Assert.AreEqual(0f, s.Heat, "연마를 시작한 칼날은 더 달구지 않음");
        Assert.AreEqual(ForgeTarget.Grind, s.Next);
    }

    [Test]
    public void ToolsReady_SkipsToolStep_ForNextOre()
    {
        var s = New();
        s.ToolsReady();
        Assert.AreEqual(ForgeTarget.Ore, s.Next);
        Assert.IsTrue(s.Pristine);
    }

    [Test]
    public void EachStrike_CountsOnce_AndStopsAtTarget()
    {
        var s = ReadyToStrike();
        for (int i = 0; i < s.TargetHits; i++)
        {
            Assert.IsTrue(s.TryBegin(ForgeTarget.Ore));
            Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "타격 애니메이션 중 입력 제외");
            Assert.IsTrue(s.RegisterHit());
            Assert.IsFalse(s.RegisterHit(), "한 번의 타격은 한 번만 집계");
            s.Finish();
        }
        Assert.AreEqual(s.TargetHits, s.Hits);
        Assert.IsTrue(s.IsShaped);
        Assert.AreEqual(2f, s.Form);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "형태 완성 뒤엔 가열부터(바로 타격 없음)");
        Assert.IsFalse(s.RegisterHit());
    }

    [Test]
    public void Cooling_BlocksStrikeAfterAbout45s_AndReheatKeepsProgress()
    {
        var s = ReadyToStrike();
        for (int i = 0; i < 3; i++) { s.TryBegin(ForgeTarget.Ore); s.RegisterHit(); s.Finish(); }
        int target = s.TargetHits;
        s.Tick(44f);
        Assert.AreEqual(ForgeTarget.Ore, s.Next, "44초는 아직 타격 가능");
        s.Tick(1.1f);
        Assert.IsTrue(s.NeedsReheat);
        Assert.IsTrue(s.NeedsFire);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "식으면 타격 막힘");
        Assert.IsTrue(s.OreOnAnvil);
        s.Lift();
        Assert.IsFalse(s.OreOnAnvil);
        HeatUp(s);
        Assert.AreEqual(3, s.Hits);
        Assert.AreEqual(target, s.TargetHits);
        Assert.AreEqual(ForgeTarget.Anvil, s.Next, "재가열 후 모루 → 원석 순서");
        Do(s, ForgeTarget.Anvil);
        Assert.AreEqual(ForgeTarget.Ore, s.Next);
    }

    [Test]
    public void ColdWhileHolding_GoesBackToForge()
    {
        var s = New();
        Do(s, ForgeTarget.Tongs); Do(s, ForgeTarget.Ore);
        HeatUp(s);
        s.Tick(46f);
        Assert.IsTrue(s.NeedsFire);
        HeatUp(s);
        Assert.AreEqual(ForgeTarget.Anvil, s.Next);
    }

    [Test]
    public void Heat_RisesOnlyInFire_AndCoolsAsSoonAsPulledOut()
    {
        var s = New();
        Do(s, ForgeTarget.Tongs); Do(s, ForgeTarget.Ore);
        s.Tick(1f);
        Assert.AreEqual(0f, s.Heat, "불 밖에서는 달궈지지 않음");
        s.Tick(0.75f, inFire: true);
        Assert.AreEqual(0.5f, s.Heat, 1e-4f);
        Assert.AreEqual(ForgeTarget.Anvil, s.Next, "타격 하한을 넘으면 모루로");
        s.Tick(6f);
        Assert.AreEqual(0.4f, s.Heat, 1e-4f, "빼면 바로 식음");
    }

    [Test]
    public void EdgePoint_BitesNearSide_WithLocalThickness()
    {
        var box = new Vector3[8];
        for (int i = 0; i < 8; i++) box[i] = new Vector3((i & 1) == 0 ? -0.1f : 0.1f, (i & 2) == 0 ? 0f : 0.06f, (i & 4) == 0 ? -0.01f : 0.01f);
        float thickness = 0f;
        var p = OreShapes.EdgePoint(box, new Vector3(0f, 0.03f, 0f), Vector3.right, 0.005f, 0.02f, ref thickness);
        Assert.AreEqual(-0.095f, p.x, 1e-4f, "왼쪽에서 다가오면 왼쪽 가장자리 안쪽");
        Assert.AreEqual(0.03f, p.y, 1e-4f);
        Assert.AreEqual(0.06f, thickness, 1e-4f);
    }

    [TestCase(0.5f, true)]
    [TestCase(1f, true)]
    [TestCase(1.01f, false)]
    public void BonusWindow_CountsOnceWithinTime(float after, bool expected)
    {
        var w = new BonusWindow();
        Assert.IsFalse(w.Claim(0f, 1f), "표시가 뜨기 전");
        w.Open(10f);
        Assert.AreEqual(expected, w.Claim(10f + after, 1f));
        Assert.IsFalse(w.Claim(10f + after, 1f), "같은 표시는 한 번만");
    }

    [Test]
    public void BonusHit_CutsTwo_AndFinishesOnce()
    {
        var s = new ForgingSession(2, 2, 1, 1, 30f, 0.25f, 3f, 3f, new System.Random(1));
        void Do(ForgeTarget t) { Assert.IsTrue(s.TryBegin(t)); s.Finish(); }
        void Hit(int count) { Assert.IsTrue(s.TryBegin(ForgeTarget.Ore)); Assert.IsTrue(s.RegisterHit(count)); Assert.IsFalse(s.RegisterHit(count), "한 동작에 한 번"); s.Finish(); }
        Do(ForgeTarget.Tongs); Do(ForgeTarget.Ore); s.Tick(3f, true); Do(ForgeTarget.Anvil);
        Hit(2);
        Assert.AreEqual(2, s.Hits);
        Hit(2);   // 남은 1회에 보너스
        Assert.AreEqual(3, s.Hits, "목표를 넘지 않음");
        Assert.AreEqual(2f, s.Form);
        Assert.AreEqual(ForgeStep.ToForge, s.Step, "완료 전환은 한 번");
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "완성 뒤 추가 타격 없음");
        Assert.IsFalse(s.RegisterHit(2));
        Assert.AreEqual(3, s.Hits);
    }

    [Test]
    public void BonusHit_TwoAndHalf_AddsExactly()
    {
        ForgingSession New()
        {
            var s = new ForgingSession(4, 4, 6, 6, 30f, 0.25f, 3f, 3f, new System.Random(1), 2);
            void Do(ForgeTarget t) { Assert.IsTrue(s.TryBegin(t)); s.Finish(); }
            Do(ForgeTarget.Tongs); Do(ForgeTarget.Ore); s.Tick(3f, true); Do(ForgeTarget.Anvil);
            return s;
        }
        void Hit(ForgingSession s, float count) { Assert.IsTrue(s.TryBegin(ForgeTarget.Ore)); Assert.IsTrue(s.RegisterHit(count)); s.Finish(); }
        var bonus = New();
        var normal = New();
        Hit(bonus, 2.5f);
        Assert.AreEqual(2.5f / 4f, bonus.Form);
        Hit(bonus, 2.5f);   // 길이 4타 경계를 넘어 1타가 형태 다듬기로
        for (int i = 0; i < 5; i++) Hit(normal, 1f);
        Assert.AreEqual(5f, bonus.Hits);
        Assert.AreEqual(normal.Hits, bonus.Hits, "보너스 둘 = 일반 다섯");
        Assert.AreEqual(1f + 1f / 6f, bonus.Form, 1e-6f);
        Hit(bonus, 2.5f); Hit(bonus, 2f);
        Assert.IsFalse(bonus.IsShaped, "9.5 / 10");
        Hit(bonus, 2.5f);
        Assert.AreEqual(10f, bonus.Hits, "목표에서 멈춤");
        Assert.AreEqual(2f, bonus.Form);
        bonus.Tick(3f, true);
        Assert.IsTrue(bonus.TryBegin(ForgeTarget.Anvil)); bonus.Finish();
        Hit(bonus, 2.5f);
        Assert.AreEqual(2.5f, bonus.TemperHits, "담금질 준비도 보너스만큼");
        Assert.AreEqual(0.25f, bonus.WorkProgress, 1e-6f);
    }

    [Test]
    public void WalkPlan_SideSeen_MatchesViewer()
    {
        var toViewer = Vector2.down;   // 보는 사람이 -z에서 +z를 봄
        Assert.AreEqual(WalkSide.Front, WalkPlan.SideSeen(Vector2.down, toViewer));
        Assert.AreEqual(WalkSide.Back, WalkPlan.SideSeen(Vector2.up, toViewer));
        Assert.AreEqual(WalkSide.Right, WalkPlan.SideSeen(Vector2.right, toViewer));
        Assert.AreEqual(WalkSide.Left, WalkPlan.SideSeen(Vector2.left, toViewer));
    }

    [Test]
    public void WalkPlan_Diagonal_AndCardFacing()
    {
        var toViewer = Vector2.down;
        var diag = new Vector2(0.5f, -0.8f);   // 보는 쪽(아래)으로 오는 대각선 → 가장 가까운 앞 그림
        Assert.AreEqual(WalkSide.Front, WalkPlan.SideSeen(diag, toViewer));
        Assert.AreEqual(diag.normalized, WalkPlan.FrontFacing(diag, toViewer, WalkSide.Front), "앞·뒤는 걷는 방향");
        Assert.AreEqual(Vector2.up, WalkPlan.FrontFacing(Vector2.up, toViewer, WalkSide.Back), "뒤로 걸으면 앞면이 멀어지는 쪽(보는 쪽엔 뒷면)");
        var side = WalkPlan.FrontFacing(Vector2.right, toViewer, WalkSide.Right);
        Assert.AreEqual(Vector2.down, side, "옆걸음은 걷는 방향에 수직인 보는 쪽");
    }

    [Test]
    public void WanderSchedule_AlternatesRandomly_StopsNearPlayer_WithHysteresis()
    {
        var s = new WanderSchedule(new Vector2(1f, 2f), new Vector2(3f, 4f), 1.2f, 1.6f, new System.Random(5));
        Assert.IsFalse(s.Walking, "대기로 시작");
        float t = 0f;
        while (!s.Walking) { s.Tick(0.1f, 5f); t += 0.1f; }
        Assert.That(t, Is.InRange(2.95f, 4.05f), "대기 시간 3~4초");
        t = 0f;
        while (s.Walking) { s.Tick(0.1f, 5f); t += 0.1f; }
        Assert.That(t, Is.InRange(0.95f, 2.05f), "걷기 시간 1~2초");
        while (!s.Walking) s.Tick(0.1f, 5f);
        s.Tick(0.1f, 1.1f);
        Assert.IsTrue(s.PlayerNear && !s.Walking, "가까이 오면 걷던 중에도 멈춤");
        for (int i = 0; i < 200; i++) s.Tick(0.1f, 1.4f);
        Assert.IsTrue(s.PlayerNear && !s.Walking, "진입·해제 사이 거리에선 계속 대기(시간이 지나도)");
        s.Tick(0.1f, 1.7f);
        Assert.IsTrue(!s.PlayerNear && s.Walking, "멀어지면 걷기 재개");
        s.Tick(0.1f, 1.4f);
        Assert.IsTrue(s.Walking, "해제 뒤엔 near(1.2) 안으로 와야 다시 멈춤");
        for (int i = 0; i < 100; i++) s.Tick(0f, 5f);
        Assert.IsTrue(s.Walking, "시간을 주지 않으면 도착할 때까지 계속 걸음");
        s.Rest();
        s.Walk();
        Assert.IsTrue(s.Walking, "비켜나야 하면 쉬는 시간을 기다리지 않음");
    }

    [Test]
    public void OreShapes_SitOnFloor_AndEndAtBladeShape()
    {
        var bladePts = new Vector3[400];
        for (int i = 0; i < bladePts.Length; i++)
        {
            float u = i / 399f;
            bladePts[i] = new Vector3((i % 2 == 0 ? -1f : 1f) * 0.05f * (1f - u * u), (i % 4 < 2 ? 0f : 0.02f) + 0.01f, (u - 0.5f));
        }
        var profile = BladeProfile.Measure(bladePts, 16);
        var rock = new Vector3[200];
        for (int i = 0; i < rock.Length; i++)
        {
            float angle = i * 2.399963f;
            float y = 2f * i / (rock.Length - 1) - 1f;
            float r = Mathf.Sqrt(1f - y * y);
            rock[i] = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r) * 0.07f;
        }
        var keys = OreShapes.BuildKeys(rock, new Vector3(0.16f, 0.03f, 0.2f), new Vector3(0.1f, 0.03f, 0.7f), profile);
        var work = new Vector3[rock.Length];
        for (float p = 0f; p <= 1f; p += 0.05f)
            Assert.AreEqual(profile.Floor, OreShapes.Evaluate(keys, p, profile.Floor, work).min.y, 1e-5f, "바닥면이 모루에 닿음 p=" + p);
        var end = OreShapes.Evaluate(keys, 1f, profile.Floor, work);
        Assert.AreEqual(1f, end.size.z, 0.05f, "마지막 형태 길이 = 칼날 길이");
        Assert.LessOrEqual(end.size.x, 0.1f + 1e-4f);
    }

    [Test]
    public void OreShapes_RoughThenTipThenBody()
    {
        var bladePts = new Vector3[400];
        for (int i = 0; i < bladePts.Length; i++)
        {
            float u = i / 399f;
            bladePts[i] = new Vector3((i % 2 == 0 ? -1f : 1f) * 0.05f * (1f - u * u), (i % 4 < 2 ? 0f : 0.02f) + 0.01f, (u - 0.5f));
        }
        var profile = BladeProfile.Measure(bladePts, 16);
        var rock = new Vector3[200];
        for (int i = 0; i < rock.Length; i++)
        {
            float angle = i * 2.399963f;
            float y = 2f * i / (rock.Length - 1) - 1f;
            float r = Mathf.Sqrt(1f - y * y);
            rock[i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, y) * 0.07f;   // 길이(z) 방향으로 고르게
        }
        var keys = OreShapes.BuildKeys(rock, new Vector3(0.16f, 0.03f, 0.2f), new Vector3(0.1f, 0.03f, 0.7f), profile, out var u01);
        var timing = ForgeTiming.Default;
        var work = new Vector3[rock.Length];
        var start = OreShapes.Evaluate(keys, u01, 0f, timing, profile.Floor, work);
        var early = OreShapes.Evaluate(keys, u01, 1f / 30f, timing, profile.Floor, work);   // 길이 가공 첫 타격(최소 30타)
        Assert.Greater(early.size.y, start.size.y * 0.8f, "첫 타격 뒤에도 두께 대부분 유지");
        Assert.Less(early.size.z, start.size.z * 1.3f, "첫 타격 뒤 길이도 조금만 늘어남");
        var rough = OreShapes.Evaluate(keys, u01, timing.roughEnd, timing, profile.Floor, work);
        var tipped = OreShapes.Evaluate(keys, u01, timing.tipEnd, timing, profile.Floor, new Vector3[rock.Length]);
        Assert.AreEqual(rough.size.z, tipped.size.z, 1e-4f, "칼끝 잡는 동안 길이는 그대로");
        const int hits = 30;   // 초반·후반: 타격마다 길이가 늘고, 한 타격에 몰리지 않음(그 구간 평균의 1.5배 이하)
        int roughHits = Mathf.FloorToInt(timing.roughEnd * hits);
        float prev = start.size.z, roughMost = 0f;
        for (int h = 1; h <= roughHits; h++)
        {
            float len = OreShapes.Evaluate(keys, u01, (float)h / hits, timing, profile.Floor, work).size.z;
            roughMost = Mathf.Max(roughMost, len - prev);
            prev = len;
        }
        Assert.LessOrEqual(roughMost, 1.5f * (rough.size.z - start.size.z) / (timing.roughEnd * hits), "초반 한 타격의 길이 변화가 초반 평균의 1.5배 이하");
        int first = Mathf.CeilToInt(timing.tipEnd * hits);
        float last = tipped.size.z, most = 0f;
        for (int h = first + 1; h <= hits; h++)
        {
            float len = OreShapes.Evaluate(keys, u01, (float)h / hits, timing, profile.Floor, work).size.z;
            Assert.Greater(len, last, "타격 " + h + "에서 길이가 늘어남");
            most = Mathf.Max(most, len - last);
            last = len;
        }
        Assert.LessOrEqual(most, 1.5f * (last - tipped.size.z) / (hits - first), "한 타격의 길이 변화가 후반 평균의 1.5배 이하");
        float tipWidth = 0f, bodyWidth = 0f;
        var tipPts = new Vector3[rock.Length];
        OreShapes.Evaluate(keys, u01, timing.tipEnd, timing, profile.Floor, tipPts);
        for (int i = 0; i < tipPts.Length; i++)
        {
            if (u01[i] > 0.97f) tipWidth = Mathf.Max(tipWidth, Mathf.Abs(tipPts[i].x));
            if (Mathf.Abs(u01[i] - 0.5f) < 0.03f) bodyWidth = Mathf.Max(bodyWidth, Mathf.Abs(tipPts[i].x));
        }
        Assert.Less(tipWidth, bodyWidth * 0.5f, "중반 끝에 끝부분이 뾰족해짐");
        float roughTip = 0f;
        var roughPts = new Vector3[rock.Length];
        OreShapes.Evaluate(keys, u01, timing.roughEnd, timing, profile.Floor, roughPts);
        for (int i = 0; i < roughPts.Length; i++) if (u01[i] > 0.85f) roughTip = Mathf.Max(roughTip, Mathf.Abs(roughPts[i].x));
        float midTip = 0f;
        OreShapes.Evaluate(keys, u01, (timing.roughEnd + timing.tipEnd) * 0.5f, timing, profile.Floor, roughPts);
        for (int i = 0; i < roughPts.Length; i++) if (u01[i] > 0.85f) midTip = Mathf.Max(midTip, Mathf.Abs(roughPts[i].x));
        Assert.Less(midTip, roughTip, "칼끝 타격 동안 끝부분 폭이 줄어듦(넓어지지 않음)");
        Assert.Greater(OreShapes.StrikeU((timing.roughEnd + timing.tipEnd) * 0.5f, timing), 0.8f, "중반엔 끝부분을 침");
        Assert.Greater(OreShapes.StrikeU(0.7f, timing), OreShapes.StrikeU(0.95f, timing), "후반엔 칼끝 쪽 → 몸통 쪽");
        var front = OreShapes.Evaluate(keys, u01, 1f, timing, profile.Floor, work);
        var uniform = OreShapes.Evaluate(keys, 1f, profile.Floor, new Vector3[rock.Length]);
        Assert.AreEqual(uniform.size.z, front.size.z, 1e-4f, "마지막 타격 뒤 형태 = 칼날 형태");
        int tip = 0;
        foreach (float v in u01) if (v > 0.9f) tip++;
        Assert.GreaterOrEqual(tip, rock.Length / 12, "칼끝 구간에도 꼭짓점이 고르게 배정됨");
    }
    [Test]
    public void BonusAcrossBoundary_PutsRemainderIntoShapePhase()
    {
        var s = new ForgingSession(3, 3, 2, 2, 30f, 0.25f, 3f, 3f, new System.Random(1));
        Do(s, ForgeTarget.Tongs); Do(s, ForgeTarget.Ore); s.Tick(3f, true); Do(s, ForgeTarget.Anvil);
        void Hit(int count) { Assert.IsTrue(s.TryBegin(ForgeTarget.Ore)); s.RegisterHit(count); s.Finish(); }
        Hit(1); Hit(1);
        Assert.AreEqual(2f / 3f, s.Form, 1e-5f);
        Hit(2);   // 길이 남은 1타 + 다듬기 1타
        Assert.AreEqual(4, s.Hits);
        Assert.AreEqual(1.5f, s.Form, 1e-5f, "경계를 넘은 1타는 형태 다듬기에 반영");
        Hit(1);
        Assert.AreEqual(2f, s.Form);
        Assert.AreEqual(ForgeStep.ToForge, s.Step);
    }

    [Test]
    public void GrindMap_RisesOnlyInTouchedUngroundBand_AreaWeighted()
    {
        var area = new float[20];
        for (int i = 0; i < 20; i++) area[i] = i % 10 < 5 ? 2f : 1f;   // 칸 10개 × 두 면, 밑동 쪽 절반이 두 배 넓음
        var m = new GrindMap(area);
        float total = 0f; foreach (var a in area) total += a;
        float added = m.Apply(0, 0.0f, 0.2f, 0.01f);
        Assert.AreEqual(0.01f, added, 1e-5f, "닿은 띠가 덜 갈렸으면 요청한 만큼 오름");
        Assert.AreEqual(0.01f, m.Progress, 1e-5f);
        Assert.AreEqual(0f, m.Level[m.Index(1, 0)], "반대 면은 그대로");
        Assert.AreEqual(0f, m.Level[m.Index(0, 2)], "띠 밖은 그대로");
        Assert.AreEqual(m.Level[m.Index(0, 0)], m.Level[m.Index(0, 1)], 1e-6f, "띠 안은 고르게");
        for (int i = 0; i < 200; i++) m.Apply(0, 0f, 0.2f, 0.01f);
        Assert.AreEqual(1f, m.Level[m.Index(0, 0)], 1e-5f);
        Assert.AreEqual(4f / total, m.Progress, 1e-4f, "다 갈린 칸에 계속 대도 그 칸 면적만큼만");
        Assert.AreEqual(0f, m.Apply(0, 0f, 0.2f, 0.01f), "더 오르지 않음");
        Assert.AreEqual(0f, m.Level[m.Index(0, 2)], "다른 칸은 오르지 않음");
        m.Apply(0, 0.15f, 0.35f, 0.01f);
        Assert.AreEqual(4f / total + 0.01f, m.Progress, 1e-4f, "반쯤 갈린 띠는 덜 갈린 칸에 몰아 같은 속도");
        Assert.Greater(m.Level[m.Index(0, 2)], 0f);
        for (int f = 0; f < 2; f++) for (int i = 0; i < 2000; i++) m.Apply(f, 0f, 1f, 0.01f);
        Assert.IsTrue(m.IsComplete);
        Assert.AreEqual(1f, m.Progress, 1e-5f);
    }

    [Test]
    public void CrankSpin_Heavy_StartsSlow_AndPicksUpMomentum()
    {
        var c = new CrankSpin(4f, 2f, 0.3f, 0.3f);
        c.Tick(0.02f, 0.05f);
        float first = c.Speed;
        Assert.AreEqual(4f * 0.05f * 0.3f - 0.3f * 0.02f, first, 1e-5f, "멈춰 있으면 묵직하게(같은 흔들기에 30%)");
        for (int i = 0; i < 5; i++) c.Tick(0.02f, 0.05f);
        Assert.Less(c.Speed, 2f, "아직 최고 속도 전");
        float before = c.Speed;
        c.Tick(0.02f, 0.05f);
        Assert.Greater(c.Speed - before, first, "속도가 붙으면 같은 흔들기로 더 빨라짐");
    }

    [Test]
    public void CrankSpin_AcceleratesByShaking_CapsAndCoasts()
    {
        var c = new CrankSpin(4f, 2f, 0.5f);
        c.Tick(0.1f, 0.05f);
        float first = c.Speed;
        Assert.Greater(first, 0f, "흔들면 가속");
        for (int i = 0; i < 200; i++) c.Tick(0.02f, (i % 2 == 0 ? 1f : -1f) * 0.05f);
        Assert.AreEqual(2f, c.Speed, 1e-5f, "최고 속도에서 멈춤");
        Assert.AreEqual(1f, c.Ratio, 1e-5f);
        c.Tick(1f, 0f);
        Assert.AreEqual(1.5f, c.Speed, 1e-4f, "놓으면 서서히 줄어듦");
        c.Tick(10f, 0f);
        Assert.AreEqual(0f, c.Speed);
    }

    [Test]
    public void OreShapes_ShapePhase_KeepsLength_StepsEvenly_EndsAtBlade()
    {
        var bladePts = new Vector3[400];
        for (int i = 0; i < bladePts.Length; i++)
        {
            float u = i / 399f;
            bladePts[i] = new Vector3((i % 2 == 0 ? -1f : 1f) * 0.05f * (1f - u * u), (i % 4 < 2 ? 0f : 0.02f) + 0.01f, (u - 0.5f));
        }
        var profile = BladeProfile.Measure(bladePts, 16);
        var rock = new Vector3[200];
        for (int i = 0; i < rock.Length; i++)
        {
            float angle = i * 2.399963f;
            float y = 2f * i / (rock.Length - 1) - 1f;
            float r = Mathf.Sqrt(1f - y * y);
            rock[i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, y) * 0.07f;
        }
        var keys = OreShapes.BuildKeys(rock, new Vector3(0.16f, 0.03f, 0.2f), new Vector3(0.1f, 0.03f, 0.7f), profile, out var u01);
        var timing = ForgeTiming.Default;
        var lengthEnd = new Vector3[rock.Length];
        var endBounds = OreShapes.Evaluate(keys, u01, 1f, timing, profile.Floor, lengthEnd);
        var uniform = OreShapes.Evaluate(keys, 1f, profile.Floor, new Vector3[rock.Length]);
        Assert.AreEqual(uniform.size.z, endBounds.size.z, 1e-4f, "길이 가공 끝 = 최종 길이");
        var nearly = new Vector3[rock.Length];
        OreShapes.Evaluate(keys, u01, 1f - 1e-4f, timing, profile.Floor, nearly);
        for (int i = 0; i < rock.Length; i++) Assert.Less((nearly[i] - lengthEnd[i]).magnitude, 1e-3f, "길이 가공 → 다듬기 경계에서 형태가 이어짐");
        const int hits = 15;
        var prev = (Vector3[])lengthEnd.Clone();
        var cur = new Vector3[rock.Length];
        float most = 0f, total = 0f;
        for (int h = 1; h <= hits; h++)
        {
            var b = OreShapes.Evaluate(keys, u01, 1f + (float)h / hits, timing, profile.Floor, cur);
            Assert.AreEqual(endBounds.size.z, b.size.z, 1e-4f, "다듬기 동안 길이 고정 h=" + h);
            float step = 0f;
            for (int i = 0; i < rock.Length; i++) step = Mathf.Max(step, (cur[i] - prev[i]).magnitude);
            most = Mathf.Max(most, step);
            total += step;
            System.Array.Copy(cur, prev, cur.Length);
        }
        Assert.Greater(total, 0f, "다듬기 타격마다 단면이 바뀜");
        Assert.LessOrEqual(most, 1.5f * total / hits, "한 타격에 몰리지 않음");
        var final = new Vector3[rock.Length];
        OreShapes.Evaluate(keys, 1f, profile.Floor, final);
        for (int i = 0; i < rock.Length; i++) Assert.Less((cur[i] - final[i]).magnitude, 1e-4f, "마지막 타격 = 칼날 형태(칼날 전환 기준과 같음)");
    }

    [Test]
    public void TestKeys_QuenchCycles_GrindSet()
    {
        var s = new ForgingSession(2, 2, 2, 2, 5f, 0.3f, 1f, 3f, new System.Random(1));
        s.TestQuench();
        Assert.AreEqual(0, s.Durability, "원석엔 담금질 단축키 무시");
        s.TestShaped();
        Assert.IsTrue(s.IsShaped);
        for (int i = 1; i <= 4; i++) { s.TestQuench(); Assert.AreEqual(i % 4, s.Durability); }
        s.TestQuench();
        Assert.AreEqual(1f, s.QuenchProgress, 0.001f);
        Assert.AreEqual(1f, s.TemperLevel, 0.001f, "단축키 1회 = 실제 1회와 같은 표면 단계");
        s.TestGrind(1f);
        Assert.AreEqual(ForgeStep.Ground, s.Step);
        s.TestRestart();
        Assert.AreEqual(0, s.Hits); Assert.AreEqual(0, s.Durability); Assert.AreEqual(0f, s.Grind);
    }

    [Test]
    public void WorkableHeat_FullWhenHot_EmptyAtReheatLimit()
    {
        var s = new ForgingSession(2, 2, 2, 2, 10f, 0.25f, 1f, 3f, new System.Random(1));
        s.ToolsReady();
        s.TryBegin(ForgeTarget.Ore);
        s.Finish();
        s.Tick(1f, true);
        Assert.AreEqual(1f, s.WorkableHeat, 1e-4f);
        s.Tick(3.75f);
        Assert.AreEqual(0.5f, s.WorkableHeat, 1e-4f, "1과 하한 0.25의 가운데");
        s.Tick(3.76f);
        Assert.AreEqual(0f, s.WorkableHeat);
        Assert.IsTrue(s.NeedsReheat);
    }

    [Test]
    public void Fill_SetsAllCellsAndProgress()
    {
        var map = new GrindMap(new[] { 1f, 3f, 2f, 2f });
        map.Fill(0.5f);
        Assert.AreEqual(0.5f, map.Progress, 1e-4f);
        foreach (var l in map.Level) Assert.AreEqual(0.5f, l);
        map.Fill(2f);
        Assert.IsTrue(map.IsComplete);
    }
}
