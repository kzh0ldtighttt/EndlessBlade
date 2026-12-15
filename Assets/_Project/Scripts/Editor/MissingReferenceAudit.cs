using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>빌드 씬과 _Project 프리팹의 누락 스크립트·누락 오브젝트 참조를 센다(에셋 이동·삭제 전후 비교용, 수정 없음).
/// 메뉴 EndlessBlade/누락 참조 검사 또는 MissingReferenceAudit.Run(). 열린 씬을 저장하지 않고 바꾸지 않도록, 씬은 추가로 열었다 닫는다.</summary>
public static class MissingReferenceAudit
{
    [MenuItem("EndlessBlade/누락 참조 검사")]
    static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        var sb = new StringBuilder();
        int total = 0;
        foreach (var s in EditorBuildSettings.scenes)
        {
            var scene = EditorSceneManager.GetSceneByPath(s.path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Additive);
            int n = 0;
            foreach (var root in scene.GetRootGameObjects()) n += Count(root, sb, s.path);
            if (opened) EditorSceneManager.CloseScene(scene, true);
            sb.AppendLine($"{s.path}: {n}");
            total += n;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try { int n = Count(root, sb, path); if (n > 0) sb.AppendLine($"{path}: {n}"); total += n; }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        sb.Insert(0, $"[MissingReferenceAudit] 누락 합계 {total}\n");
        return sb.ToString();
    }

    static int Count(GameObject root, StringBuilder sb, string where)
    {
        int n = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            if (missingScripts > 0) { n += missingScripts; sb.AppendLine($"  {where} {t.name}: 누락 스크립트 {missingScripts}"); }
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null) continue;
                var p = new SerializedObject(c).GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (p.objectReferenceValue != null || p.objectReferenceInstanceIDValue == 0) continue;
                    n++;
                    sb.AppendLine($"  {where} {t.name}/{c.GetType().Name}.{p.propertyPath}: 누락 참조");
                }
            }
        }
        return n;
    }
}
