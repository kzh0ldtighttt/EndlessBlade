using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>미리보기 RawImage 위 입력: 1손가락/좌클릭 드래그=검 축 회전, 2손가락=핀치 줌+이동, 우클릭 드래그=이동, 휠=줌, 더블 탭/더블 좌클릭=초기화.</summary>
public class PreviewInputHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    [SerializeField] SwordPreviewView view;
    [SerializeField] float degreesPerPixel = 0.25f;
    [SerializeField] float wheelZoomStep = 1.15f;

    bool _moved;   // 이번 누름에서 드래그가 있었으면 클릭(더블 탭 초기화)으로 치지 않는다
    readonly Dictionary<int, Vector2> _pointers = new Dictionary<int, Vector2>(2);

    public void OnPointerDown(PointerEventData e) { _moved = false; if (_pointers.Count < 2) _pointers[e.pointerId] = e.position; }
    public void OnPointerUp(PointerEventData e) { _pointers.Remove(e.pointerId); }

    public void OnPointerClick(PointerEventData e)
    {
        if (!_moved && e.button == PointerEventData.InputButton.Left && e.clickCount >= 2) view.ResetViewSmooth();   // 회전/줌/이동 모두 부드럽게 초기값으로
    }

    public void OnDrag(PointerEventData e)
    {
        if (GamePause.BlocksInput) return;   // 정지 전에 시작한 드래그가 정지 중에 검을 돌리지 않게
        _moved = true;
        if (e.button == PointerEventData.InputButton.Right) { view.PanByScreen(e.delta); return; }   // PC: 우클릭 드래그=이동
        if (!_pointers.TryGetValue(e.pointerId, out var prev)) return;
        if (_pointers.Count == 1)
        {
            var d = e.position - prev;
            view.Orbit.RotateSpin(-d.x * degreesPerPixel);
        }
        else
        {
            Vector2 other = default;
            foreach (var kv in _pointers) if (kv.Key != e.pointerId) other = kv.Value;
            float before = Vector2.Distance(prev, other), after = Vector2.Distance(e.position, other);
            if (before > 1f) view.Orbit.ZoomBy(after / before);
            view.PanByScreen((e.position - prev) * 0.5f);   // 두 손가락 중점의 이동 = 검 위치 이동
        }
        _pointers[e.pointerId] = e.position;
    }

    public void OnScroll(PointerEventData e)
        => view.Orbit.ZoomBy(e.scrollDelta.y > 0 ? wheelZoomStep : 1f / wheelZoomStep);
}
