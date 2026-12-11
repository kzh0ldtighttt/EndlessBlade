using System.Collections.Generic;
using UnityEngine;

/// <summary>커스터마이즈에서 넘어온 검(없으면 인스펙터의 기본 파츠)을 조립하고,
/// 정해진 길이로 맞춘 뒤 손잡이 중앙이 부모(Grip) 원점에 오게 놓는다.
/// 씬에 미리 놓아 둔 검(에디터 미리보기)은 시작할 때 지우고 다시 조립한다.</summary>
[RequireComponent(typeof(SwordAssembly))]
public class HeldSword : MonoBehaviour
{
    [Tooltip("커스터마이즈를 거치지 않고 이 씬을 바로 실행할 때 쓸 파츠(첫 번째 = 칼날). 에디터 미리보기도 이 파츠로 만든다")]
    [SerializeField] PartDefinition[] fallbackParts;
    [Tooltip("검 전체 길이(m). 모델 크기와 상관없이 이 길이로 맞춘다")]
    [SerializeField, Min(0.01f)] float length = 0.9f;

    readonly List<(PartDefinition def, Transform tr)> _parts = new List<(PartDefinition, Transform)>();
    Vector3 _bladeLo, _bladeHi;   // 칼날 시작(가드 쪽)·칼끝, 부모(Grip) 로컬

    void Start() => Build();

    /// <summary>자식(미리보기 포함)을 지우고 검을 조립한다. 에디터에서 부르면 기본 파츠로 미리보기를 만든다.</summary>
    public void Build()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i).gameObject;
            c.SetActive(false);   // 바운드 계산에서 즉시 빠지도록
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        }
        var assembly = GetComponent<SwordAssembly>();
        if (Application.isPlaying && SwordLoadout.Current != null) SwordLoadout.Current.BuildInto(assembly);
        else if (fallbackParts.Length > 0)
        {
            assembly.AttachRoot(fallbackParts[0]);
            for (int i = 1; i < fallbackParts.Length; i++) assembly.AutoAttach(fallbackParts[i]);
        }
        Fit(assembly);
    }

    /// <summary>칼날 위 지점(0 = 칼날 시작, 1 = 칼끝)의 부모(Grip) 로컬 위치.</summary>
    public Vector3 BladePoint(float k) => Vector3.Lerp(_bladeLo, _bladeHi, k);

    void Fit(SwordAssembly assembly)
    {
        var t = transform;
        t.localPosition = Vector3.zero;
        t.localScale = Vector3.one;
        t.rotation = Quaternion.identity;   // 월드 축에 맞춘 채 재야 렌더러 바운드가 부풀지 않는다
        if (!PreviewMath.LocalBounds(t, t, out var all)) { t.localRotation = Quaternion.identity; return; }
        float s = length / Mathf.Max(1e-4f, all.size.y);   // 칼날 축(+y) 길이 기준
        var grip = new Vector3(all.center.x, all.min.y, all.center.z);   // 손잡이가 없으면 검 아래 끝
        _bladeLo = grip;
        _bladeHi = new Vector3(all.center.x, all.max.y, all.center.z);
        assembly.CollectParts(_parts);
        foreach (var p in _parts)
        {
            if (!PreviewMath.LocalBounds(t, p.tr, out var b)) continue;
            if (p.def.slot == PartSlot.Handle) grip = b.center;
            else if (p.def.slot == PartSlot.Blade) { _bladeLo = new Vector3(b.center.x, b.min.y, b.center.z); _bladeHi = new Vector3(b.center.x, b.max.y, b.center.z); }
        }
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one * s;
        t.localPosition = -grip * s;
        _bladeLo = (_bladeLo - grip) * s;
        _bladeHi = (_bladeHi - grip) * s;
    }
}
