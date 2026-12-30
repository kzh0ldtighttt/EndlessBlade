using NUnit.Framework;
using UnityEngine;

public class GrindBandTests
{
    const float Blade = 0.6f, Reference = 0.084f, Rate = 0.02f;

    /// <summary>같은 최대 회전 속도에서 덜 갈린 칼날 가운데에 폭 전체가 닿을 때 1초 동안 오르는 전체 연마율.</summary>
    [TestCase(0.084f, 0.02f)]
    [TestCase(0.126f, 0.03f)]
    [TestCase(0.168f, 0.04f)]
    public void FullContact_ScalesWithWidth(float width, float perSecond) => Assert.AreEqual(perSecond, GrindOneSecond(0.5f, width), 1e-4f);

    [Test]
    public void WideWheel_HalfOffTheTip_CountsOnlyOverlap()
    {
        float u = 1f;   // 168mm 숫돌 가운데가 칼끝 → 칼날에 84mm만 겹침
        Assert.AreEqual(0.084f, GrindBand.Contact(u, 0.168f, Blade, out _, out _), 1e-5f);
        Assert.AreEqual(0.02f, GrindOneSecond(u, 0.168f), 1e-4f);
    }

    [Test]
    public void FullyGroundBand_AddsNothing()
    {
        var map = new GrindMap(Uniform(64));
        float overlap = GrindBand.Contact(0.5f, 0.168f, Blade, out float from, out float to);
        for (int i = 0; i < 400; i++) map.Apply(0, from, to, GrindBand.Amount(Rate, 1f, 0.05f, overlap, Reference));
        float before = map.Progress;
        Assert.AreEqual(0f, map.Apply(0, from, to, GrindBand.Amount(Rate, 1f, 0.05f, overlap, Reference)));
        Assert.AreEqual(before, map.Progress);
    }

    /// <summary>숫돌이 슴베 경계에 걸치면 몸체 쪽만 갈리고, 몸체를 다 갈면(슴베는 그대로) 100%.</summary>
    [Test]
    public void Tang_IsNeverGround_AndDoesNotCount()
    {
        const float tang = 0.125f;
        Assert.AreEqual(0f, GrindBand.Contact(0.02f, 0.084f, Blade, out _, out _, tang));   // 슴베만 닿음
        Assert.AreEqual(0.042f, GrindBand.Contact(tang, 0.084f, Blade, out float from, out float to, tang), 1e-5f);
        Assert.AreEqual(tang, from, 1e-6f);
        var area = Uniform(64);
        for (int i = 0; i < area.Length; i++) if (GrindBand.InTang(i % 64, 64, tang)) area[i] = 0f;
        var map = new GrindMap(area);
        Assert.AreEqual(0, GrindMap.Percent(map.Progress));
        for (int face = 0; face < 2; face++) for (int i = 0; i < 100; i++) map.Apply(face, tang, 1f, 0.05f);
        Assert.AreEqual(100, GrindMap.Percent(map.Progress));
        Assert.AreEqual(0f, map.Level[0]);
    }

    [Test]
    public void WheelWidth_IgnoresAxleRod()
    {
        var pts = new[] { new Vector3(0.18f, 0f, -0.042f), new Vector3(-0.18f, 0f, 0.042f), new Vector3(0.02f, 0f, 0.3f), new Vector3(0f, 0.02f, -0.2f) };
        Assert.AreEqual(0.084f, GrindBand.WheelWidth(pts, Vector3.forward), 1e-5f);
    }

    static float GrindOneSecond(float u, float width)
    {
        var map = new GrindMap(Uniform(64));
        float overlap = GrindBand.Contact(u, width, Blade, out float from, out float to);
        for (int i = 0; i < 50; i++) map.Apply(0, from, to, GrindBand.Amount(Rate, 1f, 0.02f, overlap, Reference));
        return map.Progress;
    }

    static float[] Uniform(int bins)
    {
        var a = new float[bins * 2];
        for (int i = 0; i < a.Length; i++) a[i] = 1f;
        return a;
    }
}
