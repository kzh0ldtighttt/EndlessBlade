using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class MobileSetup
{
    [MenuItem("EndlessBlade/Setup Mobile Prototype")]
    public static void Run()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.Android.renderOutsideSafeArea = true;
        PlayerSettings.defaultWebScreenWidth = 540;   // itch.io 세로 시연
        PlayerSettings.defaultWebScreenHeight = 960;

        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/CustomizeScene.unity");
        if (GameObject.Find("MainCanvas") == null)
        {
            var canvasGo = new GameObject("MainCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 어떤 비율에서도 1080x1920 영역이 화면 안에 들어오게

            var bg = Child(canvasGo.transform, "Background", typeof(Image));
            Stretch(bg); bg.GetComponent<Image>().color = new Color(0.1f, 0.1f, 0.13f);

            var safe = Child(canvasGo.transform, "SafeArea", typeof(SafeAreaFitter));
            Stretch(safe);
            var top = Child(safe.transform, "Top_SwordInfo", typeof(Image));
            var mid = Child(safe.transform, "Center_Preview", typeof(RawImage));
            var bot = Child(safe.transform, "Bottom_Parts", typeof(Image));
            Band(top, 0.88f, 1f); Band(mid, 0.38f, 0.88f); Band(bot, 0f, 0.38f);
            top.GetComponent<Image>().color = new Color(1, 1, 1, 0.08f);
            bot.GetComponent<Image>().color = new Color(1, 1, 1, 0.08f);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    static GameObject Child(Transform p, string n, params System.Type[] t)
    {
        var go = new GameObject(n, typeof(RectTransform));
        foreach (var c in t) go.AddComponent(c);
        go.transform.SetParent(p, false);
        return go;
    }
    static void Stretch(GameObject g) { var r = (RectTransform)g.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void Band(GameObject g, float y0, float y1) { var r = (RectTransform)g.transform; r.anchorMin = new Vector2(0, y0); r.anchorMax = new Vector2(1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
}
