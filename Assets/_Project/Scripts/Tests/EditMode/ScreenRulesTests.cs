using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ScreenRulesTests
{
    static readonly Vector2Int Hd = new Vector2Int(1280, 720), Fhd = new Vector2Int(1920, 1080), Qhd = new Vector2Int(2560, 1440);
    static readonly List<Vector2Int> Sizes = new List<Vector2Int> { Hd, new Vector2Int(1600, 900), Fhd };

    [Test]
    public void Unique_DropsRefreshRateDuplicates_AndSorts()
    {
        CollectionAssert.AreEqual(new[] { Hd, new Vector2Int(1280, 1024), Fhd }, ScreenRules.Unique(new[] { Fhd, Hd, Fhd, new Vector2Int(1280, 1024), Hd }));
    }

    [TestCase(1920, 1080, 2)]
    [TestCase(2560, 1440, 2)]   // 큰 모니터에서 저장한 값
    [TestCase(1366, 768, 0)]
    [TestCase(800, 600, 0)]     // 들어가는 것이 없으면 가장 작은 것
    public void Unsupported_FallsBackToOneThatFits(int w, int h, int expected) =>
        Assert.AreEqual(expected, ScreenRules.Nearest(Sizes, new Vector2Int(w, h)));

    [Test]
    public void Borderless_IsAlwaysDesktop() => Assert.AreEqual(Qhd, ScreenRules.Pick(ScreenMode.Borderless, Hd, Sizes, Qhd));

    [Test]
    public void Window_ReturnsToLastSize_OrFitsInsideDesktop()
    {
        Assert.AreEqual(Hd, ScreenRules.Pick(ScreenMode.Window, Hd, Sizes, Fhd));
        Assert.AreEqual(new Vector2Int(1600, 900), ScreenRules.Pick(ScreenMode.Window, null, Sizes, Fhd));
        Assert.AreEqual(Fhd, ScreenRules.Pick(ScreenMode.Full, null, Sizes, Fhd));
        Assert.AreEqual(Fhd, ScreenRules.Pick(ScreenMode.Window, Hd, new List<Vector2Int>(), Fhd));   // 목록을 못 읽는 환경
    }

    [Test]
    public void Label_IsWidthByHeight() => Assert.AreEqual("1920 × 1080", ScreenRules.Label(Fhd));
}
