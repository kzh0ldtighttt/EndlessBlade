using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public enum VfxPlayKind { OneShot, Loop, Trail, None }

/// <summary>목록의 한 항목: 프리팹 경로, 재생 방식, 미리보기에서 재생이 안 되거나 제한되는 이유.</summary>
public class VfxEntry
{
    public string path, name, note;
    public VfxPlayKind kind;
    public GameObject Prefab => AssetDatabase.LoadAssetAtPath<GameObject>(path);
    public string Tag => kind switch { VfxPlayKind.OneShot => "1회", VfxPlayKind.Loop => "반복", VfxPlayKind.Trail => "궤적", _ => "재생 불가" };
}

public class VfxPack
{
    public string title;
    public List<VfxEntry> items = new List<VfxEntry>();
    public bool open;
}

/// <summary>VFX 미리보기 창의 목록: 네 패키지 폴더의 프리팹을 찾아 재생 방식을 분류한다(에셋은 읽기만 함).</summary>
public static class VfxCatalog
{
    static readonly (string title, string folder)[] Packs =
    {
        ("Magic Effects FREE — Hovl Studio", "Assets/ThirdParty/Hovl Studio"),
        ("Magic Mandala VFX (FREE) — Lotus Studio", "Assets/ThirdParty/MagicMandalaVFX"),
        ("Free Fire VFX - URP — Vefects", "Assets/ThirdParty/Vefects/Free Fire VFX URP"),
        ("Trails VFX - URP — Vefects", "Assets/ThirdParty/Vefects/Trails VFX URP"),
    };

    public static List<VfxPack> Load()
    {
        var packs = new List<VfxPack>();
        foreach (var (title, folder) in Packs)
        {
            var pack = new VfxPack { title = title };
            if (AssetDatabase.IsValidFolder(folder))
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                    pack.items.Add(Classify(AssetDatabase.GUIDToAssetPath(guid)));
            pack.items.Sort((a, b) => string.CompareOrdinal(a.path, b.path));
            packs.Add(pack);
        }
        return packs;
    }

    public static VfxEntry Classify(string path)
    {
        var e = new VfxEntry { path = path, name = System.IO.Path.GetFileNameWithoutExtension(path) };
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var notes = new List<string>();
        var systems = go.GetComponentsInChildren<ParticleSystem>(true);
        bool trailRenderer = go.GetComponentsInChildren<TrailRenderer>(true).Length > 0;

        // URP 조명 데이터 같은 Unity 기본 컴포넌트는 제외하고, 팩 자체 스크립트만 알린다.
        var scripts = go.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null && !(m.GetType().Namespace ?? "").StartsWith("UnityEngine")).Select(m => m.GetType().Name).Distinct().ToArray();
        if (scripts.Length > 0) notes.Add("별도 스크립트 포함(미리보기에서는 실행 안 됨): " + string.Join(", ", scripts));
        int missing = go.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
        if (missing > 0) notes.Add("없는 스크립트 참조 " + missing + "개");
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;   // 조명 전용 파티클 등 그리지 않는 렌더러
                if (m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader") notes.Add("지원되지 않는 셰이더: " + m.name);
            }

        if (systems.Length == 0 && !trailRenderer)
        {
            e.kind = VfxPlayKind.None;
            notes.Insert(0, go.GetComponentsInChildren<Light>(true).Length > 0 ? "파티클 없음 — 조명만 있는 프리팹" : "파티클 없음 — 메쉬/데모 오브젝트");
        }
        else if (trailRenderer || (systems.Any(s => s.emission.rateOverDistance.constantMax > 0f) && systems.All(s => s.emission.rateOverTime.constantMax <= 0f)) || path.Contains("/Trails VFX URP/VFX/"))
        {
            e.kind = VfxPlayKind.Trail;
            notes.Add("움직여야 꼬리가 생김 — 미리보기에서 원 궤도로 이동");
        }
        else e.kind = systems.All(IsBurstOnly) || systems.All(s => !s.main.loop) ? VfxPlayKind.OneShot : VfxPlayKind.Loop;

        e.note = string.Join("\n", notes.Distinct());
        return e;
    }

    // 한 번에 터뜨리기만 하는 파티클(섬광·불티). 데모용으로 루프가 켜져 있어도 1회 효과로 본다.
    static bool IsBurstOnly(ParticleSystem s) => s.emission.rateOverTime.constantMax <= 0f && s.emission.rateOverDistance.constantMax <= 0f;
}
