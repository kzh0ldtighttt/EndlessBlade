using System.Collections.Generic;
using UnityEngine;

/// <summary>커스터마이즈에서 넘어온 검(없으면 인스펙터의 기본 파츠)을 조립하고,
/// 정해진 길이로 맞춘 뒤 손잡이 중앙이 부모(Grip) 원점에 오게 놓는다.</summary>
[RequireComponent(typeof(SwordAssembly))]
public class HeldSword : MonoBehaviour
{
    [Tooltip("커스터마이즈를 거치지 않고 이 씬을 바로 실행할 때 쓸 파츠(첫 번째 = 칼날)")]
    [SerializeField] PartDefinition[] fallbackParts;
    [Tooltip("검 전체 길이(m). 모델 크기와 상관없이 이 길이로 맞춘다")]
    [SerializeField, Min(0.01f)] float length = 0.9f;

    readonly List<(PartDefinition def, Transform tr)> _parts = new List<(PartDefinition, Transform)>();

    void Start()
    {
        var assembly = GetComponent<SwordAssembly>();
        if (SwordLoadout.Current != null) SwordLoadout.Current.BuildInto(assembly);
        else if (fallbackParts.Length > 0)
        {
            assembly.AttachRoot(fallbackParts[0]);
            for (int i = 1; i < fallbackParts.Length; i++) assembly.AutoAttach(fallbackParts[i]);
        }
        Fit(assembly);
    }

    void Fit(SwordAssembly assembly)
    {
        var t = transform;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        if (!PreviewMath.LocalBounds(t.parent, t, out var all)) return;
        t.localScale = Vector3.one * (length / Mathf.Max(1e-4f, all.size.y));   // 칼날 축(+y) 길이 기준
        var grip = new Vector3(all.center.x, all.min.y, all.center.z) * t.localScale.x;   // 손잡이가 없으면 검 아래 끝
        assembly.CollectParts(_parts);
        foreach (var p in _parts)
            if (p.def.slot == PartSlot.Handle && PreviewMath.LocalBounds(t.parent, p.tr, out var h)) grip = h.center;
        t.localPosition = -grip;
    }
}
