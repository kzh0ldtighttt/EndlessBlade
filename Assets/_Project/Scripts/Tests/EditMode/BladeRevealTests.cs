using NUnit.Framework;
using UnityEngine;

public class BladeRevealTests
{
    static void Box(out Vector3[] v, out int[] t)
    {
        var m = GameObject.CreatePrimitive(PrimitiveType.Cube);   // 1m 상자(-0.5 ~ 0.5), 닫힌 메쉬
        var mesh = m.GetComponent<MeshFilter>().sharedMesh;
        v = mesh.vertices; t = mesh.triangles;
        Object.DestroyImmediate(m);
    }

    [Test]
    public void OutsideOrNearPoints_StartInside_DeepPointsStay()
    {
        Box(out var rock, out var tris);
        var blade = new[] { new Vector3(0.1f, 0.52f, 0.2f), new Vector3(-0.2f, 0.499f, 0.1f), new Vector3(0f, 0f, 0f), new Vector3(0.7f, 0.1f, 0f) };
        var start = BladeReveal.InsideStart(blade, rock, tris, 0.003f);
        Assert.That(Vector3.Distance(start[0], new Vector3(0.1f, 0.497f, 0.2f)), Is.LessThan(1e-4f), "밖으로 나온 점은 안쪽 gap으로");
        Assert.That(Vector3.Distance(start[1], new Vector3(-0.2f, 0.497f, 0.1f)), Is.LessThan(1e-4f), "gap보다 가까운 점도 안쪽 gap으로");
        Assert.AreEqual(blade[2], start[2], "충분히 안쪽이면 그대로");
        Assert.That(Vector3.Distance(start[3], new Vector3(0.497f, 0.1f, 0f)), Is.LessThan(1e-4f), "옆면 밖은 옆면 안쪽으로");
    }
}
