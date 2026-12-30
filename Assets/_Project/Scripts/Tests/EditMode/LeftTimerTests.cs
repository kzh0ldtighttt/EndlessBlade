using NUnit.Framework;
using UnityEngine;

/// <summary>놓인 도구의 방치 시간: 가만히 놓여 있을 때만 쌓이고, 들리거나 움직이면 처음부터.</summary>
public class LeftTimerTests
{
    [Test]
    public void CountsOnlyWhileLeftAndStill()
    {
        var timer = new LeftTimer();
        var at = new Vector3(1f, 0f, 2f);
        timer.Tick(true, at, 1f);
        Assert.AreEqual(0f, timer.Seconds, "방금 떨어진 프레임");
        timer.Tick(true, at, 1f);
        timer.Tick(true, at, 1f);
        Assert.AreEqual(2f, timer.Seconds, 1e-4f);
        timer.Tick(true, at + Vector3.right * 0.1f, 1f);
        Assert.AreEqual(0f, timer.Seconds, "설비와 함께 옮겨짐");
        timer.Tick(true, at + Vector3.right * 0.1f, 1f);
        timer.Tick(false, at + Vector3.right * 0.1f, 1f);
        Assert.AreEqual(0f, timer.Seconds, "플레이어가 집음");
    }
}
