using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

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
                   + SettingOptions.Label(Setting.Language, language) + "0123456789%+=/*↑.";
        Assert.IsEmpty(new string(used.Distinct().Where(c => c != '\n' && !font.HasCharacter(c)).ToArray()));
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
