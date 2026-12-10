using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>부착 이펙트 머티리얼·프리팹을 만들고(이미 있으면 그대로 둠) 현재 씬의 AttachFx에 연결한다. 플레이 중 실행 금지.</summary>
public static class AttachFxSetup
{
    const string Dir = "Assets/_Project/Art/FX";

    [MenuItem("EndlessBlade/Setup Attach FX")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("플레이 중에는 실행하지 않는다."); return; }
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Project/Art", "FX");
        var mat = AdditiveMaterial(Dir + "/FX_Additive.mat");
        var glow = Prefab(Dir + "/SocketGlow.prefab", "SocketGlow", go => Glow(go, mat));
        var metal = Prefab(Dir + "/AttachBurst_Metal.prefab", "AttachBurst_Metal", go => Burst(go, mat, new Color(1f, 0.82f, 0.45f, 0.9f), new Color(1f, 0.72f, 0.25f, 1f), 14, 0.8f, 1.8f, 0.6f, true));
        var gem = Prefab(Dir + "/AttachBurst_Gem.prefab", "AttachBurst_Gem", go => Burst(go, mat, new Color(1f, 1f, 1f, 0.8f), Color.white, 10, 0.3f, 0.8f, 0f, false));

        var scene = EditorSceneManager.GetActiveScene();
        var placement = Object.FindAnyObjectByType<PartPlacementController>();
        var fx = placement.GetComponent<AttachFx>() ?? placement.gameObject.AddComponent<AttachFx>();
        var so = new SerializedObject(fx);
        so.FindProperty("placement").objectReferenceValue = placement;
        so.FindProperty("assembly").objectReferenceValue = Object.FindAnyObjectByType<SwordAssembly>();
        so.FindProperty("socketGlowPrefab").objectReferenceValue = glow;
        so.FindProperty("metalBurstPrefab").objectReferenceValue = metal;
        so.FindProperty("gemBurstPrefab").objectReferenceValue = gem;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("attach fx ok");
    }

    static Material AdditiveMaterial(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat"));
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // 투명 + Additive
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static ParticleSystem Prefab(string path, string name, System.Action<GameObject> build)
    {
        var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(path);
        if (existing) return existing;   // 인스펙터에서 조정한 값을 덮어쓰지 않는다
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
        var shape = ps.shape; shape.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return ps;
    }

    static Gradient Fade(float peakAt)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(peakAt > 0f ? 0f : 1f, 0f), new GradientAlphaKey(1f, peakAt), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // 소켓의 은은한 보라 빛: 부드러운 원이 천천히 생겼다 사라지는 루프.
    static void Glow(GameObject go, Material mat)
    {
        var ps = Base(go, mat, 1f, true);
        var main = ps.main;
        main.startLifetime = 0.9f; main.startSize = 0.22f; main.maxParticles = 20;
        main.startColor = new Color(0.62f, 0.35f, 1f, 0.45f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = ps.emission; em.rateOverTime = 8f;
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0.4f);
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f));
    }

    // 장착 성공: 루트 = 짧은 섬광 1개, 자식 Sparks = 작은 불티/반짝임 한 번.
    static void Burst(GameObject go, Material mat, Color flash, Color spark, int count, float speedMin, float speedMax, float gravity, bool stretch)
    {
        var ps = Base(go, mat, 0.3f, false);
        var main = ps.main;
        main.startLifetime = 0.15f; main.startSize = 0.4f; main.startColor = flash; main.maxParticles = 2;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0f);
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.2f));

        var child = new GameObject("Sparks");
        child.transform.SetParent(go.transform, false);
        var sp = Base(child, mat, 0.3f, false);
        var sm = sp.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
        sm.startColor = spark; sm.gravityModifier = gravity; sm.maxParticles = count * 2;
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        var se = sp.emission; se.rateOverTime = 0f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = sp.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
        var sc = sp.colorOverLifetime; sc.enabled = true; sc.color = Fade(0f);
        if (stretch) { var r = child.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1f; }
    }
}
