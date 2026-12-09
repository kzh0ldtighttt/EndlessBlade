using UnityEngine;

/// <summary>PartInventory를 만들어 슬롯 UI에 표시하고, 슬롯 입력을 PartPlacementController로 전달한다.</summary>
public class PartInventoryView : MonoBehaviour
{
    [SerializeField] PartDefinition[] parts;
    [SerializeField] InventorySlotView[] slots;
    [SerializeField] PartPlacementController placement;
    [SerializeField] PartThumbnailRenderer thumbnails;

    public PartInventory Inventory { get; private set; }
    public PartDefinition[] Parts => parts;
    public Texture ThumbnailOf(PartDefinition def) => thumbnails.Get(def);

    void Awake()
    {
        Inventory = new PartInventory(slots.Length, parts);
        Inventory.Changed += Refresh;
        for (int i = 0; i < slots.Length; i++) { slots[i].Index = i; slots[i].Pressed += placement.OnSlotPressed; }
    }

    void Start() { Refresh(); }   // 썸네일 렌더는 모든 Awake가 끝난 뒤

    void OnDestroy() { if (Inventory != null) Inventory.Changed -= Refresh; }

    void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var def = Inventory.Get(i);
            slots[i].Show(def != null ? thumbnails.Get(def) : null);
        }
    }
}
