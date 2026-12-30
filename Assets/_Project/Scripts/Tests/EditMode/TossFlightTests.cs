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

    [Test]
    public void Arc_RisesAndEndsAtTheSpot()
    {
        var to = new Vector3(0.6f, 0.05f, 0f);
        var f = TossFlight.Arc(Vector3.up, Quaternion.identity, to, Quaternion.identity, 0.1f, Gravity);
        Assert.AreEqual(Vector3.up, f.At(0f).position);
        Assert.Less(Vector3.Distance(to, f.End), 1e-4f);
        float high = 0f;
        for (float t = 0f; t < f.Seconds; t += TossFlight.Step) high = Mathf.Max(high, f.At(t).position.y);
        Assert.Greater(high, 1.05f);
        Assert.IsTrue(f.Hits((p, r) => p.x > 0.5f));
        Assert.IsFalse(f.Hits((p, r) => p.x > 0.7f));
    }

    [Test]
    public void Arc_UpToAHigherTop_ComesDownOntoIt()
    {
        var to = new Vector3(0.6f, 1.25f, 0f);
        var f = TossFlight.Arc(Vector3.up, Quaternion.identity, to, Quaternion.identity, 0.35f, Gravity);
        Assert.Less(Vector3.Distance(to, f.End), 1e-4f);
        Assert.Less(Vector3.Distance(to, f.At(f.Seconds - TossFlight.Step).position), 0.05f, "끝에서 튀어 오르지 않음");
        Assert.Greater(f.At(f.Seconds - TossFlight.Step).position.y, to.y - 1e-3f, "위에서 내려앉음");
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
