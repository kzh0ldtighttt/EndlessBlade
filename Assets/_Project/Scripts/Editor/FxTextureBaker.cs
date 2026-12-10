using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>부착 이펙트용 투명 텍스처(섬광/불티/별)를 코드로 그려 PNG로 저장한다. 흰색 + 알파 모양.</summary>
public static class FxTextureBaker
{
    public static Texture2D Flash(string path) => Bake(path, 128, (x, y) =>
    {
        float r2 = x * x + y * y;
        float core = Mathf.Exp(-r2 / 0.012f), halo = 0.35f * Mathf.Exp(-r2 / 0.06f);
        float rays = 0.5f * (Mathf.Exp(-x * x / 0.0006f) + Mathf.Exp(-y * y / 0.0006f)) * Mathf.Exp(-r2 / 0.2f);   // 십자 광선
        return core + halo + rays;
    });

    public static Texture2D Spark(string path) => Bake(path, 64, (x, y) =>
    {
        float r2 = x * x + y * y;
        return Mathf.Exp(-r2 / 0.02f) + 0.3f * Mathf.Exp(-r2 / 0.15f);
    });

    public static Texture2D Star(string path) => Bake(path, 64, (x, y) =>
    {
        float r2 = x * x + y * y;
        float arms = Mathf.Exp(-x * x / 0.004f) * Mathf.Exp(-y * y / 0.3f) + Mathf.Exp(-y * y / 0.004f) * Mathf.Exp(-x * x / 0.3f);   // 4갈래 반짝임
        return Mathf.Exp(-r2 / 0.01f) + arms;
    });

    static Texture2D Bake(string path, int n, System.Func<float, float, float> alpha)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
                float edge = Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) / 0.05f);   // 사각 가장자리가 보이지 않게
                tex.SetPixel(i, j, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x, y)) * edge));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;   // 압축하면 옅은 번짐이 계단(원판)처럼 보인다
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
