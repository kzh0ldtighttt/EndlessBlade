using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>인벤토리 한 칸. 누르는 즉시 Pressed를 올리고, 파츠는 3D 렌더 썸네일로 보여 준다.</summary>
public class InventorySlotView : MonoBehaviour, IPointerDownHandler
{
    [SerializeField] RawImage thumb;
    public int Index { get; set; }
    public event Action<int, InputDevice> Pressed;   // (칸 번호, 누른 장치)

    public void OnPointerDown(PointerEventData e) => Pressed?.Invoke(Index, (e as ExtendedPointerEventData)?.device);

    public void Show(Texture texture)
    {
        thumb.enabled = texture != null;
        thumb.texture = texture;
    }
}
