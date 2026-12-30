using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>열린 재련 씬의 광석–도안 조합마다 정점 매핑(DesignMaps)을 미리 계산하고, 메시·배율이 바뀌어 낡은 조합을 찾는다(전송 검사가 부름).</summary>
public static class DesignMapBaker
{
    const string Path = "Assets/_Project/Data/DesignMaps.asset";
    const int Version = 1;   // 매핑 계산식을 바꾸면 올릴 것

    [MenuItem("EndlessBlade/도안 매핑 다시 만들기")]
    static void Menu() => Debug.Log("[DesignMapBaker] " + Bake());

    public static string Bake()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "플레이 중에는 만들 수 없음";
        var maps = AssetDatabase.LoadAssetAtPath<DesignMaps>(Path);
        if (!maps) AssetDatabase.CreateAsset(maps = ScriptableObject.CreateInstance<DesignMaps>(), Path);
        var entries = new List<DesignMaps.Entry>();
        foreach (var (ore, blade) in Needed())
        {
            var source = ore.ShapeSource;
            if (entries.Any(e => e.rock == source.rock && e.blade == blade)) continue;   // 같은 광석 모델을 쓰는 칸
            var shape = new DesignShape(source, source.Points(), blade);
            entries.Add(new DesignMaps.Entry
            {
                rock = source.rock, blade = blade, inputs = Inputs(source, blade), bladeVertices = shape.Points.Length,
                color = OreSurfaceBlend.Map(shape.Final, shape.Points), normal = OreNormalBake.Map(source.rock, shape)
            });
        }
        maps.entries = entries.ToArray();
        EditorUtility.SetDirty(maps);
        AssetDatabase.SaveAssetIfDirty(maps);
        return entries.Count + "개 조합";
    }

    public static IEnumerable<string> Stale()
    {
        foreach (var (ore, blade) in Needed())
        {
            var source = ore.ShapeSource;
            var entry = ore.Maps ? ore.Maps.entries.FirstOrDefault(e => e.rock == source.rock && e.blade == blade) : null;
            if (entry == null || entry.inputs != Inputs(source, blade)) yield return $"도안 매핑이 없거나 낡음(메뉴 EndlessBlade/도안 매핑 다시 만들기): {ore.name} – {blade.name}";
        }
    }

    /// <summary>실제로 만들어질 수 있는 조합: 광석은 고를 수 있는 도안, 손님 검 칸은 모든 도안, 그리고 저마다의 처음 도안.</summary>
    static IEnumerable<(OreView ore, PartDefinition blade)> Needed()
    {
        var lectern = Object.FindAnyObjectByType<DesignLectern>(FindObjectsInactive.Include);
        var set = Object.FindAnyObjectByType<OreSet>(FindObjectsInactive.Include);
        for (int i = 0; i < set.Count; i++)
            foreach (var blade in (set.IsLoan(i) ? lectern.AllBlades : lectern.Blades).Append(set[i].FinishedPart).Distinct())
                yield return (set[i], blade);
    }

    static string Inputs(OreShapeSource s, PartDefinition part)
    {
        var blade = part.prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
        var hash = new Hash128();
        hash.Append(Version);
        hash.Append(s.rock.vertices);
        hash.Append(s.rock.triangles);
        hash.Append(blade.vertices);
        hash.Append(blade.normals);
        hash.Append(new[] { s.rockToPivot });
        hash.Append(new[] { s.bladeRotation });
        hash.Append(new[] { part.scale * s.bladeScale, s.flatSize, s.barSize });
        hash.Append(s.profileBins);
        return hash.ToString();
    }
}
