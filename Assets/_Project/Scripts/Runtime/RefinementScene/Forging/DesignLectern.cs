using System;
using UnityEngine;

/// <summary>진열대 옆 도안서: 조준 + E로 지금 광석의 도안(칼날)을 다음 것으로 넘긴다. 첫 타격 전(타수 0)에만 바뀌고 첫 타격 뒤에는 그 광석의 도안이 고정된다.
/// 도안은 광석(OreView)이 갖고 있어 내려놓거나 다른 광석으로 바꿔도 그대로다. 기본 양피지 한 장 위에 지금 광석 도안의 완성 검 윤곽만 바꿔 겹친다.</summary>
public class DesignLectern : MonoBehaviour
{
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    [Serializable]
    public class Design
    {
        public PartDefinition blade;
        [Tooltip("양피지 위에 겹칠 이 도안의 윤곽 그림(투명 PNG, 완성 검 외형을 딴 것)")]
        public Texture outline;
    }

    [SerializeField] WorkStation station;
    [SerializeField] OreSet ores;
    [SerializeField] ForgingController forging;
    [Tooltip("모든 도안(첫 번째 = 고르지 않았을 때의 기본 칼날). 특수 검은 고를 수 없고, 맡은 검의 도안으로 보일 때만 쓰임")]
    [SerializeField] Design[] designs;
    [Tooltip("양피지 위 윤곽 면(기본 양피지 위에 겹친 투명 면, 윤곽 텍스처를 PropertyBlock으로 바꿈, URP Lit)")]
    [SerializeField] Renderer outline;
    [Tooltip("도안이 바뀔 때 나는 소리(환경설정 볼륨은 SfxVolume이 곱함)")]
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip flip;
    [SerializeField, Range(0f, 1f)] float flipVolume = 0.8f;

    MaterialPropertyBlock _block;

    public WorkStation Station => station;
    /// <summary>모든 칼날(수리 의뢰 추첨 대상, 특수 검 포함).</summary>
    public PartDefinition[] AllBlades => Array.ConvertAll(designs, d => d.blade);
    /// <summary>고를 수 있는 칼날들(수주 추첨 대상, 특수 검 제외).</summary>
    public PartDefinition[] Blades => Array.FindAll(AllBlades, b => !b.IsSpecial);
    /// <summary>지금 광석의 도안을 바꿀 수 있음(아직 한 번도 치지 않음).</summary>
    public bool CanChange => designs.Length > 1 && forging.Unstruck && !ores.Current.IsFinished;

    /// <summary>지금 양피지에 그린 도안의 칼날 아이콘(PartDefinition.grindIcon). 도안을 바꿀 수 없어도 같음.</summary>
    public Texture ShownIcon
    {
        get
        {
            var blade = designs[IndexOf(ores.Current.Design)].blade;
            return blade ? blade.grindIcon : null;
        }
    }

    /// <summary>ray가 양피지(윤곽 면)에 닿음.</summary>
    public bool Faces(Ray ray) => outline.enabled && outline.bounds.IntersectRay(ray);

    void OnEnable() => ores.Changed += Show;
    void OnDisable() => ores.Changed -= Show;
    void Start() => Show();

    public void Next()
    {
        if (!CanChange) return;
        var ore = ores.Current;
        var before = ore.Design;
        int from = IndexOf(before), i = from;
        do i = (i + 1) % designs.Length; while (i != from && designs[i].blade.IsSpecial);
        ore.SelectDesign(designs[i].blade);
        Show();
        if (ore.Design != before && sfx && flip) sfx.PlayOneShot(flip, flipVolume);   // 광석 교체로 표시만 갱신될 때(Show)는 나지 않음
    }

    int IndexOf(PartDefinition blade)
    {
        for (int i = 0; i < designs.Length; i++) if (designs[i].blade == blade) return i;
        return 0;
    }

    void Show()
    {
        var line = designs[IndexOf(ores.Current.Design)].outline;
        outline.enabled = line;
        if (!line) return;
        _block ??= new MaterialPropertyBlock();
        outline.GetPropertyBlock(_block);
        _block.SetTexture(BaseMap, line);
        outline.SetPropertyBlock(_block);
    }
}
