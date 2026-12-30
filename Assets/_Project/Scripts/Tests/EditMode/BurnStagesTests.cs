using NUnit.Framework;
using UnityEngine;

/// <summary>장작이 타는 모습: 정해진 때에 각 단계에 닿고, 그 사이에서 단계 자리와 두께가 튀지 않는다.</summary>
public class BurnStagesTests
{
    static BurnStages Stages() => JsonUtility.FromJson<BurnStages>(
        "{\"stages\":[{\"from\":0,\"thickness\":1},{\"from\":0.15,\"thickness\":1},{\"from\":0.4,\"thickness\":0.92},{\"from\":0.68,\"thickness\":0.6},{\"from\":0.88,\"thickness\":0.3}],\"crumbleFrom\":0.97,\"crumbled\":0.1}");

    [TestCase(0f, 0f, 1f)]
    [TestCase(0.15f, 1f, 1f)]
    [TestCase(0.4f, 2f, 0.92f)]
    [TestCase(0.54f, 2.5f, 0.76f)]
    [TestCase(0.68f, 3f, 0.6f)]
    [TestCase(0.88f, 4f, 0.3f)]
    [TestCase(0.95f, 4f, 0.3f)]
    [TestCase(1f, 4f, 0.03f)]
    public void Stage_IsReachedOnTime(float burnt, float stage, float thickness)
    {
        Assert.AreEqual(stage, Stages().At(burnt), 1e-3f);
        Assert.AreEqual(thickness, Stages().Thickness(burnt), 1e-3f);
    }

    [Test]
    public void Burning_NeverJumps()
    {
        var stages = Stages();
        for (int i = 1; i <= 1000; i++)
        {
            Assert.That(stages.At(i / 1000f) - stages.At((i - 1) / 1000f), Is.InRange(0f, 0.01f), "단계 " + i);
            Assert.That(stages.Thickness((i - 1) / 1000f) - stages.Thickness(i / 1000f), Is.InRange(-1e-5f, 0.02f), "두께 " + i);
        }
    }
}
