using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>한 손가락(또는 마우스 왼쪽)의 짧은 탭과 드래그를 구분한다. 일정 거리 이상 움직이면 드래그, 그 전에 떼면 탭.
/// 터치가 있으면 마우스는 무시한다(같은 누름이 두 번 들어오는 기기 대비).</summary>
public sealed class PointerGesture
{
    readonly float _threshold;   // 화면 높이 비율
    bool _down, _dragging;
    Vector2 _start;

    /// <summary>마지막으로 읽은 화면 위치(탭이면 뗀 위치).</summary>
    public Vector2 Position { get; private set; }

    public PointerGesture(float dragThreshold) { _threshold = dragThreshold; }

    /// <summary>이번 프레임 결과. tap = 드래그 없이 뗌, drag = 드래그 중 이번 프레임 이동량(픽셀).</summary>
    public void Poll(out bool tap, out Vector2 drag)
    {
        tap = false;
        drag = Vector2.zero;
        if (!Read(out bool pressed, out bool released, out Vector2 pos)) { _down = false; return; }
        if (pressed)
        {
            _down = true;
            _dragging = false;
            _start = Position = pos;
            if (released) { _down = false; tap = true; }   // 한 프레임 안에 누르고 뗌
            return;
        }
        if (!_down) return;
        if (!_dragging && (pos - _start).magnitude > _threshold * Screen.height) _dragging = true;
        if (_dragging) drag = pos - Position;
        Position = pos;
        if (!released) return;
        _down = false;
        tap = !_dragging;
    }

    static bool Read(out bool pressed, out bool released, out Vector2 pos)
    {
        var screen = Touchscreen.current;
        if (screen != null)
        {
            var t = screen.primaryTouch;
            if (t.press.isPressed || t.press.wasReleasedThisFrame || t.press.wasPressedThisFrame)
            {
                pressed = t.press.wasPressedThisFrame;
                released = t.press.wasReleasedThisFrame;
                pos = t.position.ReadValue();
                return true;
            }
        }
        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame))
        {
            pressed = mouse.leftButton.wasPressedThisFrame;
            released = mouse.leftButton.wasReleasedThisFrame;
            pos = mouse.position.ReadValue();
            return true;
        }
        pressed = released = false;
        pos = default;
        return false;
    }
}
