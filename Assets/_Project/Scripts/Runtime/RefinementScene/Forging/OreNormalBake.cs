using UnityEngine;

/// <summary>완성 칼날 노멀 맵을 원석 표면 기준으로 바꿔 원석 UV에 한 번 굽고(최종 형태 기준), 표면 혼합값만큼 평평한 노멀에서 섞은 텍스처를 낸다.
/// 원석과 칼날은 UV·표면 방향(탄젠트)이 달라 칼날 노멀 맵을 그대로 못 쓴다. 원석 정점 ↔ 칼날 정점 대응 = 같은 쪽을 보는(법선이 facing 이상 같은) 가장 가까운 칼날 정점:
/// 칼날이 얇아 그냥 가장 가까운 정점은 반대 면이 잡혀 노멀이 옆으로 누운 얼룩이 생겼다(없으면 그냥 가장 가까운 정점).</summary>
public sealed class OreNormalBake
{
    const int BakePass = 3, BlendPass = 4;
    const float Facing = 0.3f;
    static readonly int Progress = Shader.PropertyToID("_Progress");
    readonly Material _material;
    readonly RenderTexture _baked, _blended;
    float _shown = -1f;

    /// <summary>원석 렌더러 normalTexture에 넣을 섞인 노멀(원석 UV).</summary>
    public Texture Texture => _blended;

    /// <param name="rock">원석 메시(UV0·삼각형만 씀)</param>
    /// <param name="map">미리 계산한 Map(null = 지금 계산)</param>
    public OreNormalBake(Shader shader, Mesh rock, DesignShape shape, ushort[] map, Texture normalMap, int width, int height)
    {
        _material = new Material(shader);
        var mesh = FinalMesh(rock, shape.Final);
        mesh.RecalculateTangents();   // 실행 중 원석(OreView.Apply)과 같은 계산 → 같은 표면 기준
        var uv = shape.Blade.uv; var tangents = shape.Blade.tangents;
        float flip = shape.BladeToPivot.determinant < 0f ? -1f : 1f;
        var pivotNormals = PivotNormals(shape);
        map ??= Map(shape.Final, mesh.normals, shape.Points, pivotNormals);
        int count = map.Length;
        var uv1 = new Vector2[count]; var bn = new Vector3[count]; var bt = new Vector4[count];
        for (int i = 0; i < count; i++)
        {
            int j = map[i];
            uv1[i] = uv[j];
            bn[i] = pivotNormals[j];
            var t = shape.BladeToPivot.MultiplyVector(tangents[j]).normalized;
            bt[i] = new Vector4(t.x, t.y, t.z, tangents[j].w * flip);
        }
        mesh.SetUVs(1, uv1);
        mesh.SetUVs(2, bn);
        mesh.SetUVs(3, bt);
        _baked = OreSurfaceBlend.Bake(_material, BakePass, mesh, normalMap, width, height, RenderTextureReadWrite.Linear, "Blade normal in ore UV");
        Object.Destroy(mesh);
        _blended = OreSurfaceBlend.Target("Forging normal", width, height, RenderTextureReadWrite.Linear);
        Apply(0f);
    }

    /// <summary>원석 꼭짓점(마지막 형태)마다 같은 쪽을 보는 가장 가까운 칼날 꼭짓점.</summary>
    public static ushort[] Map(Mesh rock, DesignShape shape)
    {
        var mesh = FinalMesh(rock, shape.Final);
        var map = Map(shape.Final, mesh.normals, shape.Points, PivotNormals(shape));
        Object.DestroyImmediate(mesh);   // 에디터에서만 부름
        return map;
    }

    public static ushort[] Map(Vector3[] target, Vector3[] targetNormals, Vector3[] blade, Vector3[] bladeNormals)
    {
        var map = new ushort[target.Length];
        for (int i = 0; i < map.Length; i++) map[i] = (ushort)Nearest(target[i], targetNormals[i], blade, bladeNormals);
        return map;
    }

    static Mesh FinalMesh(Mesh rock, Vector3[] final)
    {
        var mesh = new Mesh { indexFormat = rock.indexFormat };
        mesh.SetVertices(final);
        mesh.SetUVs(0, rock.uv);
        mesh.SetTriangles(rock.triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    static Vector3[] PivotNormals(DesignShape shape)
    {
        var normals = shape.Blade.normals;
        var matrix = shape.BladeToPivot.inverse.transpose;   // 비균일 스케일(칼날 길이 축)이라 법선은 역전치로
        for (int j = 0; j < normals.Length; j++) normals[j] = matrix.MultiplyVector(normals[j]).normalized;
        return normals;
    }

    static int Nearest(Vector3 point, Vector3 normal, Vector3[] points, Vector3[] normals)
    {
        int best = -1, any = 0;
        float bestDistance = float.PositiveInfinity, anyDistance = float.PositiveInfinity;
        for (int j = 0; j < points.Length; j++)
        {
            float distance = (points[j] - point).sqrMagnitude;
            if (distance < anyDistance) { anyDistance = distance; any = j; }
            if (distance < bestDistance && Vector3.Dot(normals[j], normal) >= Facing) { bestDistance = distance; best = j; }
        }
        return best >= 0 ? best : any;
    }

    /// <summary>progress = 표면 혼합값(0 = 평평, 1 = 구운 칼날 노멀).</summary>
    public void Apply(float progress)
    {
        if (progress == _shown) return;
        _shown = progress;
        _material.SetFloat(Progress, progress);
        var active = RenderTexture.active;
        Graphics.Blit(_baked, _blended, _material, BlendPass);
        RenderTexture.active = active;
    }

    public void Dispose()
    {
        foreach (var rt in new[] { _baked, _blended })
            if (rt) { rt.Release(); Object.Destroy(rt); }
        if (_material) Object.Destroy(_material);
    }
}
