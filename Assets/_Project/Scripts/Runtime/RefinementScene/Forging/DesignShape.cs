using UnityEngine;

/// <summary>도안 매핑의 입력 중 광석이 정하는 것(메시, 배치, 칼날 배율, 변형 크기).</summary>
public struct OreShapeSource
{
    public Mesh rock;
    public Matrix4x4 rockToPivot;
    public Quaternion bladeRotation;
    public float bladeScale;   // 완성 칼날 크기 / 칼날 파츠 크기
    public Vector3 flatSize, barSize;
    public int profileBins;

    public Vector3[] Points()
    {
        var points = rock.vertices;
        for (int i = 0; i < points.Length; i++) points[i] = rockToPivot.MultiplyPoint3x4(points[i]);
        return points;
    }
}

/// <summary>광석 하나와 도안 하나로 정해지는 형태(피벗 좌표): 완성 칼날의 자리·꼭짓점과 원석 → 칼날 변형 키.
/// 실행 중 준비(OreDesign)와 에디터의 매핑 계산(DesignMapBaker)이 같은 식을 쓴다.</summary>
public sealed class DesignShape
{
    public readonly Mesh Blade;
    public readonly Vector3 Position, Scale;
    public readonly Matrix4x4 BladeToPivot;
    public readonly Vector3[] Points;
    public readonly Vector3[][] Keys;
    public readonly float[] U;
    public readonly float Floor;
    /// <summary>원석 꼭짓점의 마지막 형태(칼날 윤곽).</summary>
    public Vector3[] Final => Keys[OreShapes.KeyCount - 1];

    public DesignShape(in OreShapeSource source, Vector3[] rockPoints, PartDefinition part)
    {
        Blade = part.prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
        Scale = part.scale * source.bladeScale;
        Position = BladeDesign.Position(source.bladeRotation, Blade, Scale);
        BladeToPivot = Matrix4x4.TRS(Position, source.bladeRotation, Scale);
        Points = Blade.vertices;
        for (int i = 0; i < Points.Length; i++) Points[i] = BladeToPivot.MultiplyPoint3x4(Points[i]);
        var profile = BladeProfile.Measure(Points, source.profileBins);
        Floor = profile.Floor;
        Keys = OreShapes.BuildKeys(rockPoints, source.flatSize, source.barSize, profile, out U);
    }
}
