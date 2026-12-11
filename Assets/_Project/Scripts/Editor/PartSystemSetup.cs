using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>파츠 데이터(SO) 기본값·고스트 재질을 만들고, 씬에 인벤토리 슬롯과 컨트롤러를 연결한다. 이미 편집한 소켓/플러그 값은 덮어쓰지 않는다.</summary>
public static class PartSystemSetup
{
    const string Models = "Assets/_Project/Art/Models/Sword/";
    const string DataDir = "Assets/_Project/Data/Parts/";
    static readonly string[] Ids = { "BladeA", "GuardA", "HandleA", "Ornament", "OrnamentRed" };

    // 시안 슬롯 4칸 (864x1536 기준 픽셀)
    static readonly float[] SlotX0 = { 56, 253, 450, 647 };
    const float SlotW = 162, SlotTop = 1138, SlotBottom = 1300, RefW = 864, RefH = 1536;

    [MenuItem("EndlessBlade/Setup Part System")]
    public static void Run()
    {
        try { RunInner(); } catch (System.Exception e) { Debug.LogError(e.ToString()); }
    }

    static void RunInner()
    {
        Directory.CreateDirectory(DataDir);
        foreach (var id in Ids) BuildPart(id);
        BuildGhostMaterial();
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        // OpenScene이 미사용 에셋을 언로드하므로 씬을 연 뒤에 다시 불러온다.
        var parts = new PartDefinition[Ids.Length];
        for (int i = 0; i < Ids.Length; i++) parts[i] = AssetDatabase.LoadAssetAtPath<PartDefinition>(DataDir + Ids[i] + ".asset");
        var ghost = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/GhostPreview.mat");

        var content = GameObject.Find("SwordPreviewRig/Pivot/Content");
        if (!content.GetComponent<SwordAssembly>())   // 최초 설치일 때만 임시 검을 비운다
        {
            for (int i = content.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(content.transform.GetChild(i).gameObject);
            content.transform.localPosition = Vector3.zero;
        }

        var assembly = GetOrAdd<SwordAssembly>(content);
        var view = Object.FindAnyObjectByType<SwordPreviewView>();
        var preview = GameObject.Find("Center_Preview").GetComponent<RawImage>();

        // 이미 있으면 재사용한다(RESET 버튼·효과음이 참조하는 컨트롤러를 잃지 않도록).
        var inv = GameObject.Find("Inventory");
        if (!inv)
        {
            inv = new GameObject("Inventory", typeof(RectTransform));
            inv.transform.SetParent(GameObject.Find("SafeArea").transform, false);
            Stretch(inv.GetComponent<RectTransform>());
        }
        var slotViews = new InventorySlotView[4];
        for (int i = 0; i < 4; i++)
        {
            var s = inv.transform.Find("Slot" + i);
            slotViews[i] = s ? s.GetComponent<InventorySlotView>() : BuildSlot(inv.transform, i);
        }

        var sys = GameObject.Find("PartSystem"); if (!sys) sys = new GameObject("PartSystem");
        var invView = GetOrAdd<PartInventoryView>(inv);
        var thumbs = GetOrAdd<PartThumbnailRenderer>(inv);
        var ctrl = GetOrAdd<PartPlacementController>(sys);
        Set(thumbs, "assembly", assembly);
        Set(invView, "parts", new[] { parts[1], parts[2], parts[3], parts[4] });
        Set(invView, "slots", slotViews);
        Set(invView, "placement", ctrl);
        Set(invView, "thumbnails", thumbs);
        Set(ctrl, "assembly", assembly); Set(ctrl, "view", view); Set(ctrl, "previewImage", preview);
        Set(ctrl, "inventoryView", invView); Set(ctrl, "startPart", parts[0]); Set(ctrl, "ghostMaterial", ghost);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void BuildPart(string id)
    {
        var path = DataDir + id + ".asset";
        var def = AssetDatabase.LoadAssetAtPath<PartDefinition>(path);
        if (def == null) { def = ScriptableObject.CreateInstance<PartDefinition>(); AssetDatabase.CreateAsset(def, path); }
        def.partId = id; def.displayName = id;
        def.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + (id == "OrnamentRed" ? "Ornament" : id) + ".glb");
        bool untouched = string.IsNullOrEmpty(def.plug?.id) && (def.sockets == null || def.sockets.Length == 0);
        if (untouched) ApplyDefaults(def, id);   // 툴로 편집한 값은 보존
        EditorUtility.SetDirty(def);
    }

    // 눈대중 초기값. 이후 Part Socket Editor에서 모델에 맞게 조정한다.
    static void ApplyDefaults(PartDefinition def, string id)
    {
        switch (id)
        {
            case "BladeA":
                def.slot = PartSlot.Blade; def.scale = new Vector3(1.4f, 1.4f, 0.3f); def.plug = new AttachPoint();
                def.sockets = new[]
                {
                    new AttachPoint { id = "GuardSocket", position = new Vector3(0, -0.5f, 0), radius = 0.3f, accepts = PartSlot.Guard },
                    new AttachPoint { id = "HandleSocket", position = new Vector3(0, -0.6f, 0), radius = 0.3f, accepts = PartSlot.Handle },
                };
                break;
            case "GuardA":
                def.slot = PartSlot.Guard; def.scale = Vector3.one * 0.5f;
                def.plug = new AttachPoint { id = "plug" };
                def.sockets = new[]
                {
                    new AttachPoint { id = "OrnamentSocket", position = new Vector3(0, -0.152f, -0.05f), radius = 0.1f, accepts = PartSlot.Ornament },
                    new AttachPoint { id = "OrnamentSocketBack", position = new Vector3(0, -0.152f, 0.05f), euler = new Vector3(0, 180, 0), radius = 0.1f, accepts = PartSlot.Ornament },
                };
                break;
            case "HandleA":
                def.slot = PartSlot.Handle; def.scale = Vector3.one * 0.35f;
                def.plug = new AttachPoint { id = "plug", position = new Vector3(0, -0.5f, 0), euler = new Vector3(180, 0, 0) };
                def.sockets = new AttachPoint[0];
                break;
            case "Ornament":
            case "OrnamentRed":
                def.slot = PartSlot.Ornament; def.scale = Vector3.one * 0.09f;
                def.plug = new AttachPoint { id = "plug" };
                def.sockets = new AttachPoint[0];
                def.attachSound = PartSound.Gem;
                def.sparkle = true;
                def.metallic = 0.25f;
                def.roughness = 0.08f;
                if (id == "OrnamentRed")
                {
                    def.tint = new Color(1f, 0.06f, 0.09f);
                    def.sparkleColor = new Color(1f, 0.025f, 0.04f);
                }
                break;
        }
    }

    static void BuildGhostMaterial()
    {
        var path = "Assets/_Project/Art/Materials/GhostPreview.mat";
        Directory.CreateDirectory("Assets/_Project/Art/Materials");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000;
        m.SetColor("_BaseColor", new Color(0.55f, 0.85f, 1f, 0.45f));
        EditorUtility.SetDirty(m);
    }

    static InventorySlotView BuildSlot(Transform parent, int i)
    {
        var slot = new GameObject("Slot" + i, typeof(RectTransform), typeof(Image), typeof(InventorySlotView));
        slot.transform.SetParent(parent, false);
        var rt = (RectTransform)slot.transform;
        rt.anchorMin = new Vector2(SlotX0[i] / RefW, 1f - SlotBottom / RefH);
        rt.anchorMax = new Vector2((SlotX0[i] + SlotW) / RefW, 1f - SlotTop / RefH);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var hit = slot.GetComponent<Image>(); hit.color = new Color(1, 1, 1, 0); hit.raycastTarget = true;   // 투명 터치 영역

        var thumb = new GameObject("Thumb", typeof(RectTransform), typeof(RawImage));
        thumb.transform.SetParent(slot.transform, false);
        var tr = (RectTransform)thumb.transform;
        tr.anchorMin = new Vector2(0.06f, 0.06f); tr.anchorMax = new Vector2(0.94f, 0.94f);
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        var raw = thumb.GetComponent<RawImage>(); raw.raycastTarget = false; raw.enabled = false;
        var sv = slot.GetComponent<InventorySlotView>();
        Set(sv, "thumb", raw);
        return sv;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c ? c : go.AddComponent<T>(); }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    static void Set(Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (value is Object o) p.objectReferenceValue = o;
        else if (value is System.Array arr)
        {
            p.arraySize = arr.Length;
            for (int i = 0; i < arr.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = (Object)arr.GetValue(i);
        }
        so.ApplyModifiedProperties();
    }
}
