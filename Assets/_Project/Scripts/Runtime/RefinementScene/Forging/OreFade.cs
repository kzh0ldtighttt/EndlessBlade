using UnityEngine;

/// <summary>최종 냉각 동안 원석 → 칼날 외형 전환(0 = 원석만, 1 = 칼날만). 원석은 투명 재질로 바꿔 HeatGlow가 불투명도를 낮추고,
/// 칼날은 원석 밖으로 나온 부분을 원석 안쪽에서 시작해 제자리로 펴면서 드러난다(BladeReveal). 끝나면 칼날 원본 메쉬로 되돌린다.</summary>
public sealed class OreFade
{
    readonly MeshFilter _blade;
    readonly Renderer _rock;
    readonly Mesh _original, _mesh;
    readonly Vector3[] _start, _end, _work;

    public OreFade(MeshFilter blade, MeshFilter rock, Material fadeMaterial, float gap)
    {
        _blade = blade;
        _rock = rock.GetComponent<Renderer>();
        var mats = _rock.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = fadeMaterial;
        _rock.sharedMaterials = mats;   // PropertyBlock(표면 텍스처·열색)은 그대로 남는다

        _original = blade.sharedMesh;
        _end = _original.vertices;
        var toWorld = blade.transform.localToWorldMatrix;   // 칼날은 축마다 스케일이 달라 월드에서 잰다
        var world = new Vector3[_end.Length];
        for (int i = 0; i < world.Length; i++) world[i] = toWorld.MultiplyPoint3x4(_end[i]);
        var rockMesh = rock.sharedMesh;
        var rockPoints = rockMesh.vertices;
        var rockNormals = rockMesh.normals;
        var rockToWorld = rock.transform.localToWorldMatrix;
        for (int i = 0; i < rockPoints.Length; i++)
        {
            rockPoints[i] = rockToWorld.MultiplyPoint3x4(rockPoints[i]);
            rockNormals[i] = rockToWorld.MultiplyVector(rockNormals[i]).normalized;
        }
        _start = BladeReveal.InsideStart(world, rockPoints, rockNormals, gap);
        var toBlade = blade.transform.worldToLocalMatrix;
        for (int i = 0; i < _start.Length; i++) _start[i] = toBlade.MultiplyPoint3x4(_start[i]);

        _mesh = Object.Instantiate(_original);   // 노멀·탄젠트는 원본 그대로(끝에 원본으로 돌아갈 때 음영이 튀지 않게)
        _mesh.MarkDynamic();
        _work = new Vector3[_end.Length];
        blade.sharedMesh = _mesh;
        Apply(0f);
    }

    public void Apply(float progress)
    {
        if (!_mesh) return;
        if (progress >= 1f) { Dispose(); return; }
        for (int i = 0; i < _work.Length; i++) _work[i] = Vector3.LerpUnclamped(_start[i], _end[i], progress);
        _mesh.SetVertices(_work);
    }

    public void Dispose()
    {
        if (!_mesh) return;
        _blade.sharedMesh = _original;
        _rock.enabled = false;
        Object.Destroy(_mesh);
    }
}
