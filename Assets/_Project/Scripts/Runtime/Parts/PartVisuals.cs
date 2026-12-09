using System.Collections.Generic;
using UnityEngine;

public static class PartVisuals
{
    static readonly int Metallic = Shader.PropertyToID("metallicFactor");
    static readonly int Roughness = Shader.PropertyToID("roughnessFactor");
    static readonly int BaseColor = Shader.PropertyToID("baseColorFactor");
    public static readonly int Emissive = Shader.PropertyToID("emissiveFactor");

    public static void SetLayer(GameObject go, int layer)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    /// <summary>그림자를 드리우지도 받지도 않게 한다 (들고 있는 모델/미리보기용).</summary>
    public static void NoShadows(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    /// <summary>glTF 재질(기본은 무광: metallic 0, roughness 1)에 파츠별 광택/색 톤/보석 발광을 덮어쓴다. 재질 에셋은 건드리지 않는다.</summary>
    public static void ApplyGloss(GameObject go, PartDefinition def)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.GetPropertyBlock(block);
            block.SetFloat(Metallic, def.metallic);
            block.SetFloat(Roughness, def.roughness);
            block.SetColor(BaseColor, def.tint);
            block.SetColor(Emissive, def.sparkle ? def.sparkleColor * 0.2f : Color.black);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>원본 텍스처는 유지한 채 반투명 재질로 바꾼다.</summary>
    public static void MakeGhost(GameObject go, Material ghost, Color tint)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var src = r.sharedMaterials;
            var mats = new Material[src.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var m = new Material(ghost);
                var tex = FindBaseTexture(src[i]);
                if (tex != null) m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", tint);
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    /// <summary>MakeGhost가 만든 재질을 해제한다 (오브젝트 파괴 전에 호출).</summary>
    public static void DestroyGhost(GameObject go)
    {
        if (!go) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials) if (m) Object.Destroy(m);
    }

    static Texture FindBaseTexture(Material m)
    {
        if (m == null) return null;
        foreach (var n in m.GetTexturePropertyNames())
        {
            var l = n.ToLowerInvariant();
            if (l.Contains("base") || l.Contains("maintex")) { var t = m.GetTexture(n); if (t != null) return t; }
        }
        return null;
    }
}
