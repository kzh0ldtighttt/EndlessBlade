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

    static void HeatAndPullOut(ForgingSession s)
    {
        Assert.AreEqual(ForgeStep.Heating, s.Step);
        Assert.AreEqual(ForgeTarget.None, s.Next, "가열 중 입력 무시");
        while (!s.Tick(0.1f)) { }
        Assert.AreEqual(1f, s.Heat);
        Assert.AreEqual(ForgeTarget.None, s.Next, "꺼내는 중 입력 무시");
        s.Finish();
    }

    static ForgingSession ReadyToStrike()
    {
        var s = New();
        Do(s, ForgeTarget.Tongs); Do(s, ForgeTarget.Ore); Do(s, ForgeTarget.Forge);
        HeatAndPullOut(s);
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
        Assert.IsFalse(s.TryBegin(ForgeTarget.Forge));
        Assert.IsTrue(s.TryBegin(ForgeTarget.Tongs));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Tongs), "움직이는 중 같은 대상 다시 눌러도 무시");
    }

    [Test]
    public void LastHit_WaitsHotForQuench_ThenCoolsInOilAndCompletesOnlyAfterLiftOut()
    {
        var s = ReadyToStrike();
        for (int i = 0; i < s.TargetHits; i++) { s.TryBegin(ForgeTarget.Ore); s.RegisterHit(); s.Finish(); }
        Assert.AreEqual(ForgeStep.ToQuench, s.Step);
        float heat = s.Heat;
        Assert.Greater(heat, 0.25f);
        s.Tick(20f);
        Assert.AreEqual(heat, s.Heat, "담금질 전까지 뜨거운 채로 유지");
        Assert.IsFalse(s.NeedsReheat);
        Assert.AreEqual(ForgeTarget.Quench, s.Next);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "형태 완성 뒤 추가 타격 없음");
        Assert.IsFalse(s.TryBegin(ForgeTarget.Forge));
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Quench), "담금질 중 중복 입력 막힘");
        s.Tick(1f);
        Assert.AreEqual(heat, s.Heat, "수면에 닿기 전엔 식지 않음");
        s.BeginQuench();
        Assert.AreEqual(ForgeStep.Quenching, s.Step);
        s.Tick(0.25f, shapeReady: false);
        Assert.AreEqual(0f, s.FinalCoolProgress, "마지막 변형이 끝나기 전엔 냉각 시작 안 함");
        s.Tick(1.5f);
        Assert.AreEqual(0.5f, s.FinalCoolProgress, 1e-4f);
        Assert.AreEqual(heat * 0.5f, s.Heat, 1e-4f, "3초 동안 선형으로 식음");
        s.Finish();
        Assert.IsFalse(s.IsDone, "다 식기 전에 꺼내도 완료 아님");
        Assert.IsTrue(s.Busy);
        s.Tick(1.5f);
        Assert.IsTrue(s.IsQuenched);
        Assert.AreEqual(0f, s.Heat);
        Assert.IsFalse(s.IsDone, "꺼내기 전엔 완료 아님");
        s.Finish();
        Assert.IsTrue(s.IsDone);
        Assert.AreEqual(1f, s.FinalCoolProgress);
        Assert.AreEqual(ForgeTarget.None, s.Next);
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
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "완료 후 추가 타격 없음");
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
        Assert.AreEqual(ForgeTarget.Forge, s.Next);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore), "식으면 타격 막힘");
        Assert.IsTrue(s.OreOnAnvil);
        Do(s, ForgeTarget.Forge);
        Assert.IsFalse(s.OreOnAnvil);
        HeatAndPullOut(s);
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
        Do(s, ForgeTarget.Tongs); Do(s, ForgeTarget.Ore); Do(s, ForgeTarget.Forge);
        HeatAndPullOut(s);
        s.Tick(46f);
        Assert.AreEqual(ForgeTarget.Forge, s.Next);
        Do(s, ForgeTarget.Forge);
        Assert.AreEqual(ForgeStep.Heating, s.Step);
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
