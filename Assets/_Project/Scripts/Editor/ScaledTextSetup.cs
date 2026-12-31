using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>게임 UI의 모든 Text에 ScaledText를 붙인다. 이미 붙은 것은 건너뛰므로 새 UI를 만든 뒤 다시 실행해도 된다.
/// 열려 있는 씬은 저장하지 않고 변경 표시만 한다(작업 중인 변경이 함께 저장되지 않게).</summary>
public static class ScaledTextSetup
{
    // SettingsPanel이 PauseOverlay보다 먼저: 안에 든 것이 이미 붙은 상태로 보이게
    static readonly string[] Prefabs = { "SettingsPanel", "PauseOverlay", "InteractionHud", "RepairBoard", "ShopScreen", "DyeScreen", "AssistantScreen", "TouchToStart" };
    static readonly string[] Scenes = { "CustomizeScene", "RefinementScene" };

    [MenuItem("EndlessBlade/Setup Scaled Texts")]
    public static void Run()
    {
        int added = 0;
        foreach (var name in Prefabs)
        {
            string path = "Assets/_Project/Prefabs/UI/" + name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            int n = Attach(root);
            if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            added += n;
        }
        foreach (var name in Scenes)
        {
            string path = "Assets/_Project/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool open = scene.isLoaded;
            if (!open) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            int n = 0;
            foreach (var root in scene.GetRootGameObjects()) n += Attach(root);
            if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
            if (!open)
            {
                if (n > 0) EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
            added += n;
        }
        Debug.Log("scaled texts: " + added);
    }

    static int Attach(GameObject root)
    {
        int n = 0;
        foreach (var text in root.GetComponentsInChildren<Text>(true))
        {
            if (text.GetComponent<ScaledText>() || (text.transform.parent && text.transform.parent.name == "PH_PauseButton")) continue;   // 일시 정지 버튼의 II는 글자가 아니라 그림 대신
            var so = new SerializedObject(text.gameObject.AddComponent<ScaledText>());
            so.FindProperty("grows").boolValue = text.horizontalOverflow == HorizontalWrapMode.Overflow || (text.transform.parent && text.transform.parent.GetComponent<LayoutGroup>());
            so.ApplyModifiedPropertiesWithoutUndo();
            n++;
        }
        return n;
    }
}
