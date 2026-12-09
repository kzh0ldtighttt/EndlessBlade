using UnityEngine;

/// <summary>게임 커서를 커스텀 아이콘으로 바꾼다 (터치 기기에서는 표시되지 않는다).</summary>
public class CursorController : MonoBehaviour
{
    [SerializeField] Texture2D cursor;
    [SerializeField] Vector2 hotspot;   // 텍스처 좌상단 기준 픽셀

    void Start() { Cursor.SetCursor(cursor, hotspot, CursorMode.Auto); }
    void OnDestroy() { Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); }
}
