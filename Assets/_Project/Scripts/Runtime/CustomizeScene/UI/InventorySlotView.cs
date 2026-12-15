using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 인벤토리 한 칸. 마우스는 누르는 즉시, 터치는 touchHoldSeconds 이상 누르고 있으면 Pressed를 올린다(짧은 터치는 선택 안 됨).
/// 파츠는 3D 렌더 썸네일로 보여 준다.
/// </summary>
public class InventorySlotView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] RawImage thumb;
    [SerializeField] float touchHoldSeconds = 0.4f;
    public int Index { get; set; }
    public event Action<int, InputDevice, int> Pressed;   // (칸 번호, 누른 장치, 터치 ID — 마우스는 0)

    bool _pending;
    float _held;
    InputDevice _device;
    int _touchId;

    public void OnPointerDown(PointerEventData e)
    {
        var x = e as ExtendedPointerEventData;
        _device = x?.device; _touchId = x != null ? x.touchId : 0;
        bool touch = x != null && x.pointerType == UIPointerType.Touch;
        if (!touch) { Pressed?.Invoke(Index, _device, 0); return; }
        _pending = true; _held = 0f;
    }

    public void OnPointerUp(PointerEventData e) => _pending = false;
    public void OnPointerExit(PointerEventData e) => _pending = false;

    void Update()
    {
        if (!_pending) return;
        _held += Time.deltaTime;   // 일시 정지 중엔 길게 누르기도 멈춤
        if (_held < touchHoldSeconds) return;
        _pending = false;
        Pressed?.Invoke(Index, _device, _touchId);
    }

    public void Show(Texture texture)
    {
        thumb.enabled = texture != null;
        thumb.texture = texture;
    }
}
