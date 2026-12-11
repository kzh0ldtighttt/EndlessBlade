using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>결합 효과음 오브젝트를 씬에 만들고 재질별 클립을 연결한다.</summary>
public static class SfxSetup
{
    [MenuItem("EndlessBlade/Setup Sfx")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        var go = GameObject.Find("AttachSound") ?? new GameObject("AttachSound", typeof(AudioSource));
        var s = go.GetComponent<AttachSound>() ?? go.AddComponent<AttachSound>();
        var so = new SerializedObject(s);
        so.FindProperty("placement").objectReferenceValue = Object.FindAnyObjectByType<PartPlacementController>();
        var table = new (PartSound kind, string[] names)[]
        {
            (PartSound.Metal, new[] { "clang_1", "clang_2", "thud_1", "thud_2" }),
            (PartSound.Gem,   new[] { "gem_1" }),
            (PartSound.Soft,  new[] { "soft_1" }),
        };
        var sets = so.FindProperty("sets"); sets.arraySize = table.Length;
        for (int i = 0; i < table.Length; i++)
        {
            var e = sets.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("kind").enumValueIndex = (int)table[i].kind;
            var clips = e.FindPropertyRelative("clips"); clips.arraySize = table[i].names.Length;
            for (int j = 0; j < clips.arraySize; j++)
                clips.GetArrayElementAtIndex(j).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Sfx/" + table[i].names[j] + ".wav");
        }
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("sfx ok sets=" + sets.arraySize + " gem0=" + (sets.GetArrayElementAtIndex(1).FindPropertyRelative("clips").GetArrayElementAtIndex(0).objectReferenceValue != null));
    }
}
