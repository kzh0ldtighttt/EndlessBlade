using UnityEngine;

/// <summary>Screen.safeArea를 앵커에 적용한다. 화면 크기/안전 영역이 바뀌면 갱신.</summary>
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    Rect _applied;
    Vector2Int _size;

    void Update()
    {
        var area = Screen.safeArea;
        var size = new Vector2Int(Screen.width, Screen.height);
        if (area == _applied && size == _size) return;
        _applied = area; _size = size;
        if (size.x == 0 || size.y == 0) return;
        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
        rt.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
