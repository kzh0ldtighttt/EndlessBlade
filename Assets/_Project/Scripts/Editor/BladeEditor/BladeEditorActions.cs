using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 블레이드 에디터 툴바의 동작. 불러오기 = 씬의 시작 칼날을 교체하고 미리보기 파츠 잠금 해제,
/// 저장 = 미리보기 파츠의 현재 Transform을 칼날별 BladeFit 소켓 값으로 되돌려 기록.
/// </summary>
public static class BladeEditorActions
{
    const string Folder = "Assets/_Project/Data/Parts/BladeFits";
    const string PartsFolder = "Assets/_Project/Data/Parts";
    const string BladeModels = "/Art/Models/Sword/Blade/";
    static readonly List<SwordAssembly.Attachment> _buf = new List<SwordAssembly.Attachment>();

    /// <summary>칸에 넣은 것을 칼날 정의로 바꾼다. 칼날 정의는 그대로, Sword/Blade 폴더의 모델은 연결된 정의를 찾고 없으면 만든다(크기·소켓은 기존 칼날 값 복사).</summary>
    public static PartDefinition ResolveBlade(Object o)
    {
        if (o is PartDefinition p) return p.slot == PartSlot.Blade ? p : null;
        var path = AssetDatabase.GetAssetPath(o);
        if (!(o is GameObject model) || !path.Contains(BladeModels)) return null;
        var defs = AssetDatabase.FindAssets("t:PartDefinition", new[] { PartsFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<PartDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(d => d).ToList();
        var found = defs.FirstOrDefault(d => d.prefab == model);
        if (found) return found;
        var template = defs.FirstOrDefault(d => d.slot == PartSlot.Blade);
        var def = ScriptableObject.CreateInstance<PartDefinition>();
        def.partId = def.displayName = model.name;
        def.slot = PartSlot.Blade;
        def.prefab = model;
        if (template) { def.scale = template.scale; def.sockets = Clone(template.sockets); }
        AssetDatabase.CreateAsset(def, AssetDatabase.GenerateUniqueAssetPath($"{PartsFolder}/{model.name}.asset"));
        AssetDatabase.SaveAssets();
        Debug.Log($"[블레이드 에디터] 칼날 정의 생성: {AssetDatabase.GetAssetPath(def)}" + (template ? $" (크기·소켓은 {template.name} 복사)" : ""));
        return def;
    }

    public static SwordAnchor FindAnchor() => Object.FindAnyObjectByType<SwordAnchor>();

    public static void Load(PartDefinition blade)
    {
        var anchor = FindAnchor();
        if (!Ready(anchor) || blade == null || blade.slot != PartSlot.Blade) { Debug.LogWarning("[블레이드 에디터] 칼날 PartDefinition을 먼저 고르세요."); return; }
        var so = new SerializedObject(anchor.Placement);
        so.FindProperty("startPart").objectReferenceValue = blade;   // 씬의 시작 칼날 교체(플레이에도 같은 칼날)
        so.ApplyModifiedProperties();
        anchor.Rebuild(true);
        if (anchor.Assembly) Selection.activeGameObject = anchor.Assembly.gameObject;
    }

    public static void Save()
    {
        var anchor = FindAnchor();
        if (!Ready(anchor)) return;
        if (!anchor.Editable || !anchor.Assembly) { Debug.LogWarning("[블레이드 에디터] 먼저 불러오기를 누르세요."); return; }
        var blade = anchor.Placement.StartPart;
        var fit = blade.fit ? blade.fit : CreateFit(blade);

        anchor.Assembly.CollectAttachments(_buf);
        var edited = new Dictionary<PartDefinition, AttachPoint[]>();
        foreach (var a in _buf)
        {
            if (a.def.plug == null) continue;
            if (!edited.TryGetValue(a.hostDef, out var sockets)) edited[a.hostDef] = sockets = Clone(fit.SocketsOf(a.hostDef));
            if (sockets == null || a.socket >= sockets.Length) continue;
            // AttachMath.Place와 SwordAssembly.SocketPose의 역계산: 파츠 포즈 → 받는 파츠 기준 소켓 포즈
            var world = a.tr.position + a.tr.rotation * Vector3.Scale(a.def.plug.position, a.def.scale);
            sockets[a.socket].position = a.hostTr.InverseTransformPoint(world);
            sockets[a.socket].euler = (Quaternion.Inverse(a.hostTr.rotation) * a.tr.rotation * Quaternion.Euler(a.def.plug.euler)).eulerAngles;
        }

        Undo.RecordObject(fit, "블레이드 부착 위치 저장");
        var hosts = fit.hosts.Where(h => h.host && !edited.ContainsKey(h.host)).ToList();
        foreach (var kv in edited) hosts.Add(new BladeFit.HostSockets { host = kv.Key, sockets = kv.Value });
        fit.hosts = hosts.ToArray();
        EditorUtility.SetDirty(fit);
        AssetDatabase.SaveAssets();
        Debug.Log($"[블레이드 에디터] {blade.name} 부착 위치 저장: {AssetDatabase.GetAssetPath(fit)} (파츠 {_buf.Count}개)");
    }

    static bool Ready(SwordAnchor anchor)
    {
        if (Application.isPlaying) { Debug.LogWarning("[블레이드 에디터] 편집 모드에서만 쓸 수 있습니다."); return false; }
        if (anchor == null || anchor.Placement == null) { Debug.LogWarning("[블레이드 에디터] 씬에서 SwordAnchor(placement 연결됨)를 찾지 못했습니다."); return false; }
        return true;
    }

    static BladeFit CreateFit(PartDefinition blade)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Data/Parts", "BladeFits");
        var fit = ScriptableObject.CreateInstance<BladeFit>();
        AssetDatabase.CreateAsset(fit, $"{Folder}/{blade.name}_Fit.asset");
        Undo.RecordObject(blade, "칼날 부착 위치 연결");
        blade.fit = fit;
        EditorUtility.SetDirty(blade);
        return fit;
    }

    static AttachPoint[] Clone(AttachPoint[] src) => src?.Select(p => new AttachPoint
    {
        id = p.id, position = p.position, euler = p.euler, radius = p.radius, accepts = p.accepts,
    }).ToArray();
}
