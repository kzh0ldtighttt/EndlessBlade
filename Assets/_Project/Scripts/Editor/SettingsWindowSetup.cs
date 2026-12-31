using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>환경설정 창에 제목·스크롤·뒤로 가기와 해상도·화면 모드·밝기·텍스트 크기 줄을 만든다. 한 번만 실행하고, 그 뒤의 배치는 프리팹에서 고친다.
/// 있던 줄과 버튼은 옮기기만 해 참조(PauseOverlay의 계속하기 등)가 유지된다.</summary>
public static class SettingsWindowSetup
{
    const string Folder = "Assets/_Project/Prefabs/UI/", Sprites = "Assets/_Project/Art/UI/Sprites/Pause/";
    static readonly Vector2 Panel = new Vector2(700f, 474f);
    const float RowWidth = 612f, RowHeight = 36f, RowGap = 4f, ViewTop = 72f, ViewHeight = 316f;   // 8줄 = 36×8 + 4×7 (웹은 다 들어오고, PC의 10줄은 스크롤)

    [MenuItem("EndlessBlade/Setup Settings Window")]
    public static void Run()
    {
        var root = PrefabUtility.LoadPrefabContents(Folder + "SettingsPanel.prefab");
        try
        {
            if (root.transform.Find("Scroll")) { Debug.LogError("환경설정 창이 이미 만들어져 있음"); return; }
            Build((RectTransform)root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, Folder + "SettingsPanel.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        root = PrefabUtility.LoadPrefabContents(Folder + "PauseOverlay.prefab");
        try
        {
            var panel = (RectTransform)root.GetComponentInChildren<SettingsPanel>(true).transform;
            panel.sizeDelta = Panel;   // 이 프리팹이 옛 크기를 덮어쓰고 있음
            Set(root.GetComponentInChildren<PauseMenu>(true), "backButton", panel.Find("BackButton").GetComponent<Button>());
            PrefabUtility.SaveAsPrefabAsset(root, Folder + "PauseOverlay.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log("settings window ok");
    }

    static void Build(RectTransform panel)
    {
        panel.sizeDelta = Panel;
        var resume = (RectTransform)panel.Find("ResumeButton");

        var title = Object.Instantiate(panel.Find("Row_Sfx/Label").gameObject, panel).GetComponent<Text>();
        title.name = "Title";
        title.fontSize = title.resizeTextMaxSize = 24;
        title.alignment = TextAnchor.MiddleCenter;
        Key(title, "pause.settings");
        Place(title.rectTransform, 0f, -47f, RowWidth, 36f);

        var content = Scroll(panel);
        foreach (var name in new[] { "Row_Sfx", "Row_Resolution", "Row_ScreenMode", "Row_Brightness", "Row_CellSize", "Row_Levels", "Row_Dither", "Row_Mix", "Row_TextSize", "Row_Language" })
        {
            var row = panel.Find(name);
            if (!row)
            {
                row = Object.Instantiate(panel.Find(name == "Row_ScreenMode" ? "Row_Language" : "Row_Sfx"), panel);
                row.name = name;
            }
        }
        // 견본(Row_Sfx, Row_Language)을 다 쓴 뒤에 옮긴다
        SliderRow(Move(panel, content, "Row_Sfx"), null);
        var resolution = SliderRow(Move(panel, content, "Row_Resolution"), "setting.resolution", 140f);
        var mode = Move(panel, content, "Row_ScreenMode");
        var brightness = SliderRow(Move(panel, content, "Row_Brightness"), "setting.brightness");
        foreach (var name in new[] { "Row_CellSize", "Row_Levels", "Row_Dither", "Row_Mix" }) SliderRow(Move(panel, content, name), null);
        var textSize = SliderRow(Move(panel, content, "Row_TextSize"), "setting.textSize");
        RadioRow(Move(panel, content, "Row_Language"));

        Object.DestroyImmediate(resolution.Find("Slider/Ticks").gameObject);   // 목록 길이가 모니터마다 달라 눈금이 맞지 않음
        AddRow(panel.GetComponent<SettingsPanel>(), Setting.Brightness, brightness);
        AddRow(panel.GetComponent<SettingsPanel>(), Setting.TextSize, textSize);

        var screen = panel.gameObject.AddComponent<ScreenRows>();
        Set(screen, "resolutionRow", resolution.gameObject);
        Set(screen, "modeRow", mode.gameObject);
        Set(screen, "resolution", resolution.GetComponentInChildren<Slider>(true));
        Set(screen, "resolutionValue", resolution.Find("Value").GetComponent<Text>());
        ModeToggles(mode, screen);

        var back = Object.Instantiate(resume.gameObject, panel).GetComponent<RectTransform>();
        back.name = "BackButton";
        Key(back.Find("Label").GetComponent<Text>(), "pause.back");
        float y = -(ViewTop + ViewHeight + 14f + resume.sizeDelta.y * 0.5f), x = resume.sizeDelta.x * 0.5f + 6f;
        back.anchoredPosition = new Vector2(-x, y);
        resume.anchoredPosition = new Vector2(x, y);
    }

    static RectTransform Scroll(RectTransform panel)
    {
        var view = Make("Scroll", panel, typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        Place(view, 0f, -(ViewTop + ViewHeight * 0.5f), RowWidth, ViewHeight);
        view.anchoredPosition += new Vector2(-8f, 0f);   // 오른쪽에 스크롤바 자리
        view.GetComponent<Image>().color = Color.clear;   // 줄 사이 빈 곳에서도 휠을 받음

        var content = Make("Content", view, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = content.pivot = Vector2.one;
        content.sizeDelta = content.anchoredPosition = Vector2.zero;
        var column = content.GetComponent<VerticalLayoutGroup>();
        column.spacing = RowGap;
        column.childControlWidth = column.childControlHeight = column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 가로 그림(Slider_Track·Slider_Fill)을 그대로 쓰려고 가로 스크롤바를 90도 세움: 왼쪽 끝이 아래
        var bar = Make("Scrollbar", panel, typeof(Image), typeof(Scrollbar));
        Place(bar, RowWidth * 0.5f + 6f, -(ViewTop + ViewHeight * 0.5f), ViewHeight, 12f);
        bar.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Sliced(bar, "Slider_Track", 4f);
        var handle = Make("Handle", bar, typeof(Image));
        handle.sizeDelta = new Vector2(0f, -4f);
        Sliced(handle, "Slider_Fill", 3.75f);
        var scrollbar = bar.GetComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handle.GetComponent<Image>();
        scrollbar.direction = Scrollbar.Direction.LeftToRight;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

        var scroll = view.GetComponent<ScrollRect>();
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 7f;   // 휠 한 칸 = 6 × 7 = 한 줄 남짓
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }

    static Transform Move(Transform panel, Transform content, string name)
    {
        var row = panel.Find(name);
        row.SetParent(content, false);
        return row;
    }

    /// <summary>이름 | 슬라이더(남는 폭) | 값. 이름이 두 줄이 되면 줄 높이가 따라 커진다.</summary>
    static Transform SliderRow(Transform row, string key, float valueWidth = 88f)
    {
        Label(row, key);
        var slider = Size(row.Find("Slider"), -1f, RowHeight);
        slider.flexibleWidth = 1f;
        Size(row.Find("Value"), valueWidth, -1f);
        Wrap(row.Find("Value").GetComponent<Text>());
        return row;
    }

    static void RadioRow(Transform row)
    {
        Label(row, null);
        foreach (var toggle in row.GetComponentsInChildren<Toggle>(true))
        {
            Line(toggle.gameObject, 6f);
            Size(toggle.transform, -1f, RowHeight);
            Size(toggle.transform.Find("Radio"), 22f, 22f).preferredHeight = 22f;   // 비우면 그림 원본 높이(128)로 늘어남
            Wrap(toggle.transform.Find("Label").GetComponent<Text>());
        }
    }

    static void ModeToggles(Transform row, ScreenRows screen)
    {
        RadioRow(row);
        Label(row, "setting.screenMode");
        var toggles = row.GetComponentsInChildren<Toggle>(true);
        Object.DestroyImmediate(toggles[3].gameObject);
        var so = new SerializedObject(screen);
        var list = so.FindProperty("modes");
        list.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            toggles[i].name = "Mode_" + (ScreenMode)i;
            var text = toggles[i].transform.Find("Label").GetComponent<Text>();
            text.font = row.Find("Label").GetComponent<Text>().font;   // 언어 버튼은 언어마다 글꼴이 고정돼 있음
            text.fontSize = 16;   // 일본어 세 이름이 한 줄에 들어가는 크기(폭 288 / 308)
            Key(text, "setting.screenMode." + i);
            list.GetArrayElementAtIndex(i).objectReferenceValue = toggles[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Label(Transform row, string key)
    {
        if (!row.GetComponent<LayoutGroup>()) Line(row.gameObject, 10f);
        Size(row, -1f, RowHeight);
        var text = row.Find("Label").GetComponent<Text>();
        Size(text.transform, 190f, -1f);
        Wrap(text);
        if (key != null) Key(text, key);
    }

    static void Line(GameObject go, float spacing)
    {
        var line = go.AddComponent<HorizontalLayoutGroup>();
        line.spacing = spacing;
        line.childAlignment = TextAnchor.MiddleLeft;
        line.childControlWidth = line.childControlHeight = true;
        line.childForceExpandWidth = line.childForceExpandHeight = false;
    }

    /// <summary>폭·높이를 정한다(-1 = 내용에 맡김). 폭은 고정, 높이는 최소.</summary>
    static LayoutElement Size(Transform t, float width, float height)
    {
        var e = t.GetComponent<LayoutElement>();
        if (!e) e = t.gameObject.AddComponent<LayoutElement>();
        e.minWidth = e.preferredWidth = width;
        e.minHeight = height;
        return e;
    }

    /// <summary>칸이 글자를 따라 커지므로 자동 축소 대신 줄을 바꾼다.</summary>
    static void Wrap(Text text)
    {
        text.resizeTextForBestFit = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
    }

    static void Key(Text text, string key)
    {
        var loc = text.GetComponent<LocalizedText>();
        if (!loc) loc = text.gameObject.AddComponent<LocalizedText>();
        var so = new SerializedObject(loc);
        so.FindProperty("key").stringValue = key;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddRow(SettingsPanel panel, Setting setting, Transform row)
    {
        var so = new SerializedObject(panel);
        var rows = so.FindProperty("rows");
        rows.arraySize++;
        var e = rows.GetArrayElementAtIndex(rows.arraySize - 1);
        e.FindPropertyRelative("setting").intValue = (int)setting;
        e.FindPropertyRelative("slider").objectReferenceValue = row.GetComponentInChildren<Slider>(true);
        e.FindPropertyRelative("value").objectReferenceValue = row.Find("Value").GetComponent<Text>();
        e.FindPropertyRelative("tick").objectReferenceValue = row.Find("Slider/Ticks/Tick");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Set(Component target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static RectTransform Make(string name, Transform parent, params System.Type[] parts)
    {
        var rt = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer }.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        foreach (var part in parts) rt.gameObject.AddComponent(part);
        return rt;
    }

    /// <summary>패널 위쪽 가운데를 기준으로 놓는다(있던 줄·버튼과 같은 방식).</summary>
    static void Place(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(width, height);
    }

    static void Sliced(RectTransform rt, string sprite, float multiplier)
    {
        var image = rt.GetComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Sprites + sprite + ".png");
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = multiplier;
    }
}
