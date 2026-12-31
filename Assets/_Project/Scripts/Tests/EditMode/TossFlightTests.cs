using System;
using NUnit.Framework;
using UnityEngine;

public class TossFlightTests
{
    const float Speed = 2.6f, Gravity = 16f;
    static readonly Vector3 Hand = new Vector3(0f, 1.3f, 0.4f);

    static TossFlight Throw(float pitchDown, Func<Vector3, Quaternion, bool> blocked = null) =>
        TossFlight.Throw(Hand, Quaternion.identity, Quaternion.identity, Quaternion.Euler(pitchDown, 0f, 0f) * Vector3.forward * Speed, Gravity, 0.05f, Vector3.zero, blocked ?? ((p, r) => false));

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
        var f = Throw(0f, (p, r) => p.z > 0.8f);
        for (float t = 0f; t <= f.Seconds; t += TossFlight.Step) Assert.LessOrEqual(f.At(t).position.z, 0.8f);
        Assert.AreEqual(0.05f, f.End.y, 1e-4f);
    }

    [Test]
    public void TableTop_SlidesBackToTheFloorInFront()
    {
        var f = Throw(0f, (p, r) => p.z > 0.7f && p.y < 0.8f);
        Assert.LessOrEqual(f.End.z, 0.7f);
        Assert.AreEqual(0.05f, f.End.y, 1e-4f);
    }

    [Test]
    public void NoWayToTheFloor_IsRefused() => Assert.IsNull(Throw(0f, (p, r) => p.y < 1f));

    [Test]
    public void SupportingTop_StopsTheFlightThere()
    {
        Func<Vector3, Vector3, float> top = (from, to) => to.z > 0.7f && from.y >= 0.8f && to.y <= 0.8f ? 0.8f : float.NaN;
        var f = TossFlight.Throw(Hand, Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Vector3.forward * Speed, Gravity, 0.05f, Vector3.zero, (p, r) => false, top);
        Assert.AreEqual(0.8f, f.End.y, 1e-4f);
        Assert.Greater(f.End.z, 0.7f);
        Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f), f.At(f.Seconds).rotation), 0.1f, "닿을 때 이미 누워 있음");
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
        var f = TossFlight.Down(Vector3.up, Quaternion.identity, to, Quaternion.Euler(0f, 90f, 0f), Gravity);
        Assert.AreEqual(Vector3.up, f.At(0f).position);
        Assert.Less(Vector3.Distance(to, f.End), 1e-4f);
        for (float t = TossFlight.Step; t <= f.Seconds; t += TossFlight.Step) Assert.LessOrEqual(f.At(t).position.y, f.At(t - TossFlight.Step).position.y + 1e-5f);
        if (height < 0.5f) Assert.Greater(EndSlope(f), 5f, "끝은 거의 수직");
        Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f), f.At(f.Seconds * 0.75f).rotation), 0.1f, "닿기 전에 누움");
        Assert.IsTrue(f.Hits((p, r) => p.x > 0.5f));
        Assert.IsFalse(f.Hits((p, r) => p.x > 0.7f));
    }

    [Test]
    public void Bent_StartsInTheHand_AndEndsAtTheNewSpot()
    {
        var f = Throw(0f);
        var bent = f.Bent(Vector3.right * 0.3f, Quaternion.identity);
        Assert.AreEqual(Hand, bent.At(0f).position);
        Assert.AreEqual(f.End.x + 0.3f, bent.End.x, 1e-4f);
        Assert.IsFalse(bent.ClearerThan(f, (p, r) => p.x > 0.2f));
        Assert.IsTrue(bent.ClearerThan(f, (p, r) => p.z > 1f));
    }
}
