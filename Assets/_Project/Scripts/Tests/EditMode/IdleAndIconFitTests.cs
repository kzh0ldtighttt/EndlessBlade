using NUnit.Framework;
using UnityEngine;

public class IdleAndIconFitTests
{
    [Test]
    public void Fit_WideAndTallArt_KeepAspectAndStayInsideBox()
    {
        foreach (var area in new[] { new Rect(0.01f, 0.05f, 0.99f, 0.91f), new Rect(0.3f, 0.02f, 0.39f, 0.93f), new Rect(0.4f, 0f, 0.05f, 1f) })
        {
            var uv = SilhouetteRect.Fit(area, 360, 44, 0.3f);
            Assert.AreEqual(0.3f, uv.height * 44f / (uv.width * 360f), 1e-4f, "가로세로 비율이 바뀜");
            Assert.LessOrEqual(uv.xMin, area.xMin + 1e-4f);
            Assert.GreaterOrEqual(uv.xMax, area.xMax - 1e-4f);
            Assert.LessOrEqual(uv.yMin, area.yMin + 1e-4f, "아래가 잘림");
            Assert.GreaterOrEqual(uv.yMax, area.yMax - 1e-4f, "위가 잘림");
        }
    }

    [Test]
    public void Sway_StaysInRange_AndMovesSmoothly()
    {
        var last = IdleSway.At(0f);
        for (float c = 0.01f; c < 20f; c += 0.01f)
        {
            var s = IdleSway.At(c);
            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)), 1f);
            Assert.Less((s - last).magnitude, 0.12f);
            last = s;
        }
    }
}
