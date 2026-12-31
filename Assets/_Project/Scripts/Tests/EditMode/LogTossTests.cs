using NUnit.Framework;
using UnityEngine;

/// <summary>화구에 던진 장작: 미는 속도 그대로 떠나고, 솟지 않으며, 턱·옆벽·투입구를 지나간다.</summary>
public class LogTossTests
{
    const float Length = 0.306f, Radius = 0.03825f;
    static readonly Rect Bed = new Rect(-0.42f, -0.28f, 0.82f, 0.7f);
    static readonly HearthShape Hearth = new HearthShape
    {
        inside = Rect.MinMaxRect(-0.46f, -0.45f, 0.43f, 0.55f), floor = 0.7f, lipZ = 0.48f, lipHeight = 0.8f,
        portZ = -0.15f, portWidth = 0.26f, portBottom = 0.86f, portTop = 1.1f
    };
    static readonly Pose Front = new Pose(new Vector3(0.03f, 1.05f, 0.55f), Quaternion.Euler(0f, 90f, 0f));
    static readonly Pose Side = new Pose(new Vector3(-0.82f, 1f, -0.15f), Quaternion.Euler(0f, 90f, 0f));

    [Test]
    public void Release_ContinuesThePush_AndNeverRises()
    {
        var toss = new LogToss(Front, new Vector3(0.1f, 0.745f, 0f), Vector3.forward, 9.8f);
        const float dt = 1e-3f;
        var last = (LogToss.Push(Vector3.zero, Front.position, toss.Velocity, 0.4f, 1f) - LogToss.Push(Vector3.zero, Front.position, toss.Velocity, 0.4f, 1f - dt / 0.4f)) / dt;
        var first = (toss.At(dt / toss.seconds).position - toss.At(0f).position) / dt;
        Assert.Less(Vector3.Distance(last, first), 0.05f, "놓는 순간 속도가 이어짐");
        for (int i = 1; i <= 50; i++) Assert.LessOrEqual(toss.At(i / 50f).position.y, toss.At((i - 1) / 50f).position.y + 1e-5f);
        Assert.Less(Vector3.Distance(toss.At(1f).position, new Vector3(0.1f, 0.745f, 0f)), 1e-4f);
    }

    /// <summary>낙차만큼 자유 낙하한다(등속으로 미끄러지거나 천천히 떨어지지 않음). 수평 빠르기는 끝까지 같다.</summary>
    [TestCase(0.745f)]
    [TestCase(0.9f)]
    public void Fall_SpeedsUpByGravity(float height)
    {
        var toss = new LogToss(Front, new Vector3(0.1f, height, -0.1f), Vector3.forward, 9.8f);
        Assert.AreEqual(Mathf.Sqrt(2f * (Front.position.y - height) / 9.8f), toss.seconds, 1e-4f);
        Assert.AreEqual(0f, toss.Velocity.y, 1e-4f);
        var half = toss.At(0.5f).position;
        Assert.AreEqual((Front.position.y - height) * 0.25f, Front.position.y - half.y, 1e-4f, "절반 시간에 낙차의 1/4");
        Assert.AreEqual((Front.position.z - 0.1f) * 0.5f, half.z, 1e-4f, "수평은 절반");
    }

    /// <summary>손 높이와 거의 같은 자리에도 정해진 최소 시간으로 닿는다.</summary>
    [Test]
    public void TinyDrop_StillTakesTime()
    {
        var at = new Vector3(0.1f, Front.position.y - 0.001f, 0f);
        var toss = new LogToss(Front, at, Vector3.forward, 9.8f);
        Assert.Greater(toss.seconds, 0.1f);
        Assert.Less(Vector3.Distance(at, toss.At(1f).position), 1e-4f);
    }

    /// <summary>더미가 놓는 곳보다 높이 쌓여 어쩔 수 없을 때도 등속으로 떠오르지 않고 휘어 닿는다.</summary>
    [Test]
    public void HigherPile_IsReachedByAnArc()
    {
        var at = new Vector3(0f, Side.position.y + 0.05f, -0.15f);
        var toss = new LogToss(Side, at, Vector3.right, 9.8f, 0.55f);
        Assert.Less(Vector3.Distance(at, toss.At(1f).position), 1e-4f);
        Assert.Greater(toss.At(0.5f).position.y, Side.position.y + 0.025f + 1e-3f, "가운데가 직선보다 높음");
    }

    [Test]
    public void Hearth_FindsLipAndPortFrame()
    {
        Assert.AreEqual(0f, Hearth.Overlap(new Pose(new Vector3(0f, 0.745f, 0f), Quaternion.identity), Length, Radius));
        Assert.Greater(Hearth.Overlap(new Pose(new Vector3(0f, 0.745f, 0.4f), Quaternion.identity), Length, Radius), 0f, "턱에 걸침");
        Assert.AreEqual(0f, Hearth.Overlap(new Pose(new Vector3(-0.5f, 0.98f, -0.15f), Side.rotation), Length, Radius), "투입구를 지나는 중");
        Assert.Greater(Hearth.Overlap(new Pose(new Vector3(-0.5f, 0.98f, 0.1f), Side.rotation), Length, Radius), 0f, "투입구 옆 벽");
    }

    /// <summary>ForgeLogs.Aim처럼 열 번 안에 걸리지 않는 자리를 찾는다(빈 화구~9개, 정면과 옆).</summary>
    [Test]
    public void AlmostEveryThrow_HasAClearPath([Values(true, false)] bool front)
    {
        int blocked = 0, thrown = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var rng = new System.Random(seed);
            var heap = new LogHeap(Bed, Hearth.floor, Length, Radius);
            for (int n = 0; n < 10; n++)
            {
                LogHeap.Lying spot = default;
                bool clear = false;
                for (int i = 0; i < 10 && !clear; i++)
                {
                    spot = heap.Throw(rng, 3, Hearth.Reach(front ? Front : Side, front ? 0f : 0.55f));
                    clear = new LogToss(front ? Front : Side, spot.at, spot.Axis, 9.8f, front ? 0f : 0.55f).Overlap(Hearth, Length, Radius) <= 0f;
                }
                heap.Add(spot);
                thrown++;
                if (!clear) blocked++;
            }
        }
        Assert.Less(blocked, thrown * 0.05f, "길이 막힌 비율");
    }
}
