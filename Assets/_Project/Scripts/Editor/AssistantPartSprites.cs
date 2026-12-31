using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>조수가 들 파츠·장작·도구 그림의 원본을 뽑는다: 상점과 같은 렌더(SwordPortrait)로 실제 크기 × 조수 그림 배율의 4배로 찍어 SourceArt에 저장.
/// 조립대 공급표(PartSupply)의 파츠가 늘거나 PartDefinition.scale이 바뀌면 다시 실행하고, 이어서 Tools/CharacterFrames/carry_frames.py로 윤곽선을 입힌다.</summary>
public static class AssistantPartSprites
{
    const string Supply = "Assets/_Project/Data/Contracts/PartSupply.asset", Log = "Assets/_Project/Art/Models/Refinement/BurningLog/BurningLog.glb", Out = "SourceArt/Characters/BlacksmithAssistant/Parts/Raw";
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
            var size = Size(part.prefab, part.scale);
            Shoot(part.name, part.prefab, part, lying ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity, lying ? new Vector2(size.y, size.x) : size);
        }
        var log = AssetDatabase.LoadAssetAtPath<GameObject>(Log);
        var body = Size(log, Vector3.one);
        Shoot("Firewood", log, null, Quaternion.identity, body);   // 모델의 길이 = x
    }

    /// <summary>집게·망치를 눕힌 그림. 열린 RefinementScene의 거치대에 놓인 도구를 그대로 찍는다(크기·집게 모양은 씬에 있음).</summary>
    [MenuItem("EndlessBlade/조수 도구 그림 원본 뽑기")]
    public static void RunTools()
    {
        Directory.CreateDirectory(Out);
        Tool("Hammer", Object.FindAnyObjectByType<HammerRig>().GetComponent<MeshFilter>().gameObject, Quaternion.Euler(90f, 0f, 0f), false);
        Tool("Tongs", Object.FindAnyObjectByType<TongsJaw>().gameObject, Quaternion.LookRotation(Vector3.right, Vector3.back), true);
    }

    /// <summary>조수 전용 집게·망치(조수 거치대, 0.8배·구리)를 같은 방식으로 찍는다.</summary>
    [MenuItem("EndlessBlade/조수 전용 도구 그림 원본 뽑기")]
    public static void RunOwnTools()
    {
        Directory.CreateDirectory(Out);
        Tool("AssistantHammer", GameObject.Find("AssistantHammer"), Quaternion.Euler(90f, 0f, 0f), false);
        Tool("AssistantTongs", GameObject.Find("AssistantTongs"), Quaternion.LookRotation(Vector3.right, Vector3.back), true);
    }

    static void Tool(string name, GameObject source, Quaternion turn, bool alongZ)
    {
        var copy = Object.Instantiate(source);   // 손 모형·잔상처럼 꺼진 것과 메시가 아닌 것은 뺌
        foreach (var t in copy.GetComponentsInChildren<Transform>(true))
            if (t && t != copy.transform && !(t.gameObject.activeInHierarchy && t.GetComponentInChildren<MeshRenderer>())) Object.DestroyImmediate(t.gameObject);
        var scale = source.transform.lossyScale;
        copy.transform.localScale = Vector3.one;
        PreviewMath.LocalBounds(copy.transform, copy.transform, out var bounds);
        copy.transform.localScale = scale;
        copy.transform.rotation = Quaternion.identity;
        var size = Vector3.Scale(bounds.size, scale);
        Shoot(name, copy, null, turn, alongZ ? new Vector2(size.z, size.x) : new Vector2(size.x, size.z));
        Object.DestroyImmediate(copy);
    }

    static void Shoot(string name, GameObject model, PartDefinition part, Quaternion turn, Vector2 size)
    {
        var target = new RenderTexture(Mathf.CeilToInt(size.x * Margin * PixelsPerMeter), Mathf.CeilToInt(size.y * Margin * PixelsPerMeter), 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        SwordPortrait.Render(model, part, turn, target);
        var before = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
        RenderTexture.active = before;
        File.WriteAllBytes($"{Out}/{name}.png", image.EncodeToPNG());
        Object.DestroyImmediate(image);
        target.Release();
        Object.DestroyImmediate(target);
    }

    static Vector3 Size(GameObject model, Vector3 scale)
    {
        var go = Object.Instantiate(model);
        go.transform.localScale = scale;
        PreviewMath.LocalBounds(go.transform, go.transform, out var bounds);
        Object.DestroyImmediate(go);
        return Vector3.Scale(bounds.size, scale);
    }
}
