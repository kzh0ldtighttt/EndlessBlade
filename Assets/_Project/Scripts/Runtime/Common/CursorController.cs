using UnityEngine;

/// <summary>게임 커서를 커스텀 아이콘으로 바꾼다 (터치 기기에서는 표시되지 않는다).
/// 처음 생긴 하나만 남아 씬이 바뀌어도 유지되므로, 어느 씬에서 시작해도 같은 커서를 쓴다.
/// 하드웨어 커서라 화면 크기는 OS가 정한다 — 크기를 바꾸려면 원본 이미지를 바꿀 것.</summary>
public class CursorController : MonoBehaviour
{
    [SerializeField] Texture2D cursor;
    [SerializeField] Vector2 hotspot;   // 텍스처 좌상단 기준 픽셀

    static CursorController _instance;

    void Awake()
    {
        if (_instance != null) { Destroy(gameObject); return; }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        if (cursor) Cursor.SetCursor(cursor, hotspot, CursorMode.Auto);
    }

    void OnDestroy()
    {
        if (_instance != this) return;
        _instance = null;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
    }
}
