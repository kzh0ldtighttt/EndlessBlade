using NUnit.Framework;
using UnityEngine;

/// <summary>무작위로 던져 쌓은 장작: 화구 안에 머물고, 뜨지 않고, 아래 것이 빠지면 내려앉는다.</summary>
public class LogHeapTests
{
    const float Floor = 0.7f, Length = 0.306f, Radius = 0.03825f;
    static readonly Rect Bed = new Rect(-0.42f, -0.28f, 0.82f, 0.7f);

    static LogHeap Pile(int seed, int count)
    {
        var rng = new System.Random(seed);
        var heap = new LogHeap(Bed, Floor, Length, Radius);
        for (int i = 0; i < count; i++) heap.Add(heap.Throw(rng, 8));
        return heap;
    }

    static void AssertInside(LogHeap heap, string label)
    {
        for (int i = 0; i < heap.Count; i++)
            foreach (float end in new[] { -0.5f, 0.5f })
            {
                var p = heap[i].at + heap[i].Axis * (Length * end);
                Assert.IsTrue(p.x >= Bed.xMin && p.x <= Bed.xMax && p.z >= Bed.yMin && p.z <= Bed.yMax, label + " 벽 밖 " + p);
                Assert.GreaterOrEqual(p.y, Floor + Radius - 0.01f, label + " 바닥 아래");
                Assert.Less(p.y, 1.3f, label + " 너무 높이 쌓임");
            }
    }

    [Test]
    public void TenLogs_StayInHearth_AndDoNotFloat()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var heap = Pile(seed, 10);
            AssertInside(heap, "seed " + seed);
            for (int i = 0; i < heap.Count; i++) Assert.Less(Clearance(heap, i), 0.01f, "seed " + seed + " 장작 " + i + "이 떠 있음");
        }
    }

    [Test]
    public void OldestBurnsOut_RestSettleWithoutLiningUp()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var heap = Pile(seed, 10);
            while (heap.Count > 1)
            {
                float yaw = heap[1].yaw;
                heap.RemoveOldest();
                Assert.AreEqual(yaw, heap[0].yaw, "방향은 그대로");
                AssertInside(heap, "seed " + seed);
            }
            Assert.AreEqual(Floor + Radius, heap[0].at.y, 0.001f, "마지막 하나는 바닥에");
        }
    }

    [Test]
    public void LowerLogBurnsDown_UpperFollows()
    {
        var heap = new LogHeap(Bed, Floor, Length, Radius);
        heap.Add(new LogHeap.Lying { at = Vector3.zero });
        heap.Add(new LogHeap.Lying { at = Vector3.zero, yaw = Mathf.PI * 0.5f });
        Assert.AreEqual(Floor + 3f * Radius, heap[1].at.y, 0.001f);
        heap.Thin(0, 0.4f);
        Assert.AreEqual(Floor + 1.8f * Radius, heap[1].at.y, 0.001f, "낮아진 만큼 내려앉음");
        Assert.AreEqual(Floor + Radius, heap[0].at.y, 0.001f, "낮아진 장작의 자리는 그대로");
        heap.RemoveOldest();
        Assert.AreEqual(Floor + Radius, heap[0].at.y, 0.001f);
    }

    [Test]
    public void Throws_DifferEachTime()
    {
        var heap = new LogHeap(Bed, Floor, Length, Radius);
        var rng = new System.Random(1);
        var a = heap.Throw(rng, 8);
        var b = heap.Throw(rng, 8);
        Assert.Greater(Vector3.Distance(a.at, b.at) + Mathf.Abs(a.yaw - b.yaw), 0.01f);
    }

    /// <summary>i번 장작 겉면에서 바닥이나 먼저 놓인 장작까지 가장 가까운 거리.</summary>
    static float Clearance(LogHeap heap, int i)
    {
        float min = float.MaxValue;
        for (int u = -20; u <= 20; u++)
        {
            var p = heap[i].at + heap[i].Axis * (Length * u / 40f);
            min = Mathf.Min(min, p.y - Floor - Radius);
            for (int j = 0; j < i; j++)
                for (int v = -20; v <= 20; v++) min = Mathf.Min(min, Vector3.Distance(p, heap[j].at + heap[j].Axis * (Length * v / 40f)) - 2f * Radius);
        }
        return min;
    }
}
