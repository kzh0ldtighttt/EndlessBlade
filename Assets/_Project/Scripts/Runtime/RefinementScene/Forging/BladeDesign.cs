using UnityEngine;

/// <summary>도안(칼날 파츠)을 원석의 완성 칼날 자리에 놓는 계산과 그 칼날의 발광 재질 사본.
/// 칼날은 파츠 크기 × 씬 배율로 키우고(회전은 씬 값 그대로: 파츠 +y = 칼끝 → 원석 +z), 폭·길이 가운데를 피벗에, 바닥면을 피벗 높이에 맞춘다.
/// 발광 재질은 기본 발광 재질(같은 셰이더·키워드라 빌드에 변형이 포함됨)을 복제하고 텍스처만 고른 칼날 것으로 바꾼다(다른 칼날의 텍스처·UV를 쓰지 않게).</summary>
public static class BladeDesign
{
    public static void Place(Transform finished, Mesh mesh, Vector3 scale)
    {
        finished.localScale = scale;
        var m = Matrix4x4.TRS(Vector3.zero, finished.localRotation, scale);
        var b = mesh.bounds;
        Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
            var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, corner));
            lo = Vector3.Min(lo, p);
            hi = Vector3.Max(hi, p);
        }
        finished.localPosition = new Vector3(-(lo.x + hi.x) * 0.5f, -lo.y, -(lo.z + hi.z) * 0.5f);
    }

    /// <summary>template(기본 발광 재질) 사본에 source(고른 칼날 재질)의 텍스처를 넣는다. source에 없는 텍스처는 비운다.</summary>
    public static Material HeatMaterial(Material template, Material source)
    {
        var m = new Material(template) { name = template.name + " (" + source.name + ")" };
        foreach (int id in template.GetTexturePropertyNameIDs())
            m.SetTexture(id, source.HasTexture(id) ? source.GetTexture(id) : null);
        return m;
    }

    /// <summary>렌더러 PropertyBlock에 재질 텍스처를 고정한다(감상 복제본이 나타나는 동안 쓰는 공용 투명 재질에도 이 칼날 텍스처가 보이게).</summary>
    public static void PinTextures(Renderer renderer, Material material)
    {
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        foreach (int id in material.GetTexturePropertyNameIDs())
        {
            var t = material.GetTexture(id);
            if (t) block.SetTexture(id, t);
        }
        renderer.SetPropertyBlock(block);
    }
}
