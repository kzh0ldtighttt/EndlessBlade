using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ForgingSessionTests
{
    static ForgingSession New(int seed = 1) => new ForgingSession(10, 30, 60f, 0.25f, 1.5f, 3f, new System.Random(seed));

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
    public void TargetHits_IsDrawnOnceWithinBothEnds()
    {
        bool saw10 = false, saw30 = false;
        for (int seed = 0; seed < 2000; seed++)
        {
            var s = New(seed);
            Assert.That(s.TargetHits, Is.InRange(10, 30));
            saw10 |= s.TargetHits == 10; saw30 |= s.TargetHits == 30;
        }
        Assert.IsTrue(saw10 && saw30, "양 끝 포함");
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
        float heat = s.Heat;
        s.Tick(20f);
        Assert.AreEqual(heat, s.Heat, "완성 칼날은 담금질 전까지 열 유지");
        s.Lift();
        HeatUp(s);
        Assert.AreEqual(ForgeStep.ToQuench, s.Step, "다 달구면 담금질");
        Assert.AreEqual(0, s.Durability);
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench));
        s.BeginQuench();
        s.Tick(3f);
        s.Finish();
        Assert.AreEqual(1, s.Durability, "담금질을 마치면 내구도 +1");
        Assert.AreEqual(ForgeStep.ToGrind, s.Step, "담금질 뒤엔 연마대로(모루 아님)");
        Assert.AreEqual(ForgeTarget.Grind, s.Next);
        Assert.IsTrue(s.CanComplete, "진열대에 놓아 완료도 가능");
        s.Tick(1f, inFire: true);
        Assert.AreEqual(0f, s.Heat, "담금질한 칼날은 더 달구지 않음");
        s.Finish();
        Assert.AreEqual(1, s.Durability, "끝난 뒤 다시 불러도 한 번만");
        Assert.IsTrue(s.TryBegin(ForgeTarget.Grind));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Grind), "올리는 동작 중 중복 입력 막힘");
        s.Finish();
        Assert.AreEqual(ForgeStep.Grinding, s.Step, "연마대에 올리면 3차 작업");
        Assert.IsTrue(s.IsDone);
        Assert.AreEqual(ForgeTarget.None, s.Next);
        Assert.AreEqual(1, s.Durability);
        Assert.AreEqual(s.TargetHits, s.Hits, "형태 타수는 그대로");
    }

    [Test]
    public void AfterQuench_BenchCompletes()
    {
        var s = ReadyToStrike();
        Shape(s);
        s.Lift();
        HeatUp(s);
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench)); s.BeginQuench(); s.Tick(3f); s.Finish();
        Assert.IsTrue(s.TryBegin(ForgeTarget.Complete));
        s.Finish();
        Assert.AreEqual(ForgeStep.Done, s.Step);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Grind), "완료한 뒤엔 연마대 없음");
    }

    [Test]
    public void Quench_CoolsOnlyInOil_AndLiftOutOnlyWhenCold()
    {
        var s = ReadyToStrike();
        Shape(s);
        s.Lift();
        HeatUp(s);
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Quench), "담금질 중 중복 입력 막힘");
        s.Tick(1f);
        Assert.AreEqual(1f, s.Heat, "수면에 닿기 전엔 식지 않음");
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
        Assert.AreEqual(1f, s.Progress);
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
        var s = new ForgingSession(3, 3, 30f, 0.25f, 3f, 3f, new System.Random(1));
        void Do(ForgeTarget t) { Assert.IsTrue(s.TryBegin(t)); s.Finish(); }
        void Hit(int count) { Assert.IsTrue(s.TryBegin(ForgeTarget.Ore)); Assert.IsTrue(s.RegisterHit(count)); Assert.IsFalse(s.RegisterHit(count), "한 동작에 한 번"); s.Finish(); }
        Do(ForgeTarget.Tongs); Do(ForgeTarget.Ore); s.Tick(3f, true); Do(ForgeTarget.Anvil);
        Hit(2);
        Assert.AreEqual(2, s.Hits);
        Hit(2);   // 남은 1회에 보너스
        Assert.AreEqual(3, s.Hits, "목표를 넘지 않음");
        Assert.AreEqual(1f, s.Progress);
        Assert.AreEqual(ForgeStep.ToForge, s.Step, "완료 전환은 한 번");
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "완성 뒤 추가 타격 없음");
        Assert.IsFalse(s.RegisterHit(2));
        Assert.AreEqual(3, s.Hits);
    }

    [Test]
    public void WalkPlan_StaysInside_UsesAllSides_AndSkipsBlocked()
    {
        var rng = new System.Random(7);
        var half = new Vector2(0.7f, 0.5f);
        var at = Vector2.zero;
        var seen = new HashSet<WalkSide>();
        for (int i = 0; i < 2000; i++)
        {
            Assert.IsTrue(WalkPlan.TryNext(at, half, 0.4f, rng, _ => true, out var to));
            Assert.That(Mathf.Abs(to.x), Is.LessThanOrEqualTo(half.x));
            Assert.That(Mathf.Abs(to.y), Is.LessThanOrEqualTo(half.y));
            seen.Add(WalkPlan.SideSeen(to - at, Vector2.up));
            at = to;
        }
        Assert.AreEqual(4, seen.Count);
        for (int i = 0; i < 20; i++)
        {
            Assert.IsTrue(WalkPlan.TryNext(Vector2.zero, half, 0.4f, rng, p => p.x > 0.1f, out var to), "막힌 쪽은 건너뜀");
            Assert.AreEqual(new Vector2(0.4f, 0f), to);
        }
        Assert.IsFalse(WalkPlan.TryNext(Vector2.zero, half, 0.4f, rng, _ => false, out var stay));
        Assert.AreEqual(Vector2.zero, stay);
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
        var early = OreShapes.Evaluate(keys, u01, 1f / 16f, timing, profile.Floor, work);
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
        Assert.Greater(OreShapes.StrikeU(0.5f, timing), 0.8f, "중반엔 끝부분을 침");
        Assert.Greater(OreShapes.StrikeU(0.7f, timing), OreShapes.StrikeU(0.95f, timing), "후반엔 칼끝 쪽 → 몸통 쪽");
        var front = OreShapes.Evaluate(keys, u01, 1f, timing, profile.Floor, work);
        var uniform = OreShapes.Evaluate(keys, 1f, profile.Floor, new Vector3[rock.Length]);
        Assert.AreEqual(uniform.size.z, front.size.z, 1e-4f, "마지막 타격 뒤 형태 = 칼날 형태");
        int tip = 0;
        foreach (float v in u01) if (v > 0.9f) tip++;
        Assert.GreaterOrEqual(tip, rock.Length / 12, "칼끝 구간에도 꼭짓점이 고르게 배정됨");
    }
}
