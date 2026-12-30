using System;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>광석 하나에서 도안 하나를 단조하는 데 필요한 것(변형 키, 표면 혼합 텍스처, 발광 재질). 화면에 보이는 것은 건드리지 않고 Step마다 한 단계씩 준비한다.</summary>
public sealed class OreDesign : IDisposable
{
    public readonly PartDefinition Part;
    public DesignShape Shape { get; private set; }
    public OreSurfaceBlend Surface { get; private set; }
    public Material Material { get; private set; }

    readonly Material _blade;
    DesignMaps.Entry _map;
    int _step;

    public OreDesign(PartDefinition part)
    {
        Part = part;
        _blade = part.prefab.GetComponentInChildren<MeshRenderer>().sharedMaterial;
    }

    /// <summary>한 단계 진행. 다 준비됐으면 true. rock = 실행 중 원석 메시(UV·삼각형), template = 발광 재질(없으면 칼날 재질).</summary>
    public bool Step(in OreShapeSource source, Vector3[] rockPoints, Mesh rock, DesignMaps maps, Material template, Texture oreTexture, Texture oreOrm)
    {
        switch (_step++)
        {
            case 0:
                Shape = new DesignShape(source, rockPoints, Part);
                return false;
            case 1:
                Material = BladeDesign.HeatMaterial(template ? template : _blade, _blade);
                _map = maps ? maps.Find(source.rock, Part, Shape.Points.Length) : null;
                if (_map == null) Debug.LogWarning($"도안 매핑이 없어 실행 중에 계산함: {source.rock.name} – {Part.name} (메뉴 EndlessBlade/도안 매핑 다시 만들기)");
                Surface = new OreSurfaceBlend(Material, rock, Shape, _map?.color, oreTexture, oreOrm);
                return false;
            default:
                Surface.BakeNormal(Shape, _map?.normal);
                return true;
        }
    }

    public void Dispose()
    {
        Surface?.Dispose();
        if (Material) Object.Destroy(Material);
    }
}
