using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 블레이드 에디터 툴바의 동작. 불러오기 = 씬의 시작 칼날 교체 + 미리보기 파츠 잠금 해제,
/// 저장 = 가드·핸들 포즈를 칼날별 BladeFit 소켓으로 + 가드 저장, 가드 저장 = 보석 포즈를 가드 정의 소켓으로(칼날 공용).
/// </summary>
public static class BladeEditorActions
{
    const string Folder = "Assets/_Project/Data/Parts/BladeFits";
    static readonly List<SwordAssembly.Attachment> _buf = new List<SwordAssembly.Attachment>();

    public static SwordAnchor FindAnchor() => Object.FindAnyObjectByType<SwordAnchor>();

    public static void Load(PartDefinition blade)
    {
        var anchor = FindAnchor();
        if (!Ready(anchor) || blade == null || blade.slot != PartSlot.Blade) { Debug.LogWarning("[블레이드 에디터] 칼날을 먼저 고르세요."); return; }
        var so = new SerializedObject(anchor.Placement);
        so.FindProperty("startPart").objectReferenceValue = blade;   // 씬의 시작 칼날 교체(플레이에도 같은 칼날)
        so.ApplyModifiedProperties();
        anchor.Rebuild(true);
        if (anchor.Assembly) Selection.activeGameObject = anchor.Assembly.gameObject;
    }

    /// <summary>가드·핸들 칸: 미리보기에서만 교체(저장 안 한 위치 수정은 사라짐).</summary>
    public static void Swap(PartDefinition def)
    {
        var anchor = FindAnchor();
        if (Ready(anchor)) anchor.SetPreviewPart(def);
    }

    public static void Save()
    {
        var anchor = Editing();
        if (anchor == null) return;
        var blade = anchor.Placement.StartPart;
        var fit = blade.fit ? blade.fit : CreateFit(blade);
        anchor.Assembly.CollectAttachments(_buf);
        var sockets = Write(fit.SocketsOf(blade), a => a.hostDef == blade);
        Undo.RecordObject(fit, "블레이드 부착 위치 저장");
        // 칼날 자신의 소켓만 칼날별로 가진다(보석 위치는 가드 정의에만 — 칼날별로 덮어쓰지 않음)
        fit.hosts = new[] { new BladeFit.HostSockets { host = blade, sockets = sockets } };
        EditorUtility.SetDirty(fit);
        AssetDatabase.SaveAssets();
        Debug.Log($"[블레이드 에디터] {blade.name} 가드·핸들 위치 저장: {AssetDatabase.GetAssetPath(fit)}");
        SaveGuard(false);
    }

    public static void SaveGuard(bool needEditing)
    {
        var anchor = Editing();
        if (anchor == null) return;
        var guard = anchor.PreviewPart(PartSlot.Guard);
        if (guard == null) { if (needEditing) Debug.LogWarning("[블레이드 에디터] 미리보기에 가드가 없습니다."); return; }
        anchor.Assembly.CollectAttachments(_buf);
        Undo.RecordObject(guard, "가드 보석 위치 저장");
        guard.sockets = Write(guard.sockets, a => a.hostDef == guard);
        EditorUtility.SetDirty(guard);
        AssetDatabase.SaveAssets();
        Debug.Log($"[블레이드 에디터] {guard.name} 보석 위치 저장 (모든 칼날 공용)");
    }

    /// <summary>host 소켓 복사본에 _buf 중 조건에 맞는 파츠의 현재 포즈를 되돌려 쓴다(AttachMath.Place·SocketPose의 역계산).</summary>
    static AttachPoint[] Write(AttachPoint[] src, System.Func<SwordAssembly.Attachment, bool> match)
    {
        var sockets = src?.Select(BladePartResolver.Clone).ToArray();
        if (sockets == null) return null;
        foreach (var a in _buf)
        {
            if (!match(a) || a.def.plug == null || a.socket >= sockets.Length) continue;
            var world = a.tr.position + a.tr.rotation * Vector3.Scale(a.def.plug.position, a.def.scale);
            sockets[a.socket].position = a.hostTr.InverseTransformPoint(world);
            sockets[a.socket].euler = (Quaternion.Inverse(a.hostTr.rotation) * a.tr.rotation * Quaternion.Euler(a.def.plug.euler)).eulerAngles;
        }
        return sockets;
    }

    static SwordAnchor Editing()
    {
        var anchor = FindAnchor();
        if (!Ready(anchor)) return null;
        if (!anchor.Editable || !anchor.Assembly) { Debug.LogWarning("[블레이드 에디터] 먼저 불러오기를 누르세요."); return null; }
        return anchor;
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
        AssetDatabase.CreateAsset(fit, AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{blade.name}_Fit.asset"));
        Undo.RecordObject(blade, "칼날 부착 위치 연결");
        blade.fit = fit;
        EditorUtility.SetDirty(blade);
        return fit;
    }
}
