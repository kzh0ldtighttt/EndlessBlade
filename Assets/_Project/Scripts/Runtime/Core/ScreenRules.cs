using System.Collections.Generic;
using UnityEngine;

/// <summary>화면 모드. 저장 값이자 환경설정 버튼 순서이므로 순서를 바꾸지 말 것.</summary>
public enum ScreenMode { Full, Window, Borderless }

/// <summary>해상도 목록 정리와 화면 모드별 해상도 선택(Screen을 읽지 않는 순수 로직). 크기는 (가로, 세로) 픽셀.</summary>
public static class ScreenRules
{
    /// <summary>주사율만 다른 같은 크기를 하나로 모으고 작은 것부터 늘어놓는다.</summary>
    public static List<Vector2Int> Unique(IEnumerable<Vector2Int> sizes)
    {
        var list = new List<Vector2Int>(new HashSet<Vector2Int>(sizes));
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list;
    }

    /// <summary>size가 목록에 있으면 그 순서, 없으면 size 안에 들어가는 가장 큰 것, 그것도 없으면 가장 작은 것(0).</summary>
    public static int Nearest(List<Vector2Int> sizes, Vector2Int size)
    {
        int best = 0;
        for (int i = 0; i < sizes.Count; i++)
            if (sizes[i].x <= size.x && sizes[i].y <= size.y) best = i;
        return best;
    }

    /// <summary>mode로 바꿀 때 쓸 해상도. saved = 그 모드에서 마지막으로 쓴 값(없으면 null), sizes = Unique로 정리한 지원 목록.
    /// 테두리 없는 창은 항상 데스크톱 크기. 창모드를 처음 쓰면 제목 줄이 화면 밖으로 나가지 않게 데스크톱보다 작은 것 중 가장 큰 것.</summary>
    public static Vector2Int Pick(ScreenMode mode, Vector2Int? saved, List<Vector2Int> sizes, Vector2Int desktop)
    {
        if (mode == ScreenMode.Borderless || sizes.Count == 0) return desktop;
        var want = saved ?? (mode == ScreenMode.Window ? desktop - Vector2Int.one : desktop);
        return sizes[Nearest(sizes, want)];
    }

    public static string Label(Vector2Int size) => size.x + " × " + size.y;
}
