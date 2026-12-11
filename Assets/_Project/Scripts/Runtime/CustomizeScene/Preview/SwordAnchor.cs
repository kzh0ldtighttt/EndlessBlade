using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 검의 기본 위치·자세를 씬에서 직접 잡는 기준점 (SwordPreviewRig의 자식).
/// 편집 모드에서만 기본 조립 상태의 검 미리보기를 띄운다(저장 안 됨). 플레이 중에는 SwordPreviewView가 이 Transform을 읽기만 한다.
/// </summary>
[ExecuteAlways]
public class SwordAnchor : MonoBehaviour
{
    [SerializeField] PartPlacementController placement;   // 칼날(startPart)
    [SerializeField] PartInventoryView inventory;         // 나머지 파츠(플레이 시작 때 프레임을 맞추는 조립과 같게)

    GameObject _preview;
    /// <summary>편집 모드 미리보기 검의 반경(플레이 때 SwordPreviewView가 계산하는 값과 같은 방식). 없으면 0.</summary>
    public float Radius { get; private set; }
    public PartPlacementController Placement => placement;
    /// <summary>편집 모드 미리보기 조립(없으면 null).</summary>
    public SwordAssembly Assembly { get; private set; }
    /// <summary>블레이드 에디터로 불러와 파츠를 인스펙터에서 수정할 수 있는 상태.</summary>
    public bool Editable { get; private set; }

    // 블레이드 에디터가 미리보기에서만 갈아 끼운 파츠(가드·핸들). 인벤토리·플레이에는 영향 없음, 저장 안 됨.
    readonly Dictionary<PartSlot, PartDefinition> _previewSwaps = new Dictionary<PartSlot, PartDefinition>();

    void OnEnable() => Build(false);

    /// <summary>미리보기에서 같은 종류 파츠를 def로 교체해 다시 조립한다(잠금 상태 유지).</summary>
    public void SetPreviewPart(PartDefinition def)
    {
        if (def == null) return;
        _previewSwaps[def.slot] = def;
        Rebuild(Editable);
    }

    /// <summary>미리보기에 쓰이는 slot 파츠(교체한 것 우선, 없으면 인벤토리의 첫 파츠).</summary>
    public PartDefinition PreviewPart(PartSlot slot)
    {
        if (_previewSwaps.TryGetValue(slot, out var d)) return d;
        if (inventory != null) foreach (var p in inventory.Parts) if (p != null && p.slot == slot) return p;
        return null;
    }

    /// <summary>블레이드 에디터의 불러오기: 시작 칼날로 미리보기를 다시 조립한다. editable이면 파츠 수정 잠금을 푼다.</summary>
    public void Rebuild(bool editable)
    {
        OnDisable();
        Build(editable);
    }

    void Build(bool editable)
    {
        Editable = false;
        if (Application.isPlaying || placement == null || placement.StartPart == null) return;
        _preview = new GameObject("SwordAnchor_Preview") { layer = gameObject.layer };
        _preview.transform.SetParent(transform, false);
        var assembly = Assembly = _preview.AddComponent<SwordAssembly>();
        assembly.AttachRoot(placement.StartPart);
        var used = new HashSet<PartSlot>();
        if (inventory != null)
            foreach (var p in inventory.Parts)
            {
                if (p == null) continue;
                if (p.slot != PartSlot.Ornament && _previewSwaps.TryGetValue(p.slot, out var swap))
                {
                    if (!used.Add(p.slot)) continue;   // 교체한 종류는 한 번만
                    assembly.AutoAttach(swap);
                }
                else assembly.AutoAttach(p);
            }
        foreach (var kv in _previewSwaps) if (!used.Contains(kv.Key)) assembly.AutoAttach(kv.Value);
        // 플레이와 같게 조립된 검의 중앙을 기준점에 맞춘다. 플레이는 회전 전(Pivot 회전 없음) 상태로 재므로 잠시 회전을 풀고 잰다.
        var rot = transform.localRotation;
        transform.localRotation = Quaternion.identity;
        if (PreviewMath.LocalBounds(transform, _preview.transform, out var b))
        {
            _preview.transform.localPosition -= b.center;
            if (PreviewMath.LocalBounds(transform, _preview.transform, out b)) Radius = PreviewMath.Radius(b);
        }
        transform.localRotation = rot;
        var flags = editable ? HideFlags.DontSave : HideFlags.DontSave | HideFlags.NotEditable;
        foreach (var t in _preview.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = flags;
        Editable = editable;
    }

    void OnDisable()
    {
        if (_preview) DestroyImmediate(_preview);
        Radius = 0f;
        Assembly = null;
        Editable = false;
    }
}
