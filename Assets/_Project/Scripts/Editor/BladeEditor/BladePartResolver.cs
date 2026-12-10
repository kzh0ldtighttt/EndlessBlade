using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 블레이드 에디터 칸에 넣은 것을 slot 파츠 정의로 바꾼다. 정의는 그대로, Art/Models/Sword/<종류> 폴더의 glb는 연결된 정의를 찾고
/// 없으면 Data/Parts에 만든다(크기·결합점·소켓·소리는 같은 종류 기존 정의 값 복사).
/// </summary>
public static class BladePartResolver
{
    const string PartsFolder = "Assets/_Project/Data/Parts";

    public static PartDefinition Resolve(Object o, PartSlot slot)
    {
        if (o is PartDefinition p) return p.slot == slot ? p : null;
        var path = AssetDatabase.GetAssetPath(o);
        if (!(o is GameObject model) || !path.Contains($"/Art/Models/Sword/{slot}/")) return null;
        var defs = AssetDatabase.FindAssets("t:PartDefinition", new[] { PartsFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<PartDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(d => d).ToList();
        var found = defs.FirstOrDefault(d => d.prefab == model);
        if (found) return found;
        var template = defs.FirstOrDefault(d => d.slot == slot && d.prefab);
        var def = ScriptableObject.CreateInstance<PartDefinition>();
        def.partId = def.displayName = model.name;
        def.slot = slot;
        def.prefab = model;
        if (template)
        {
            def.scale = template.scale;
            def.attachSound = template.attachSound;
            def.plug = Clone(template.plug);
            def.sockets = template.sockets?.Select(Clone).ToArray();
        }
        AssetDatabase.CreateAsset(def, AssetDatabase.GenerateUniqueAssetPath($"{PartsFolder}/{model.name}.asset"));
        AssetDatabase.SaveAssets();
        Debug.Log($"[블레이드 에디터] {slot} 정의 생성: {AssetDatabase.GetAssetPath(def)}" + (template ? $" ({template.name} 값 복사)" : ""));
        return def;
    }

    public static AttachPoint Clone(AttachPoint p) => p == null ? null : new AttachPoint
    {
        id = p.id, position = p.position, euler = p.euler, radius = p.radius, accepts = p.accepts,
    };
}
