using UnityEngine;

/// <summary>미리보기 프레이밍 계산.</summary>
public static class PreviewMath
{
    /// <summary>content의 모든 Renderer를 pivot 로컬 공간 AABB로 합친다. 없으면 false.</summary>
    public static bool LocalBounds(Transform pivot, Transform content, out Bounds result)
    {
        result = default;
        bool any = false;
        foreach (var r in content.GetComponentsInChildren<Renderer>())
        {
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = pivot.InverseTransformPoint(corner);
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return any;
    }

    /// <summary>피벗 원점 기준 가장 먼 점까지의 거리 (회전해도 잘리지 않는 반경).</summary>
    public static float Radius(Bounds b)
    {
        var far = Vector3.Max(b.max, -b.min);
        return far.magnitude;
    }

    /// <summary>반경 구가 가로·세로 모두 들어오는 직교 카메라 절반 높이.</summary>
    public static float OrthoSize(float radius, float aspect, float padding)
        => radius * padding / Mathf.Min(1f, Mathf.Max(0.01f, aspect));
}
