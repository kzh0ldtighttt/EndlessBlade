using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class ApplyUiMock
{
    const string SpritePath = "Assets/_Project/Art/UI/Sprites/ui_assembly_bg.png";

    [MenuItem("EndlessBlade/Apply UI Mock Background")]
    public static void Run()
    {
        try { RunInner(); } catch (System.Exception e) { Debug.LogError(e.ToString()); }
    }

    static void RunInner()
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);

        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        var bg = GameObject.Find("Background");
        var img = bg.GetComponent<Image>();
        img.sprite = sprite; img.color = Color.white; img.raycastTarget = false;

        // 9:16 원본이 화면을 덮도록 (더 긴 화면에서는 좌우/상하가 잘림)
        var rt = (RectTransform)bg.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        var fit = bg.GetComponent<AspectRatioFitter>() ?? bg.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = sprite.rect.width / sprite.rect.height;

        // 시안 영역에 맞춰 상/중/하 배치 (원본 1536px 기준: 무대 90~1075)
        Band("Top_SwordInfo", 0.94f, 1f, true);
        Band("Center_Preview", 0.30f, 0.94f, false);
        Band("Bottom_Parts", 0f, 0.30f, true);

        // 미리보기 배경은 투명하게 해서 시안 배경이 비치게 한다
        var cam = GameObject.Find("SwordPreviewRig/PreviewCamera").GetComponent<Camera>();
        cam.backgroundColor = new Color(0, 0, 0, 0);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void Band(string name, float y0, float y1, bool removeImage)
    {
        var g = GameObject.Find(name);
        var r = (RectTransform)g.transform;
        r.anchorMin = new Vector2(0, y0); r.anchorMax = new Vector2(1, y1);
        r.offsetMin = r.offsetMax = Vector2.zero;
        if (removeImage) { var im = g.GetComponent<Image>(); if (im) Object.DestroyImmediate(im); }
    }
}
