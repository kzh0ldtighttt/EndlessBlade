using NUnit.Framework;
using UnityEngine;

/// <summary>원석 → 칼날 정점 매핑의 두 기준: 색은 가장 가까운 점, 노멀은 같은 쪽을 보는 가장 가까운 점.</summary>
public class DesignMapTests
{
    // 얇은 칼날: 0 = 아랫면, 1 = 윗면
    static readonly Vector3[] Blade = { Vector3.zero, new Vector3(0f, 0.01f, 0f) };
    static readonly Vector3[] Normals = { Vector3.down, Vector3.up };

    [Test]
    public void Color_TakesNearest_NormalTakesNearestFacingSameWay()
    {
        var rock = new[] { new Vector3(0f, 0.004f, 0f) };
        Assert.AreEqual(0, OreSurfaceBlend.Map(rock, Blade)[0]);
        Assert.AreEqual(1, OreNormalBake.Map(rock, new[] { Vector3.up }, Blade, Normals)[0]);
    }

    [Test]
    public void Normal_FallsBackToNearest_WhenNothingFacesSameWay()
    {
        var rock = new[] { new Vector3(0f, 0.004f, 0f) };
        Assert.AreEqual(0, OreNormalBake.Map(rock, new[] { Vector3.right }, Blade, Normals)[0]);
    }
}
