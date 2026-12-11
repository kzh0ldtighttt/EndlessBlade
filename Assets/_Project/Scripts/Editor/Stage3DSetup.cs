using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering.Universal;
using UnityEngine;

/// <summary>검 미리보기 리그 안에 실제 3D 무대(벽, 바닥, 문양 2개, 안개 3겹)를 만들고 조명을 맞춘다. 단위는 검 반경(R) 기준 — StageRig가 크기를 맞춘다.</summary>
public static class Stage3DSetup
{
    const string Art = "Assets/_Project/Art/";
    const string Tex = Art + "Stage3D/";

    [MenuItem("EndlessBlade/Setup Stage 3D")]
    public static void Run()
    {
        try { RunInner(); } catch (System.Exception e) { Debug.LogError(e.ToString()); }
    }

    static Texture2D LoadRaw(string name)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes("SourceArt/UI/" + name));
        return t;
    }

    static Texture2D Crop(Texture2D src, Color32[] px, int x0, int y0, int w, int h)
    {
        var o = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var c = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = px[(y + y0) * src.width + x + x0];
        o.SetPixels32(c); o.Apply();
        return o;
    }

    static string Save(Texture2D t, string name, bool alpha, bool repeat)
    {
        Directory.CreateDirectory(Tex);
        File.WriteAllBytes(Tex + name, t.EncodeToPNG());
        AssetDatabase.ImportAsset(Tex + name);
        var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + name);
        imp.alphaIsTransparency = alpha; imp.mipmapEnabled = true; imp.maxTextureSize = 2048;
        imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        imp.SaveAndReimport();
        return Tex + name;
    }

    // 초록(#00FF00) 배경 키잉: 알파 = max(r,b), 색은 상수.
    static Color32[] Key(Color32[] px, float full, Color tint)
    {
        var o = new Color32[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            float a = Mathf.Clamp01((Mathf.Max(px[i].r, px[i].b) / 255f - 0.05f) / (full - 0.05f));
            o[i] = a <= 0.001f ? new Color32(255, 255, 255, 0) : (Color32)new Color(tint.r, tint.g, tint.b, a);
        }
        return o;
    }

    // 좌우/상하로 이어붙여도 이음새가 없는 안개 노이즈(회색조).
    static Texture2D Noise(int n, float scale, float seed)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        float F(float x, float y) => 0.55f * Mathf.PerlinNoise(x + seed, y + seed) + 0.3f * Mathf.PerlinNoise(2.1f * x + seed, 2.1f * y + seed + 9f) + 0.15f * Mathf.PerlinNoise(4.3f * x + seed, 4.3f * y + seed + 3f);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float u = (float)x / n, v = (float)y / n, sx = u * scale, sy = v * scale, W = scale;
            float val = F(sx, sy) * (1 - u) * (1 - v) + F(sx - W, sy) * u * (1 - v) + F(sx, sy - W) * (1 - u) * v + F(sx - W, sy - W) * u * v;
            byte b = (byte)(Mathf.Clamp01(val) * 255);
            px[y * n + x] = new Color32(b, b, b, 255);
        }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    // created=false면 기존 재질(직접 조정한 값)을 그대로 둔다.
    static Material Mat(string name, string shader, out bool created)
    {
        var path = Art + "Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        created = m == null;
        if (created) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        return m;
    }

    static GameObject Quad(Transform parent, string name, Material m, Vector3 pos, Vector3 euler, Vector2 size, int layer, bool shadowRecv = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name; go.layer = layer;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = new Vector3(size.x, size.y, 1);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m; r.receiveShadows = shadowRecv;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // 배경 UI 이미지의 스테이지 영역(화면 세로 30%~94%)을 투명하게 뚫은 스프라이트를 원본에서 만든다.
    static Sprite MakeBackgroundHole()
    {
        const string src = "Assets/_Project/Art/UI/Sprites/ui_assembly_bg.png", dst = "Assets/_Project/Art/UI/Sprites/ui_assembly_bg_hole.png";
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(src));
        var px = t.GetPixels32(); int w = t.width, h = t.height;
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h, hole = Mathf.Clamp01((v - 0.30f) / 0.006f) * Mathf.Clamp01((0.94f - v) / 0.006f);
            for (int x = 0; x < w; x++) { var c = px[y * w + x]; c.a = (byte)(c.a * (1f - hole)); px[y * w + x] = c; }
        }
        t.SetPixels32(px); t.Apply();
        File.WriteAllBytes(dst, t.EncodeToPNG());
        AssetDatabase.ImportAsset(dst);
        var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
        imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.maxTextureSize = 2048;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(dst);
    }

    static void Point(Transform parent, string name, Vector3 pos, Color c, float intensity, float range, int layer)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false); go.transform.localPosition = pos;
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
    }

    static void RunInner()
    {
        // 이미 무대가 있으면 텍스처·재질·카메라·조명·그림자 등 아무 설정도 건드리지 않고 참조만 다시 연결한다.
        var scene0 = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        var view0 = Object.FindAnyObjectByType<SwordPreviewView>();
        var existing = view0.Pivot.parent.Find("Stage");
        if (existing)
        {
            Connect(existing.gameObject, view0);
            EditorSceneManager.MarkSceneDirty(scene0);
            EditorSceneManager.SaveScene(scene0);
            Debug.Log("stage3d: 기존 Stage 유지, 참조만 갱신");
            return;
        }

        // 텍스처: 벽(방 이미지의 벽 부분), 문양(원형 마법진), 안개 노이즈
        var room = LoadRaw("stage_room_raw.png");
        var wall = Crop(room, room.GetPixels32(), 0, 676, 864, 700);
        string pWall = Save(wall, "stage_wall.png", false, false);
        var rune = LoadRaw("rune_back_raw.png");
        var circle = Crop(rune, Key(rune.GetPixels32(), 0.55f, new Color(0.7f, 0.8f, 0.95f)), 25, 626, 810, 810);
        var floorTile = Crop(room, room.GetPixels32(), 232, 820, 400, 400);
        string pFloor = Save(floorTile, "stage_floor.png", false, true);
        string pRune = Save(circle, "rune_circle.png", true, false);
        string pNoise = Save(Noise(256, 5f, 3.7f), "fog_noise.png", false, true);
        var tWall = AssetDatabase.LoadAssetAtPath<Texture2D>(pWall);
        var tFloor = AssetDatabase.LoadAssetAtPath<Texture2D>(pFloor);
        var tRune = AssetDatabase.LoadAssetAtPath<Texture2D>(pRune);
        var tNoise = AssetDatabase.LoadAssetAtPath<Texture2D>(pNoise);

        // 재질
        var mWall = Mat("Stage_Wall", "Universal Render Pipeline/Lit", out bool nw);
        if (nw) { mWall.SetTexture("_BaseMap", tWall); mWall.SetColor("_BaseColor", new Color(0.62f, 0.68f, 0.78f)); mWall.SetFloat("_Smoothness", 0.15f); mWall.SetFloat("_Metallic", 0f); }
        var mFloor = Mat("Stage_Floor", "Universal Render Pipeline/Lit", out bool nf);
        if (nf) { mFloor.SetColor("_BaseColor", new Color(0.072f, 0.081f, 0.125f)); mFloor.SetFloat("_Smoothness", 0.12f); mFloor.SetFloat("_Metallic", 0f); }
        var mRuneBack = Mat("Stage_RuneBack", "EndlessBlade/Stage/Glow", out bool nrb);
        if (nrb) { mRuneBack.SetTexture("_MainTex", tRune); mRuneBack.SetColor("_Tint", new Color(0.53f, 0.58f, 0.72f, 0.09f)); mRuneBack.SetFloat("_Speed", 0.1f); mRuneBack.SetFloat("_Amp", 0.75f); }
        var mRuneFloor = Mat("Stage_RuneFloor", "EndlessBlade/Stage/Glow", out bool nrf);
        if (nrf) { mRuneFloor.SetTexture("_MainTex", tRune); mRuneFloor.SetColor("_Tint", new Color(0.55f, 0.85f, 1f, 0.85f)); mRuneFloor.SetFloat("_Speed", 0.12f); mRuneFloor.SetFloat("_Amp", 0.9f); mRuneFloor.SetFloat("_SurfaceLift", 0.02f); }
        var fogMats = new Material[3];
        var fogCfg = new[] { (0.95f, new Vector2(0.020f, 0.004f), 1.6f), (0.75f, new Vector2(-0.012f, 0.006f), 2.3f), (0.55f, new Vector2(0.008f, -0.005f), 3.1f) };
        for (int i = 0; i < 3; i++)
        {
            fogMats[i] = Mat("Stage_Fog" + i, "EndlessBlade/Stage/Fog", out bool nfg);
            if (!nfg) continue;
            fogMats[i].SetTexture("_MainTex", tNoise);
            fogMats[i].SetColor("_Tint", new Color(0.78f, 0.86f, 1f, fogCfg[i].Item1));
            fogMats[i].SetVector("_Tiling", new Vector4(fogCfg[i].Item3, fogCfg[i].Item3 * 0.6f, 0, 0));
            fogMats[i].SetVector("_Scroll", new Vector4(fogCfg[i].Item2.x, fogCfg[i].Item2.y, 0, 0));
        }
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        var view = Object.FindAnyObjectByType<SwordPreviewView>();
        var rig = view.Pivot.parent;
        int layer = rig.gameObject.layer;

        // 예전 2D 배경 연출 제거
        var bg = GameObject.Find("Background");
        if (bg)
        {
            foreach (var n in new[] { "Stage_Room", "Rune_Back", "Stage_Clip", "Fog_A", "Fog_B", "Sword_Shadow", "Rune_Floor" })
            {
                var t = bg.transform.Find(n);
                if (t) { t.gameObject.SetActive(false); Object.DestroyImmediate(t.gameObject); }
            }
        }

        // 2.5D 구성: UI = 화면 고정 Canvas(Screen Space - Camera), 3D = 별도 카메라(base) 뒤에서 렌더, UI 카메라는 overlay로 위에 얹는다.
        var canvas = Object.FindAnyObjectByType<Canvas>();
        var mainCam = Camera.main;
        var stageCam = view.PreviewCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = mainCam; canvas.planeDistance = 10f;
        mainCam.orthographic = true; mainCam.cullingMask = ~(1 << layer); mainCam.nearClipPlane = 0.1f; mainCam.farClipPlane = 30f;
        mainCam.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
        stageCam.orthographic = false; stageCam.cullingMask = 1 << layer; stageCam.clearFlags = CameraClearFlags.SolidColor;
        stageCam.backgroundColor = new Color(0.03f, 0.035f, 0.06f); stageCam.depth = -1;
        var baseData = stageCam.GetUniversalAdditionalCameraData();
        baseData.renderType = CameraRenderType.Base; baseData.cameraStack.Clear(); baseData.cameraStack.Add(mainCam);
        // 3D가 보이는 스테이지 영역: 배경 이미지에 구멍을 뚫고, 미리보기 이미지는 투명(입력만 받음)
        var previewGo = GameObject.Find("Center_Preview");
        var pri = previewGo.GetComponent<UnityEngine.UI.RawImage>(); pri.texture = null; pri.color = new Color(1, 1, 1, 0); pri.raycastTarget = true;
        var bgImg = GameObject.Find("Background").GetComponent<UnityEngine.UI.Image>();
        bgImg.sprite = MakeBackgroundHole();
        var rigT = view.Pivot.parent; rigT.position = Vector3.zero;
        var stage = new GameObject("Stage") { layer = layer };
        stage.transform.SetParent(rig, false);
        Connect(stage, view);
        BuildRoom(stage.transform, layer, mWall, mFloor, mRuneBack, mRuneFloor, fogMats, tWall);
        SetupLightAndSave(scene);
    }

    // StageRig·안개 슬라이더가 없으면 붙이고, 카메라/뷰 참조를 연결한다.
    static void Connect(GameObject stage, SwordPreviewView view)
    {
        var sr = stage.GetComponent<StageRig>(); if (!sr) sr = stage.AddComponent<StageRig>();
        if (!stage.GetComponent<StageFogControl>()) stage.AddComponent<StageFogControl>();
        var stageCam = view.PreviewCamera;
        var so = new SerializedObject(sr);
        so.FindProperty("view").objectReferenceValue = view; so.FindProperty("band").objectReferenceValue = GameObject.Find("Center_Preview").GetComponent<RectTransform>();
        so.FindProperty("stageCam").objectReferenceValue = stageCam; so.FindProperty("uiCam").objectReferenceValue = Camera.main;
        so.ApplyModifiedProperties();
        var vso = new SerializedObject(view); vso.FindProperty("previewCamera").objectReferenceValue = stageCam; vso.ApplyModifiedProperties();
    }

    static void BuildRoom(Transform st, int layer, Material mWall, Material mFloor, Material mRuneBack, Material mRuneFloor, Material[] fogMats, Texture2D tWall)
    {
        var floorGroup = new GameObject("FloorGroup") { layer = layer }.transform;
        floorGroup.SetParent(st, false);
        const float FloorY = -0.95f, WallZ = 1.6f, CeilingY = 4.4f, HalfWidth = 6f, Depth = 14f;
        const float WallCenterY = (FloorY + CeilingY) * 0.5f, WallHeight = CeilingY - FloorY;
        const float MidZ = WallZ - Depth * 0.5f;
        Quad(st, "Wall", mWall, new Vector3(0, WallCenterY, WallZ), Vector3.zero, new Vector2(HalfWidth * 2f, WallHeight), layer);
        Quad(floorGroup, "Floor", mFloor, new Vector3(0, FloorY, MidZ), new Vector3(90, 0, 0), new Vector2(HalfWidth * 2f, Depth), layer);
        Quad(st, "Rune_Back", mRuneBack, new Vector3(0, 0.35f, WallZ - 0.02f), Vector3.zero, new Vector2(3.1f, 3.1f), layer, false);
        Quad(floorGroup, "Rune_Floor", mRuneFloor, new Vector3(0, FloorY + 0.01f, 0.1f), new Vector3(90, 0, 0), new Vector2(2.2f, 2.2f), layer, false);
        float[] fy = { FloorY + 0.05f, FloorY + 0.25f, FloorY + 0.5f };
        for (int i = 0; i < 3; i++)
            Quad(st, "Fog" + i, fogMats[i], new Vector3(0, fy[i], -0.6f), new Vector3(90, 0, 0), new Vector2(9f, 5.5f), layer, false);

        // 제안서의 디오라마 상자: 양옆 벽 + 천장으로 방을 닫고, 앞(카메라 쪽)만 유리처럼 열려 있다.
        var mSide = Mat("Stage_Side", "Universal Render Pipeline/Lit", out bool ns);
        if (ns) mSide.SetTexture("_BaseMap", tWall); mSide.SetColor("_BaseColor", new Color(0.5f, 0.55f, 0.68f)); mSide.SetFloat("_Smoothness", 0.1f);
        Quad(st, "Wall_L", mSide, new Vector3(-HalfWidth, WallCenterY, MidZ), new Vector3(0, -90, 0), new Vector2(Depth, WallHeight), layer);
        Quad(st, "Wall_R", mSide, new Vector3(HalfWidth, WallCenterY, MidZ), new Vector3(0, 90, 0), new Vector2(Depth, WallHeight), layer);
        Quad(st, "Ceiling", mSide, new Vector3(0, CeilingY, MidZ), new Vector3(-90, 0, 0), new Vector2(HalfWidth * 2f, Depth), layer);

        // 랜턴(따뜻한 주황 점광) 2개 + 왼쪽 보랏빛 광원
        var mLamp = Mat("Stage_Lantern", "Universal Render Pipeline/Lit", out bool nl);
        if (nl) { mLamp.EnableKeyword("_EMISSION"); mLamp.SetColor("_BaseColor", new Color(0.15f, 0.1f, 0.06f)); mLamp.SetColor("_EmissionColor", new Color(2.4f, 1.2f, 0.4f)); mLamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        foreach (var sx in new[] { -1f, 1f })
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube); lamp.name = "Lantern" + (sx < 0 ? "_L" : "_R"); lamp.layer = layer;
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(st, false); lamp.transform.localPosition = new Vector3(sx * 1.15f, FloorY + 0.12f, 1.35f); lamp.transform.localScale = new Vector3(0.16f, 0.24f, 0.16f);
            lamp.GetComponent<MeshRenderer>().sharedMaterial = mLamp;
            Point(st, "LanternLight" + (sx < 0 ? "_L" : "_R"), new Vector3(sx * 1.15f, FloorY + 0.3f, 1.2f), new Color(1f, 0.62f, 0.28f), 1.7f, 4f, layer);
        }
        Point(st, "PurpleLight", new Vector3(-1.35f, 1.2f, 1.0f), new Color(0.62f, 0.32f, 1f), 1.0f, 3.5f, layer);
    }

    static void SetupLightAndSave(UnityEngine.SceneManagement.Scene scene)
    {

        // 조명: 정면(카메라 쪽)에서 뒤 벽을 향해 — 검 그림자가 바닥과 벽에 실제로 맺힌다.
        Light light = null;   // 점광(랜턴/보라)이 아니라 씬의 방향성 조명만 대상으로 한다
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) light = l;
        if (light)
        {
            light.transform.rotation = Quaternion.Euler(3f, 0f, 0f);
            light.color = new Color(0.95f, 0.97f, 1f); light.intensity = 2.6f;
            light.shadows = LightShadows.None;   // 그림자 기능 일시 제거(다시 켜려면 Soft)
        }
        // 그림자 해상도: 장면이 작으므로 그림자 거리를 줄여 선명하게
        foreach (var p in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
        {
            var a = AssetDatabase.LoadAssetAtPath<Object>(p); if (a == null) continue;
            var s = new SerializedObject(a);
            s.FindProperty("m_ShadowDistance").floatValue = 14f;
            s.FindProperty("m_SoftShadowsSupported").boolValue = true;
            s.ApplyModifiedProperties(); EditorUtility.SetDirty(a);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("stage3d setup done");
    }
}
