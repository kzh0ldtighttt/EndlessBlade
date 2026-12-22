using NUnit.Framework;
using UnityEngine;

public class GazeAreaTests
{
    // 조립대 실제 배치: 눈 (6.23, 1.6, -0.84), 상판 x 6.60~7.46, z -1.85~-0.15, 높이 0.64
    static readonly Vector3 Eye = new Vector3(6.23f, 1.6f, -0.84f);
    static readonly Bounds Top = new Bounds(new Vector3(7.03f, 0.39f, -1f), new Vector3(0.86f, 0.78f, 1.7f));
    const float Height = 0.64f, Margin = 0.06f;
    static GazeArea Area => new GazeArea(Eye, Top, Height, Margin);

    static Vector2 GazeAt(float x, float z)
    {
        var d = new Vector3(x, Height, z) - Eye;
        return new Vector2(Mathf.Atan2(d.x, d.z), Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg;
    }

    static Vector3 Hit(Vector2 gaze)
    {
        var dir = Quaternion.Euler(gaze.y, gaze.x, 0f) * Vector3.forward;
        return Eye + dir * ((Height - Eye.y) / dir.y);
    }

    [Test]
    public void Clamp_ReachesEveryCornerAndCenter([Values(6.6f, 7.03f, 7.46f)] float x, [Values(-1.85f, -1f, -0.15f)] float z)
    {
        var gaze = GazeAt(x, z);
        Assert.Less(Vector2.Distance(gaze, Area.Clamp(gaze)), 1e-3f);
    }

    [Test]
    public void Clamp_KeepsAimOnTopPlusMargin([Values(-180f, -40f, 0f, 40f, 90f, 130f, 170f)] float yaw, [Values(-60f, 0f, 20f, 50f, 89f)] float pitch)
    {
        var inside = Area.Clamp(new Vector2(yaw, pitch));
        var p = Hit(inside);
        Assert.That(p.x, Is.InRange(6.6f - Margin - 0.01f, 7.46f + Margin + 0.01f));
        Assert.That(p.z, Is.InRange(-1.85f - Margin - 0.01f, -0.15f + Margin + 0.01f));
        Assert.Less(Vector2.Distance(inside, Area.Clamp(inside)), 0.05f);   // 다시 막아도 그대로
    }

    [Test]
    public void Clamp_PushingUpAtFarEdgeKeepsYawAndTurns()
    {
        Assert.AreEqual(70f, Area.Clamp(new Vector2(70f, 5f)).x, 1e-3f);
        Assert.AreEqual(430f, Area.Clamp(new Vector2(430f, 5f)).x, 1e-3f);   // 몇 바퀴 돈 yaw도 그대로 이어짐
    }
}
