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
    public void LastHit_CoolsToZeroInExactlyThreeSeconds_IgnoringInput()
    {
        var s = ReadyToStrike();
        for (int i = 0; i < s.TargetHits; i++) { s.TryBegin(ForgeTarget.Ore); s.RegisterHit(); s.Finish(); }
        Assert.AreEqual(ForgeStep.FinalCooling, s.Step);
        Assert.IsTrue(s.IsShaped);
        float heat = s.Heat;
        Assert.Greater(heat, 0.25f);
        s.Tick(0.25f, shapeReady: false);
        Assert.AreEqual(heat, s.Heat, "마지막 형태 변형이 끝날 때까지 열량 유지");
        Assert.AreEqual(0f, s.FinalCoolProgress, "변형이 끝나기 전엔 외형 전환 시작 안 함");
        s.Tick(1.5f);
        Assert.AreEqual(0.5f, s.FinalCoolProgress, 1e-4f, "외형 전환은 냉각과 같은 진행");
        Assert.AreEqual(heat * 0.5f, s.Heat, 1e-4f, "3초 동안 선형으로 식음");
        Assert.IsFalse(s.NeedsReheat, "최종 냉각 중엔 재가열 없음");
        Assert.AreEqual(ForgeTarget.None, s.Next);
        Assert.IsFalse(s.TryBegin(ForgeTarget.Forge));
        Assert.IsFalse(s.TryBegin(ForgeTarget.Ore));
        s.Tick(1.49f);
        Assert.IsFalse(s.IsDone, "2.99초엔 아직");
        Assert.Greater(s.Heat, 0f);
        s.Tick(0.01f);
        Assert.IsTrue(s.IsDone, "3초에 완료");
        Assert.AreEqual(1f, s.FinalCoolProgress, "완료 = 칼날만");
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
}
