using NUnit.Framework;
using UnityEngine;

public class WheelStretchTests
{
    // 축 = x, 축 위 점 = (0, 0.18, 0)(바닥 피벗). 돌: 반지름 0.18, 두께 ±0.042. 축봉: 반지름 0.025, x 0.3까지.
    static readonly Vector3 Up = new Vector3(0f, 0.18f, 0f);
    static Vector3[] Wheel() => new[]
    {
        Up + new Vector3(-0.042f, 0.18f, 0f), Up + new Vector3(0.042f, -0.18f, 0f), Up + new Vector3(-0.042f, 0f, 0.18f), Up + new Vector3(0.042f, 0f, -0.18f),
        Up + new Vector3(0.3f, 0.025f, 0f), Up + new Vector3(-0.3f, -0.025f, 0f),
    };

    [Test]
    public void Measure_FindsStoneOnly()
    {
        WheelStretch.Measure(Wheel(), Up, Vector3.right, out float lo, out float hi, out float reach);
        Assert.AreEqual(-0.042f, lo, 1e-5f);
        Assert.AreEqual(0.042f, hi, 1e-5f);
        Assert.AreEqual(0.18f, reach, 1e-5f);
    }

    [Test]
    public void Apply_GrowsAwayFromCrankAndKeepsCrankSide()
    {
        var src = Wheel(); var dst = new Vector3[src.Length];
        WheelStretch.Measure(src, Up, Vector3.right, out float lo, out float hi, out _);
        WheelStretch.Apply(src, null, null, Vector3.right, Up, lo, hi, 0.1f, 0.03f, 0.01f, dst, null, null);
        Assert.AreEqual(-0.142f, dst[0].x, 1e-5f);   // 반대쪽 면만 0.1 밀림
        Assert.AreEqual(0.042f, dst[1].x, 1e-5f);    // 크랭크 쪽 면 그대로
        Assert.AreEqual(src[0].y, dst[0].y, 1e-6f);  // 반지름 그대로
        Assert.AreEqual(0.3f, dst[4].x, 1e-6f);      // 크랭크 쪽 축봉 끝 그대로
        Assert.AreEqual(-0.4f, dst[5].x, 1e-6f);     // 반대쪽 허브는 면과 함께
    }

    [Test]
    public void SlotCut_RemovesOnlyInsideBox()
    {
        // 바닥 사각형 x -1~1, z -1~1 (y 0). 상자 x 0~2, z -0.5~0.5 를 잘라 내면 넓이 4 - 0.5×... = 4 - 1(x 0~1, z ±0.5) = 3
        var pos = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
        var tris = new[] { 0, 1, 2, 0, 2, 3 };
        var box = new Bounds(); box.SetMinMax(new Vector3(0f, -0.1f, -0.5f), new Vector3(2f, 0.1f, 0.5f));
        var oPos = new System.Collections.Generic.List<Vector3>(); var oTris = new System.Collections.Generic.List<int>();
        SlotCut.Cut(pos, null, null, null, tris, box, oPos, new System.Collections.Generic.List<Vector3>(), new System.Collections.Generic.List<Vector2>(), new System.Collections.Generic.List<Vector4>(), oTris);
        float area = 0f;
        for (int i = 0; i < oTris.Count; i += 3)
        {
            var c = Vector3.Cross(oPos[oTris[i + 1]] - oPos[oTris[i]], oPos[oTris[i + 2]] - oPos[oTris[i]]);
            Assert.Greater(c.y, -1e-6f);   // 감은 방향 그대로(위를 향함)
            area += c.magnitude * 0.5f;
            var m = (oPos[oTris[i]] + oPos[oTris[i + 1]] + oPos[oTris[i + 2]]) / 3f;
            Assert.IsFalse(m.x > 0f && Mathf.Abs(m.z) < 0.5f, "상자 안 조각이 남음");
        }
        Assert.AreEqual(3f, area, 1e-4f);
    }

    [Test]
    public void WidthChange_GrownIsOnlyIncrease()
    {
        Assert.AreEqual(0.02f, new WheelWidthChange(0.084f, 0.104f).Grown, 1e-6f);
        Assert.AreEqual(0f, new WheelWidthChange(0.104f, 0.094f).Grown);
        Assert.IsFalse(new WheelWidthChange(0.1f, 0.1f).Changed);
    }

    [Test]
    public void CappedCrank_BigInputCannotJumpToMax()
    {
        var spin = new CrankSpin(4f, 2f, 0.25f, 0.3f, 1.2f, true, 0.35f, 1f, true);
        spin.Tick(1f / 60f, 0.5f);                      // 진입 직후 한 프레임에 화면 절반
        Assert.LessOrEqual(spin.Speed, 0.35f / 60f + 1e-6f);
        var weak = new CrankSpin(4f, 2f, 0.25f, 0.3f, 1.2f, true, 0.35f, 1f, true);
        for (int i = 0; i < 60; i++) weak.Tick(1f / 60f, 0.1f / 60f);   // 약하게 1초(화면 0.1)
        Assert.Greater(weak.Speed, 0f);                  // 멈춰 있을 땐 마찰이 없어 움직이기 시작
        float t = 0f;
        while (spin.Ratio < 0.9999f && t < 10f) { spin.Tick(1f / 60f, 10f / 60f); t += 1f / 60f; }   // 아주 세게 계속
        Assert.Greater(t, 2.5f);                         // 시간 기준 가속이라 약 3초에 걸쳐 오름
        Assert.AreEqual(1f, spin.Ratio, 1e-4f);          // 최고 속도는 그대로 닿음
        float stop = 0f;
        while (spin.Speed > 0f) { spin.Tick(1f / 60f, 0f, false); stop += 1f / 60f; }
        Assert.Less(stop, 2f);                           // 떼면 빨리 멈춤(releaseDrag)
    }
}
