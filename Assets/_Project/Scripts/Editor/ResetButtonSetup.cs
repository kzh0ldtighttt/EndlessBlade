using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>하단 왼쪽 시안 버튼 자리 위에 투명 임시 리셋 버튼을 올린다.</summary>
public static class ResetButtonSetup
{
    [MenuItem("EndlessBlade/Setup Reset Button")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        var parent = GameObject.Find("Bottom_Parts").transform;
        var t = parent.Find("Btn_Reset");
        var go = t ? t.gameObject : new GameObject("Btn_Reset", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        // 시안 왼쪽 버튼 위치: 1080x1920 기준 x 80~518, y(아래서) 92~208 → Bottom_Parts(높이 0.30) 비율로 환산
        rt.anchorMin = new Vector2(80f / 1080f, 92f / 1920f / 0.30f); rt.anchorMax = new Vector2(518f / 1080f, 208f / 1920f / 0.30f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>(); img.color = new Color(1, 1, 1, 0f);   // 투명(눌림만 받음)
        var btn = go.GetComponent<Button>(); btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;

        var lt = go.transform.Find("Label");
        var lgo = lt ? lt.gameObject : new GameObject("Label", typeof(RectTransform), typeof(Text));
        lgo.transform.SetParent(go.transform, false);
        var lr = (RectTransform)lgo.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        var tx = lgo.GetComponent<Text>();
        tx.text = "RESET"; tx.alignment = TextAnchor.MiddleCenter; tx.fontSize = 44; tx.raycastTarget = false;
        tx.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tx.color = new Color(0.72f, 0.78f, 0.9f, 1f);

        var rb = go.GetComponent<ResetButton>() ?? go.AddComponent<ResetButton>();
        var so = new SerializedObject(rb);
        so.FindProperty("placement").objectReferenceValue = Object.FindAnyObjectByType<PartPlacementController>();
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("reset button ok");
    }
}
