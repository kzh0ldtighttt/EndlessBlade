using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>이번 프레임에 새로 눌린 화면 위치 하나(손가락 우선, 없으면 마우스 왼쪽). 한 번의 누름은 눌린 프레임에만 잡힌다.</summary>
public static class PointerPress
{
    public static bool TryGet(out Vector2 position)
    {
        var screen = Touchscreen.current;
        if (screen != null)
            for (int i = 0; i < screen.touches.Count; i++)
                if (screen.touches[i].press.wasPressedThisFrame) { position = screen.touches[i].position.ReadValue(); return true; }
        // 같은 누름이 마우스로도 들어오는 기기에서 두 번 처리하지 않게 터치가 없을 때만 마우스
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) { position = mouse.position.ReadValue(); return true; }
        position = default;
        return false;
    }
}
