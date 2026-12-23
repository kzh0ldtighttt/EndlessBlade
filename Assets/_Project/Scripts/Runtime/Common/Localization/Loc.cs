using UnityEngine;

/// <summary>지금 언어(환경설정의 Setting.Language)로 번역 표(Resources/Localization/texts)를 읽는다. 언어가 바뀌면 GameSettings.LanguageChanged.
/// 일본어·중국어는 표에 쓰인 글자만 담은 글꼴(Tools/Fonts/subset_fonts.py)을 쓰고, 한국어·영어는 화면이 원래 쓰던 글꼴 그대로다.</summary>
public static class Loc
{
    static TextTable _table;
    static Font[] _fonts;

    static int Language => GameSettings.Index(Setting.Language);

    static void Load()
    {
        if (_table != null) return;
        _table = new TextTable(Resources.Load<TextAsset>("Localization/texts").text);
        _fonts = new Font[_table.Codes.Length];
        for (int i = 0; i < _fonts.Length; i++) _fonts[i] = Resources.Load<Font>("Localization/" + _table.Codes[i]);
    }

    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return "";
        Load();
        if (!_table.TryGet(key, Language, out var text)) Debug.LogError("번역 표에 없는 문구: " + key);
        return text;
    }

    public static string Get(string key, params object[] args) => string.Format(Get(key), args);

    /// <summary>지금 언어의 글꼴. 따로 없으면 own.</summary>
    public static Font Font(Font own)
    {
        Load();
        var font = _fonts[Language];
        return font ? font : own;
    }
}
