using UnityEngine;

/// <summary>불꽃 입자의 수명 색에서 색조만 빼, 재질 색으로 불 색을 정할 수 있게 한다.</summary>
public static class FireColors
{
    /// <summary>수명 색을 가장 노란 때 = 흰색, 붉은 때 = 그만큼 붉은색으로 바꾼다(끝으로 갈수록 붉어지는 변화와 투명도는 그대로).</summary>
    public static void Neutralize(ParticleSystem system)
    {
        var module = system.colorOverLifetime;
        var from = module.color.gradient ?? module.color.gradientMax;
        var keys = from.colorKeys;
        float peak = 0.01f;
        foreach (var k in keys) peak = Mathf.Max(peak, k.color.g);
        for (int i = 0; i < keys.Length; i++)
        {
            float g = keys[i].color.g / peak;
            keys[i].color = new Color(1f, g, g);
        }
        var to = new Gradient { mode = from.mode };
        to.SetKeys(keys, from.alphaKeys);
        module.color = to;
    }
}
