using NUnit.Framework;
using UnityEngine;

public class WorldHoldTests
{
    [Test]
    public void OverlappingHolds_ReleaseOnlyAfterTheLast()
    {
        float before = Time.timeScale;
        try
        {
            Time.timeScale = 1f;
            WorldHold.Hold();      // 감상
            WorldHold.Hold();      // 일시 정지
            WorldHold.Release();   // 감상이 먼저 끝나도
            Assert.AreEqual(0f, Time.timeScale, "일시 정지는 유지");
            WorldHold.Release();
            Assert.AreEqual(1f, Time.timeScale);
            WorldHold.Release();   // 짝 없는 해제는 무시
            Assert.AreEqual(1f, Time.timeScale);
        }
        finally { Time.timeScale = before; AudioListener.pause = false; }
    }
}
