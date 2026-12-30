using System;
using UnityEngine;

/// <summary>광석–도안 조합별로 미리 계산한 정점 매핑(원석 꼭짓점 → 칼날 꼭짓점 번호). 메뉴 EndlessBlade/도안 매핑 다시 만들기가 채운다.</summary>
public class DesignMaps : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public Mesh rock;
        public PartDefinition blade;
        public string inputs;            // 계산에 쓴 메시·배율 등의 해시(바뀌면 전송 검사가 알림)
        public int bladeVertices;
        public ushort[] color, normal;   // 색 = 가장 가까운 꼭짓점, 노멀 = 같은 쪽을 보는 가장 가까운 꼭짓점
    }

    public Entry[] entries = Array.Empty<Entry>();

    /// <summary>쓸 수 있는 매핑(없거나 꼭짓점 수가 다르면 null).</summary>
    public Entry Find(Mesh rock, PartDefinition blade, int bladeVertices)
    {
        foreach (var e in entries)
            if (e.rock == rock && e.blade == blade)
                return e.color.Length == rock.vertexCount && e.normal.Length == rock.vertexCount && e.bladeVertices == bladeVertices ? e : null;
        return null;
    }
}
