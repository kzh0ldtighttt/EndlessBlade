using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>부착 이펙트 텍스처·머티리얼·프리팹을 만들고(이미 있으면 그대로 둠) 현재 씬의 AttachFx에 연결한다. 플레이 중 실행 금지.</summary>
public static class AttachFxSetup
{
    const string Dir = "Assets/_Project/Art/FX";
    static readonly string[] Prefabs = { "AttachBurst_Metal", "AttachBurst_Gem" };

    [MenuItem("EndlessBlade/Rebuild Attach FX (텍스처·머티리얼·프리팹 덮어쓰기)")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("플레이 중에는 실행하지 않는다."); return; }
        foreach (var n in Prefabs) AssetDatabase.DeleteAsset(Dir + "/" + n + ".prefab");
        foreach (var n in new[] { "fx_flash.png", "fx_spark.png", "fx_star.png", "FX_Flash.mat", "FX_Spark.mat", "FX_Star.mat" })
            AssetDatabase.DeleteAsset(Dir + "/" + n);
        Run();
    }

    [MenuItem("EndlessBlade/Setup Attach FX")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("플레이 중에는 실행하지 않는다."); return; }
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Project/Art", "FX");
        var flash = Mat("FX_Flash", Tex("fx_flash", FxTextureBaker.Flash), 2f);   // 발광(HDR 배수)은 머티리얼 Base Color에서 조절
        var spark = Mat("FX_Spark", Tex("fx_spark", FxTextureBaker.Spark), 2f);
        var star = Mat("FX_Star", Tex("fx_star", FxTextureBaker.Star), 2f);
        var metal = Prefab("AttachBurst_Metal", go => { Flash(go, flash, new Color(1f, 0.9f, 0.65f), 0.32f); Sparks(go, spark, true); });
        var gem = Prefab("AttachBurst_Gem", go => { Flash(go, flash, Color.white, 0.3f); Sparks(go, star, false); });

        var scene = EditorSceneManager.GetActiveScene();
        var placement = Object.FindAnyObjectByType<PartPlacementController>();
        var fx = placement.GetComponent<AttachFx>() ?? placement.gameObject.AddComponent<AttachFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("placement").objectReferenceValue = placement;
        so.FindProperty("assembly").objectReferenceValue = Object.FindAnyObjectByType<SwordAssembly>();
        so.FindProperty("view").objectReferenceValue = Object.FindAnyObjectByType<SwordPreviewView>();
        so.FindProperty("metalBurstPrefab").objectReferenceValue = metal;
        so.FindProperty("gemBurstPrefab").objectReferenceValue = gem;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("attach fx ok");
    }

    static Texture2D Tex(string name, System.Func<string, Texture2D> bake)
    {
        var path = Dir + "/" + name + ".png";
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? bake(path);
    }

    static Material Mat(string name, Texture2D tex, float hdr)
    {
        var path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat"));
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // 투명 + Additive
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);   // 링이 뒷면에서도 보이게
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3001;
        m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex);
        m.SetColor("_BaseColor", new Color(hdr, hdr, hdr, 1f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static ParticleSystem Prefab(string name, System.Action<GameObject> build)
    {
        var path = Dir + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(path);
        if (existing) return existing;   // 인스펙터에서 조정한 값을 덮어쓰지 않는다(덮어쓰기는 Rebuild 메뉴)
        var go = new GameObject(name);
        try { build(go); return PrefabUtility.SaveAsPrefabAsset(go, path).GetComponent<ParticleSystem>(); }
        finally { Object.DestroyImmediate(go); }
    }

    static ParticleSystem Base(GameObject go, Material mat, float duration, bool loop)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = duration; main.loop = loop; main.playOnAwake = loop; main.prewarm = loop;
        main.startSpeed = 0f; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var em = ps.emission; em.rateOverTime = 0f;
        var shape = ps.shape; shape.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return ps;
    }

    static Gradient Alpha(params (float t, float a)[] keys)
    {
        var ak = new GradientAlphaKey[keys.Length];
        for (int i = 0; i < keys.Length; i++) ak[i] = new GradientAlphaKey(keys[i].a, keys[i].t);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, ak);
        return g;
    }

    static AnimationCurve Curve(params (float t, float v)[] keys)
    {
        var c = new AnimationCurve();
        foreach (var k in keys) c.AddKey(k.t, k.v);
        return c;
    }

    // 장착 성공 루트: 0.1초 중심 섬광(효과 전체 0.3초).
    static void Flash(GameObject go, Material mat, Color color, float size)
    {
        var ps = Base(go, mat, 0.3f, false);
        var main = ps.main;
        main.startLifetime = 0.1f; main.startSize = size; main.startColor = color; main.maxParticles = 2;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = ps.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Alpha((0f, 1f), (0.4f, 0.9f), (1f, 0f));
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, Curve((0f, 0.6f), (0.3f, 1.1f), (1f, 1.3f)));
    }

    // 자식 Sparks: 금속 = 금빛 길쭉한 불티(즉시) / 보석 = 흰색 별 반짝임(섬광 뒤, AttachFx가 보석 색을 곱함).
    static void Sparks(GameObject parent, Material mat, bool metal)
    {
        var go = new GameObject("Sparks");
        go.transform.SetParent(parent.transform, false);
        var ps = Base(go, mat, 0.3f, false);
        var main = ps.main;
        main.startDelay = metal ? 0f : 0.04f;
        main.startLifetime = metal ? new ParticleSystem.MinMaxCurve(0.12f, 0.25f) : new ParticleSystem.MinMaxCurve(0.15f, 0.25f);
        main.startSpeed = metal ? new ParticleSystem.MinMaxCurve(2f, 3.5f) : new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        main.startSize = metal ? new ParticleSystem.MinMaxCurve(0.02f, 0.035f) : new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
        main.startColor = metal ? new Color(1f, 0.72f, 0.25f, 1f) : Color.white;
        main.startRotation = metal ? 0f : new ParticleSystem.MinMaxCurve(0f, 0.8f);
        main.gravityModifier = metal ? 0.8f : 0f;
        int count = metal ? 18 : 12;
        main.maxParticles = count * 2;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.03f;
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Alpha((0f, 1f), (0.6f, 0.8f), (1f, 0f));
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, metal ? Curve((0f, 1f), (1f, 0.4f)) : Curve((0f, 0.5f), (0.3f, 1f), (1f, 0f)));
        if (metal) { var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.5f; }
    }
}
