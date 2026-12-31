using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class LocalizationTests
{
    static TextTable Table() => new TextTable(Resources.Load<TextAsset>("Localization/texts").text);

    [Test]
    public void EveryText_IsFilled_WithTheSamePlaceholders()
    {
        var table = Table();
        CollectionAssert.AreEqual(new[] { "ko", "ja", "zh-Hans", "en" }, table.Codes);
        Assert.AreEqual(table.Codes.Length, SettingOptions.Count(Setting.Language));
        foreach (var key in table.Keys)
        {
            table.TryGet(key, 0, out var korean);
            for (int l = 0; l < table.Codes.Length; l++)
            {
                table.TryGet(key, l, out var text);
                Assert.IsNotEmpty(text, key + " " + table.Codes[l]);
                Assert.AreEqual(Holes(korean), Holes(text), key + " " + table.Codes[l]);
            }
        }
    }

    static string Holes(string text) => string.Join("", Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v));

    /// <summary>표를 고친 뒤 Tools/Fonts/subset_fonts.py를 다시 돌리지 않으면 여기서 걸린다.</summary>
    [TestCase(1)]
    [TestCase(2)]
    public void SubsetFont_HasEveryCharacter(int language)
    {
        var table = Table();
        var font = Resources.Load<Font>("Localization/" + table.Codes[language]);
        Assert.IsTrue(font, table.Codes[language]);
        var used = string.Concat(table.Keys.Select(k => { table.TryGet(k, language, out var t); return t; }))
                   + SettingOptions.Label(Setting.Language, language) + "0123456789%+=/*↑.×";
        Assert.IsEmpty(new string(used.Distinct().Where(c => c != '\n' && !font.HasCharacter(c)).ToArray()));
    }

    /// <summary>화면 글자가 칸보다 넓거나(줄이 바뀌거나 삐져나옴) 높지 않은지 네 언어로 잰다. 글자가 줄어드는 칸(Best Fit)도 원래 크기로 들어가야 통과.</summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void ScreenTexts_FitTheirBoxes(int language)
    {
        var table = Table();
        System.Func<string, string> get = key => { Assert.IsTrue(table.TryGet(key, language, out var t), key); return t; };
        var font = Resources.Load<Font>("Localization/" + table.Codes[language]);
        var bad = new System.Text.StringBuilder();

        foreach (var prefab in new[] { "PauseOverlay", "InteractionHud" })
            foreach (var label in Load(prefab).GetComponentsInChildren<LocalizedText>(true))
            {
                if (label.GetComponentInParent<SettingsPanel>(true)) continue;   // 칸 크기를 LayoutGroup이 정함: SettingsTexts_Fit
                var key = new SerializedObject(label).FindProperty("key").stringValue;
                if (key.Length > 0) Measure(label.GetComponent<Text>(), get(key), font, bad);
            }

        var hud = new SerializedObject(Load("InteractionHud").GetComponentInChildren<InteractionHud>(true));
        var prompt = (Text)hud.FindProperty("prompt").objectReferenceValue;
        var corner = (Text)hud.FindProperty("cornerPrompt").objectReferenceValue;
        var names = table.Keys.Where(k => k.StartsWith("station.")).Select(get).ToArray();
        var ores = table.Keys.Where(k => k.StartsWith("rawOre.") || k == "ore.hematite" || k == "ore.magnetite").Select(get).ToArray();   // 집기 안내에 들어가는 광석 이름
        foreach (var key in table.Keys.Where(k => k.StartsWith("prompt.")))
            foreach (var text in (key.StartsWith("prompt.pickOre") ? ores : names).Select(n => string.Format(get(key), "E", n)).Distinct()) Measure(prompt, text, font, bad);
        Measure(corner, string.Format(get("corner.leave"), "E"), font, bad);
        Measure(corner, string.Format(get("corner.inspect"), "W/S", get("key.wheelClick")), font, bad);
        Measure(corner, string.Format(get("corner.placing"), get("key.wheel"), "E", "Q"), font, bad);
        Measure(corner, string.Format(get("corner.widthEdit"), get("key.wheelUp"), get("key.wheelDown"), "E"), font, bad);
        Measure(corner, string.Format(get("corner.setDown"), "Q"), font, bad);
        Measure(corner, string.Format(get("corner.dye"), "E", "Q"), font, bad);
        Measure(corner, string.Format(get("corner.confirm"), "E"), font, bad);
        foreach (var prefab in new[] { "DyeScreen", "AssistantScreen", "ShopScreen" })
            foreach (var label in Load(prefab).GetComponentsInChildren<LocalizedText>(true))
                Measure(label.GetComponent<Text>(), get(new SerializedObject(label).FindProperty("key").stringValue), font, bad);
        var card = (Text)new SerializedObject(Load("ShopScreen").GetComponentInChildren<ShopView>(true)).FindProperty("cards").GetArrayElementAtIndex(0).FindPropertyRelative("label").objectReferenceValue;
        foreach (var key in table.Keys.Where(k => k.StartsWith("ore."))) Measure(card, get(key), font, bad);
        var board = Load("RepairBoard");
        Measure(board.GetComponentsInChildren<LocalizedText>(true).Last().GetComponent<Text>(), get("repair.accept"), font, bad);
        var slip = new SerializedObject(board.GetComponent<RepairBoardView>()).FindProperty("slips").GetArrayElementAtIndex(0);
        System.Func<string, Text> field = name => (Text)slip.FindPropertyRelative(name).objectReferenceValue;
        foreach (var job in AssetDatabase.LoadAssetAtPath<RepairTerms>("Assets/_Project/Data/Contracts/Repairs.asset").jobs)
        {
            Measure(field("request"), get(job.requestKey), font, bad, wrap: true);
            Measure(field("needs"), string.Join("\n", string.Format(get("repair.hits"), 10), string.Format(get("repair.quenches"), 3), string.Format(get("repair.grind"), 100)), font, bad);
        }
        Assert.IsEmpty(bad.ToString());
    }

    /// <summary>환경설정 창: 글자 크기 3단계마다 배치를 다시 계산한 뒤 값·버튼은 한 줄, 항목 이름은 (크게에서만) 줄을 바꿔 칸에 들어가는지. 보통 크기에서는 스크롤 없이 다 들어와야 한다.</summary>
    [Test]
    public void SettingsTexts_Fit([Values(0, 1, 2, 3)] int language, [Values(0, 1, 2)] int size)
    {
        var table = Table();
        System.Func<string, string> get = key => { Assert.IsTrue(table.TryGet(key, language, out var t), key); return t; };
        var font = Resources.Load<Font>("Localization/" + table.Codes[language]);
        float scale = SettingOptions.Value(Setting.TextSize, size);
        var bad = new System.Text.StringBuilder();
        var overlay = Object.Instantiate(Load("PauseOverlay"));
        try
        {
            overlay.GetComponent<CanvasScaler>().enabled = false;   // 배율 1에서 잼(Measure와 같게)
            var panel = overlay.GetComponentInChildren<SettingsPanel>(true);
            panel.gameObject.SetActive(true);
            var scroll = panel.GetComponentInChildren<ScrollRect>(true);
            foreach (var text in scroll.GetComponentsInChildren<Text>(true))
            {
                text.fontSize = SettingOptions.ScaledSize(text.fontSize, scale);
                var label = text.GetComponent<LocalizedText>();
                if (!label) continue;   // 언어 이름은 글꼴·글자가 고정
                if (font) text.font = font;
                var key = new SerializedObject(label).FindProperty("key").stringValue;
                if (key.Length > 0) text.text = get(key);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);

            foreach (var toggle in scroll.GetComponentsInChildren<Toggle>(true)) { var t = toggle.GetComponentInChildren<Text>(true); Measure(t, t.text, t.font, bad); }
            foreach (Transform row in scroll.content) { var t = row.Find("Label").GetComponent<Text>(); Measure(t, t.text, t.font, bad, wrap: size == 2); }
            var rows = new SerializedObject(panel).FindProperty("rows");
            for (int r = 0; r < rows.arraySize; r++)
            {
                var row = rows.GetArrayElementAtIndex(r);
                var setting = (Setting)row.FindPropertyRelative("setting").intValue;
                var box = (Text)row.FindPropertyRelative("value").objectReferenceValue;
                for (int i = 0; i < SettingOptions.Count(setting); i++)
                {
                    var value = SettingOptions.Label(setting, i);
                    box.text = SettingOptions.LabelIsKey(setting) ? get(value) : value;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                    Measure(box, box.text, box.font, bad);
                }
            }
            var resolution = (Text)new SerializedObject(panel.GetComponent<ScreenRows>()).FindProperty("resolutionValue").objectReferenceValue;
            resolution.text = ScreenRules.Label(new Vector2Int(3840, 2160));
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            Measure(resolution, resolution.text, resolution.font, bad);
            Assert.IsEmpty(bad.ToString());
            if (size == 1) Assert.LessOrEqual(scroll.content.rect.height, ((RectTransform)scroll.transform).rect.height);
        }
        finally { Object.DestroyImmediate(overlay); }
    }

    static GameObject Load(string prefab) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/" + prefab + ".prefab");

    static void Measure(Text box, string text, Font font, System.Text.StringBuilder bad, bool wrap = false)
    {
        var settings = box.GetGenerationSettings(Vector2.zero);
        settings.font = font ? font : box.font;
        settings.fontSize = box.fontSize;
        settings.resizeTextForBestFit = false;
        settings.scaleFactor = 1f;
        settings.horizontalOverflow = HorizontalWrapMode.Overflow;
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        if (wrap)   // 칸 폭에서 줄을 바꿔도 되는 글: 높이만 봄
        {
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.generationExtents = new Vector2(box.rectTransform.rect.width, 0f);
        }
        var size = new Vector2(wrap ? 0f : new TextGenerator().GetPreferredWidth(text, settings), new TextGenerator().GetPreferredHeight(text, settings));
        var room = box.rectTransform.rect.size;
        if (room.x <= 0f) room.x += 1080f;   // 화면 폭에 맞춘 칸(프리팹에는 캔버스 폭이 없음): 기준 해상도 폭
        if (size.x > room.x || size.y > room.y) bad.AppendLine(box.transform.parent.name + "/" + box.name + " \"" + text.Replace("\n", " | ") + "\" " + size + " > " + room);
    }

    [Test]
    public void UnsupportedSystemLanguage_StartsInEnglish()
    {
        Assert.AreEqual(0, SettingOptions.DefaultLanguage(SystemLanguage.Korean));
        Assert.AreEqual(1, SettingOptions.DefaultLanguage(SystemLanguage.Japanese));
        Assert.AreEqual(2, SettingOptions.DefaultLanguage(SystemLanguage.Chinese));
        Assert.AreEqual(3, SettingOptions.DefaultLanguage(SystemLanguage.ChineseTraditional));
        Assert.AreEqual(3, SettingOptions.DefaultLanguage(SystemLanguage.French));
    }
}
