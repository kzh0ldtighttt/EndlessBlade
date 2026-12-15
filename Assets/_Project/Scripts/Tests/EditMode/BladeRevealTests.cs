using NUnit.Framework;
using UnityEngine;

public class BladeRevealTests
{
    [Test]
    public void OutsideOrNearPoints_StartGapInside_DeepPointsStay()
    {
        var rock = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f) };   // 윗면(y = 0), 법선 +y
        var normals = new[] { Vector3.up, Vector3.up };
        var blade = new[] { new Vector3(0.1f, 0.02f, 0f), new Vector3(0.9f, -0.001f, 0f), new Vector3(0.5f, -0.05f, 0f) };
        var start = BladeReveal.InsideStart(blade, rock, normals, 0.003f);
        Assert.AreEqual(-0.003f, start[0].y, 1e-6f, "밖으로 나온 점은 안쪽 gap으로");
        Assert.AreEqual(-0.003f, start[1].y, 1e-6f, "gap보다 가까운 점도 안쪽 gap으로");
        Assert.AreEqual(blade[2], start[2], "충분히 안쪽이면 그대로");
        Assert.AreEqual(0.1f, start[0].x, 1e-6f, "법선 방향으로만 이동");
    }
}
