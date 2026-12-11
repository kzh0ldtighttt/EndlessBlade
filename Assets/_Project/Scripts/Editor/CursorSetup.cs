using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>초록 배경(#00FF00)으로 생성한 커서 원본에서 배경을 지워 64x64 커서 텍스처로 만들고 씬에 연결한다.</summary>
public static class CursorSetup
{
    const string Raw = "SourceArt/UI/cursor_raw.png";
    const string Out = "Assets/_Project/Art/UI/Cursors/cursor_default.png";
    const int Size = 64;

    [MenuItem("EndlessBlade/Setup Cursor")]
    public static void Run()
    {
        try { RunInner(); } catch (System.Exception e) { Debug.LogError(e.ToString()); }
    }

    static void RunInner()
    {
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        src.LoadImage(File.ReadAllBytes(Raw));
        var px = src.GetPixels32();
        int w = src.width, h = src.height;
        int minX = w, minY = h, maxX = 0, maxY = 0;
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            int spill = c.g - Mathf.Max(c.r, c.b);
            float a = Mathf.Clamp01(1f - (spill - 20) / 90f);      // 초록 우세도로 투명도 결정
            if (spill > 20) c.g = (byte)Mathf.Max(c.r, c.b);        // 가장자리 초록 번짐 제거
            c.a = (byte)(a * 255);
            px[i] = c;
            if (a > 0.5f) { int x = i % w, y = i / w; minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
        }
        src.SetPixels32(px); src.Apply();

        // 정사각 여백을 두고 잘라 64x64로 줄인다
        int side = Mathf.Max(maxX - minX, maxY - minY) + 8;
        int cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
        var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
        src.filterMode = FilterMode.Bilinear;
        var scale = new Vector2(side / (float)w, side / (float)h);
        var offset = new Vector2((cx - side / 2f) / w, (cy - side / 2f) / h);
        Graphics.Blit(src, rt, scale, offset);
        RenderTexture.active = rt;
        var dst = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        dst.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); dst.Apply();
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);

        // 핫스팟: 가장 좌상단에 있는 불투명 픽셀(화살표 끝). 커서 좌표는 좌상단 기준.
        var d = dst.GetPixels32();
        int hx = Size, hy = Size, best = int.MaxValue;
        for (int i = 0; i < d.Length; i++)
        {
            if (d[i].a < 128) continue;
            int x = i % Size, yTop = Size - 1 - i / Size;
            if (x + yTop < best) { best = x + yTop; hx = x; hy = yTop; }
        }
        File.WriteAllBytes(Out, dst.EncodeToPNG());
        Object.DestroyImmediate(src); Object.DestroyImmediate(dst);
        AssetDatabase.ImportAsset(Out);
        var imp = (TextureImporter)AssetImporter.GetAtPath(Out);
        imp.textureType = TextureImporterType.Cursor;
        imp.alphaIsTransparency = true; imp.isReadable = true; imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();

        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Out);
        var go = GameObject.Find("CursorController") ?? new GameObject("CursorController");
        var cc = go.GetComponent<CursorController>() ?? go.AddComponent<CursorController>();
        var so = new SerializedObject(cc);
        so.FindProperty("cursor").objectReferenceValue = tex;
        so.FindProperty("hotspot").vector2Value = new Vector2(hx, hy);
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("cursor hotspot " + hx + "," + hy + " bbox " + minX + "," + minY + "-" + maxX + "," + maxY);
    }
}
