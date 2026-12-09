using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class PreviewSetup
{
    const string LayerName = "SwordPreview";

    [MenuItem("EndlessBlade/Setup Sword Preview")]
    public static void Run()
    {
        int layer = EnsureLayer();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/SampleScene.unity");
        var image = GameObject.Find("Center_Preview");
        if (image == null) { Debug.LogError("Center_Preview 없음: 먼저 Setup Mobile Prototype 실행"); return; }
        if (GameObject.Find("SwordPreviewRig") != null) return;

        // 리그: 메인 씬과 멀리 떨어뜨리고 전용 레이어로 분리
        var rig = new GameObject("SwordPreviewRig") { layer = layer };
        rig.transform.position = new Vector3(0, -1000, 0);
        var pivot = new GameObject("Pivot") { layer = layer };
        pivot.transform.SetParent(rig.transform, false);
        var content = new GameObject("Content") { layer = layer };
        content.transform.SetParent(pivot.transform, false);
        BuildPlaceholder(content.transform, layer);

        var camGo = new GameObject("PreviewCamera") { layer = layer };
        camGo.transform.SetParent(rig.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.cullingMask = 1 << layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);

        var mainCam = Camera.main;
        if (mainCam != null) mainCam.cullingMask &= ~(1 << layer);

        var view = image.AddComponent<SwordPreviewView>();
        var so = new SerializedObject(view);
        so.FindProperty("target").objectReferenceValue = image.GetComponent<RawImage>();
        so.FindProperty("previewCamera").objectReferenceValue = cam;
        so.FindProperty("pivot").objectReferenceValue = pivot.transform;
        so.FindProperty("content").objectReferenceValue = content.transform;
        so.ApplyModifiedProperties();

        var input = image.AddComponent<PreviewInputHandler>();
        var so2 = new SerializedObject(input);
        so2.FindProperty("view").objectReferenceValue = view;
        so2.ApplyModifiedProperties();
        image.GetComponent<RawImage>().raycastTarget = true;

        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // 임시 검 (파츠 조립 구현 전까지 프레이밍 검증용)
    static void BuildPlaceholder(Transform parent, int layer)
    {
        Make(PrimitiveType.Cube, "Blade", parent, new Vector3(0, 0.9f, 0), new Vector3(0.12f, 1.4f, 0.03f), layer);
        Make(PrimitiveType.Cube, "Guard", parent, new Vector3(0, 0.15f, 0), new Vector3(0.55f, 0.08f, 0.12f), layer);
        Make(PrimitiveType.Cylinder, "Handle", parent, new Vector3(0, -0.1f, 0), new Vector3(0.07f, 0.17f, 0.07f), layer);
        Make(PrimitiveType.Sphere, "Pommel", parent, new Vector3(0, -0.3f, 0), new Vector3(0.14f, 0.14f, 0.14f), layer);
    }

    static void Make(PrimitiveType t, string n, Transform p, Vector3 pos, Vector3 scale, int layer)
    {
        var g = GameObject.CreatePrimitive(t);
        g.name = n; g.layer = layer;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(p, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
    }

    static int EnsureLayer()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        for (int i = 8; i < 32; i++)
            if (layers.GetArrayElementAtIndex(i).stringValue == LayerName) return i;
        for (int i = 8; i < 32; i++)
        {
            var el = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(el.stringValue)) { el.stringValue = LayerName; tm.ApplyModifiedProperties(); return i; }
        }
        throw new System.Exception("빈 레이어 슬롯 없음");
    }
}
