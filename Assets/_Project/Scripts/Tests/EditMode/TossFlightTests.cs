using System;
using NUnit.Framework;
using UnityEngine;

public class TossFlightTests
{
    const float Speed = 2.6f, Gravity = 16f;
    static readonly Quaternion Tilted = Quaternion.Euler(35f, 20f, 70f);
    static readonly Vector3 Hand = new Vector3(0f, 1.3f, 0.4f);

    static TossFlight Throw(float pitchDown, Func<Vector3, bool> blocked = null) =>
        TossFlight.Throw(Hand, Tilted, Quaternion.Euler(pitchDown, 0f, 0f) * Vector3.forward * Speed, Gravity, 0.05f, Vector3.zero, blocked ?? (p => false));

    [Test]
    public void LookingLower_LandsCloser_AndAlwaysSoonerThanBefore()
    {
        float before = Mathf.Sqrt(2f * 1.25f / 9.81f), last = float.MaxValue;
        foreach (float pitch in new[] { -25f, 0f, 30f, 60f, 75f })
        {
            var f = Throw(pitch);
            Assert.AreEqual(0.05f, f.End.y, 1e-4f);
            Assert.Less(f.Seconds, before, "pitch " + pitch);
            Assert.Less(f.End.z, last, "pitch " + pitch);
            Assert.Greater(f.End.z, Hand.z);
            last = f.End.z;
        }
    }

    [Test]
    public void Wall_StopsTheItemInFront()
    {
        var f = Throw(0f, p => p.z > 0.8f);
        for (float t = 0f; t <= f.Seconds; t += TossFlight.Step) Assert.LessOrEqual(f.At(t).position.z, 0.8f);
        Assert.AreEqual(0.05f, f.End.y, 1e-4f);
    }

    [Test]
    public void TableTop_SlidesBackToTheFloorInFront()
    {
        var f = Throw(0f, p => p.z > 0.7f && p.y < 0.8f);
        Assert.LessOrEqual(f.End.z, 0.7f);
        Assert.AreEqual(0.05f, f.End.y, 1e-4f);
    }

    [Test]
    public void NoWayToTheFloor_IsRefused() => Assert.IsNull(Throw(0f, p => p.y < 1f));

    [Test]
    public void Rotation_StaysAsReleased()
    {
        foreach (var f in new[] { Throw(0f), Throw(60f), Throw(0f, p => p.z > 0.8f), Throw(0f).Bent(Vector3.right), TossFlight.Down(Vector3.up, Vector3.right, Tilted, Gravity) })
            for (float t = 0f; t <= f.Seconds; t += TossFlight.Step) Assert.AreEqual(Tilted, f.At(t).rotation);
    }

    [Test]
    public void Bent_LeavesThePathBeforeTheLastHit()
    {
        var f = Throw(0f, p => p.z > 0.7f && p.y < 0.8f);
        var bent = f.Bent(Vector3.right * 0.3f);
        for (float t = 0f; t <= f.Seconds; t += TossFlight.Step)
            if (f.At(t).position.y >= 0.8f) Assert.AreEqual(0f, bent.At(t).position.x, 1e-4f);
        Assert.AreEqual(0.3f, bent.End.x, 1e-4f);
    }

    [Test]
    public void SupportingTop_StopsTheFlightThere()
    {
        var crossed = Vector3.zero;
        var f = TossFlight.Throw(Hand, Tilted, Vector3.forward * Speed, Gravity, 0.05f, Vector3.zero, p => false, (from, to) =>
        {
            if (to.z <= 0.7f || from.y < 0.8f || to.y > 0.8f) return float.NaN;
            crossed = TossFlight.Crossing(from, to, 0.8f);
            return 0.8f;
        });
        Assert.AreEqual(crossed, f.End, "처음 닿은 자리 그대로");
        Assert.AreEqual(0.8f, f.End.y, 1e-4f);
        Assert.Greater(f.End.z, 0.7f);
    }

    [TestCase(-60f), TestCase(-25f), TestCase(0f), TestCase(20f), TestCase(60f)]
    public void Throw_NeverRises_AndKeepsItsReach(float pitch)
    {
        var f = Throw(pitch);
        for (float t = TossFlight.Step; t <= f.Seconds; t += TossFlight.Step) Assert.Less(f.At(t).position.y, f.At(t - TossFlight.Step).position.y, "t " + t);
        var v = Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward * Speed;
        Assert.AreEqual(v.z * TossFlight.FallSeconds(Hand.y - 0.05f, v.y, Gravity), f.End.z - Hand.z, 0.06f);
    }

    [Test]
    public void SetDownNearby_EndsNearlyVertical_AndDistanceThrowSteepens()
    {
        Assert.Greater(EndSlope(Throw(45f)), 10f);
        var far = Throw(0f);
        Assert.Less(Slope(far, 0f), 0.3f);
        Assert.Greater(EndSlope(far), 1.5f);
    }

    static float EndSlope(TossFlight f) => Slope(f, f.Seconds - 2f * TossFlight.Step);

    static float Slope(TossFlight f, float t)
    {
        var d = f.At(t + TossFlight.Step).position - f.At(t).position;
        return -d.y / Mathf.Max(1e-5f, new Vector2(d.x, d.z).magnitude);
    }

    [TestCase(0.05f), TestCase(0.9f), TestCase(1f)]
    public void Down_NeverRises_AndDropsOntoTheSpot(float height)
    {
        var to = new Vector3(0.6f, height, 0f);
        var f = TossFlight.Down(Vector3.up, to, Tilted, Gravity);
        Assert.AreEqual(Vector3.up, f.At(0f).position);
        Assert.Less(Vector3.Distance(to, f.End), 1e-4f);
        for (float t = TossFlight.Step; t <= f.Seconds; t += TossFlight.Step) Assert.LessOrEqual(f.At(t).position.y, f.At(t - TossFlight.Step).position.y + 1e-5f);
        if (height < 0.5f) Assert.Greater(EndSlope(f), 5f, "끝은 거의 수직");
        Assert.IsTrue(f.Hits(p => p.x > 0.5f));
        Assert.IsFalse(f.Hits(p => p.x > 0.7f));
    }

    [Test]
    public void Bent_StartsInTheHand_AndEndsAtTheNewSpot()
    {
        var f = Throw(0f);
        var bent = f.Bent(Vector3.right * 0.3f);
        Assert.AreEqual(Hand, bent.At(0f).position);
        Assert.AreEqual(f.End.x + 0.3f, bent.End.x, 1e-4f);
        Assert.IsFalse(bent.ClearerThan(f, p => p.x > 0.2f));
        Assert.IsTrue(bent.ClearerThan(f, p => p.z > 1f));
    }
}
