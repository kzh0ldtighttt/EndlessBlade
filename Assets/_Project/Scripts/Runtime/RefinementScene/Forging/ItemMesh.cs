using System.Collections.Generic;
using UnityEngine;

/// <summary>물건의 보이는 메시를 재서 전체 상자·가장 낮은 점·부피(ItemShape)를 만든다. 입력이 들어왔을 때만 부른다.</summary>
public static class ItemMesh
{
    static readonly List<Vector3> Points = new List<Vector3>();
    static readonly List<int> Corners = new List<int>();

    /// <summary>지금 회전에서 center부터 보이는 가장 낮은 점까지의 높이. 기울어진 물건은 상자 모서리가 비어 있어 실제 꼭짓점으로 잰다.</summary>
    public static float Low(Transform item, OreView ore, Vector3 center)
    {
        float low = float.MaxValue;
        if (ore) foreach (var p in ore.ShapePoints) low = Mathf.Min(low, (item.rotation * p).y + item.position.y);
        foreach (var filter in item.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.TryGetComponent(out MeshRenderer r) || !r.enabled || !filter.sharedMesh) continue;
            var m = filter.transform.localToWorldMatrix;
            if (filter.sharedMesh.isReadable) filter.sharedMesh.GetVertices(Points);
            else
            {
                var b = filter.sharedMesh.bounds;
                Points.Clear();
                for (int i = 0; i < 8; i++) Points.Add(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
            }
            foreach (var p in Points) low = Mathf.Min(low, m.m10 * p.x + m.m11 * p.y + m.m12 * p.z + m.m13);
        }
        return low < float.MaxValue ? center.y - low : 0f;
    }

    /// <summary>보이는 메시의 토막 상자들.</summary>
    public static ItemShape Shape(Transform item, Bounds bounds)
    {
        var shape = new ItemShape(bounds);
        var toItem = Matrix4x4.TRS(item.position, item.rotation, Vector3.one).inverse;
        foreach (var filter in item.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.TryGetComponent(out MeshRenderer r) || !r.enabled || !filter.sharedMesh) continue;
            var mesh = filter.sharedMesh;
            var m = toItem * filter.transform.localToWorldMatrix;
            if (!mesh.isReadable) return ItemShape.Block(bounds);
            mesh.GetVertices(Points);
            for (int i = 0; i < Points.Count; i++) Points[i] = m.MultiplyPoint3x4(Points[i]);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                mesh.GetTriangles(Corners, s);
                for (int i = 0; i + 2 < Corners.Count; i += 3)
                {
                    Vector3 a = Points[Corners[i]], b = Points[Corners[i + 1]], c = Points[Corners[i + 2]];
                    shape.Edge(a, b);
                    shape.Edge(b, c);
                    shape.Edge(c, a);
                }
            }
        }
        return shape.Boxes.Length > 0 ? shape : ItemShape.Block(bounds);
    }

    /// <summary>보이는 전체 크기(물건 자세 기준 m, 가드·손잡이 포함).</summary>
    public static Bounds Measure(Transform item, out OreView ore)
    {
        bool any = item.TryGetComponent(out ore);
        var result = any ? ore.ShapeBounds : default;
        var toItem = Matrix4x4.TRS(item.position, item.rotation, Vector3.one).inverse;
        foreach (var r in item.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled) continue;
            var b = r.localBounds;
            var m = toItem * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (any) result.Encapsulate(p); else result = new Bounds(p, Vector3.zero);
                any = true;
            }
        }
        return result;
    }
}
