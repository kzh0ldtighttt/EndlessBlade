using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>조수가 들 파츠 그림의 원본을 뽑는다: 상점과 같은 렌더(SwordPortrait)로 실제 크기 × 조수 그림 배율의 4배로 찍어 SourceArt에 저장.
/// 조립대 공급표(PartSupply)의 파츠가 늘거나 PartDefinition.scale이 바뀌면 다시 실행하고, 이어서 Tools/CharacterFrames/carry_frames.py로 윤곽선을 입힌다.</summary>
public static class AssistantPartSprites
{
    const string Supply = "Assets/_Project/Data/Contracts/PartSupply.asset", Out = "SourceArt/Characters/BlacksmithAssistant/Parts/Raw";
    const float PixelsPerMeter = 512f / 1.1947f * 4f;   // 조수 앞면 그림: 512px = 1.1947m
    const float Margin = 1.04f;                          // SwordPortrait의 여백

    [MenuItem("EndlessBlade/조수 파츠 그림 원본 뽑기")]
    public static void Run()
    {
        Directory.CreateDirectory(Out);
        foreach (var item in AssetDatabase.LoadAssetAtPath<SupplyTable>(Supply).items)
        {
            var part = item.part;
            bool lying = part.slot == PartSlot.Handle;   // 손잡이는 눕혀서
            var size = Size(part);
            if (lying) size = new Vector2(size.y, size.x);
            var target = new RenderTexture(Mathf.CeilToInt(size.x * Margin * PixelsPerMeter), Mathf.CeilToInt(size.y * Margin * PixelsPerMeter), 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            SwordPortrait.Render(part.prefab, part, lying ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity, target);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes($"{Out}/{part.name}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    static Vector2 Size(PartDefinition part)
    {
        var go = Object.Instantiate(part.prefab);
        go.transform.localScale = part.scale;
        PreviewMath.LocalBounds(go.transform, go.transform, out var bounds);
        Object.DestroyImmediate(go);
        return Vector2.Scale(bounds.size, part.scale);
    }
}
