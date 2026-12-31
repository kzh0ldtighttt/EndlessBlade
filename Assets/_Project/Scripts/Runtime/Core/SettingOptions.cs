using System;

/// <summary>환경설정 항목. 저장 키로도 쓰이므로 이름을 바꾸지 말 것.</summary>
public enum Setting { Sfx, CellSize, Levels, Dither, Mix, Language, Brightness, TextSize }

/// <summary>환경설정 항목마다 고를 수 있는 값과 화면에 보일 글자(씬과 무관한 순수 로직). 슬라이더는 값 대신 순서(index)를 움직인다.</summary>
public static class SettingOptions
{
    static readonly float[] CellSizes = { 1f, 2f, 3f, 4f, 5f, 6f };
    static readonly float[] LevelSteps = { 8f, 16f, 32f, 64f };
    static readonly float[] Dithers = { 0f, 16f, 32f };
    static readonly float[] Mixes = { 0f, 0.5f, 1f };
    // 저장 값 = 순서. 번역 표(texts)의 언어 순서와 같고, 저장된 선택이 바뀌므로 순서를 바꾸지 말 것
    static readonly float[] Languages = { 0f, 1f, 2f, 3f };
    static readonly string[] LanguageNames = { "한국어", "日本語", "简体中文", "English" };
    static readonly float[] Percents = BuildPercents();
    static readonly float[] Brightnesses = BuildBrightnesses();
    static readonly float[] TextSizes = { 0.85f, 1f, 1.2f };   // 작게·보통·크게(원래 글자 크기의 배율)

    static float[] BuildPercents()
    {
        var v = new float[101];
        for (int i = 0; i < v.Length; i++) v[i] = i / 100f;
        return v;
    }

    static float[] BuildBrightnesses()
    {
        var v = new float[21];
        for (int i = 0; i < v.Length; i++) v[i] = (50 + i * 5) / 100f;   // 50~150%, 1 = 지금 밝기
        return v;
    }

    static float[] Of(Setting s)
    {
        switch (s)
        {
            case Setting.Sfx: return Percents;
            case Setting.CellSize: return CellSizes;
            case Setting.Levels: return LevelSteps;
            case Setting.Dither: return Dithers;
            case Setting.Language: return Languages;
            case Setting.Brightness: return Brightnesses;
            case Setting.TextSize: return TextSizes;
            default: return Mixes;
        }
    }

    public static int Count(Setting s) => Of(s).Length;
    public static float Value(Setting s, int index) => Of(s)[Math.Max(0, Math.Min(Count(s) - 1, index))];

    /// <summary>value에 가장 가까운 선택지(디더링 30 → 32).</summary>
    public static int Nearest(Setting s, float value)
    {
        var options = Of(s);
        int best = 0;
        for (int i = 1; i < options.Length; i++)
            if (Math.Abs(options[i] - value) < Math.Abs(options[best] - value)) best = i;
        return best;
    }

    /// <summary>첫 실행 언어: 지원하는 시스템·브라우저 언어면 그 언어, 아니면 영어(번체 중국어 포함).</summary>
    public static int DefaultLanguage(UnityEngine.SystemLanguage system)
    {
        switch (system)
        {
            case UnityEngine.SystemLanguage.Korean: return 0;
            case UnityEngine.SystemLanguage.Japanese: return 1;
            case UnityEngine.SystemLanguage.Chinese:
            case UnityEngine.SystemLanguage.ChineseSimplified: return 2;
            default: return 3;
        }
    }

    /// <summary>글자 크기 배율을 원래 크기에 곱한 값(정수).</summary>
    public static int ScaledSize(int size, float scale) => Math.Max(1, (int)Math.Round(size * scale));

    /// <summary>Label이 글자가 아니라 번역 표의 key인 항목.</summary>
    public static bool LabelIsKey(Setting s) => s == Setting.Dither || s == Setting.TextSize;

    /// <summary>값 글자. 디더링·텍스트 크기는 번역 표의 key(setting.dither.순서), 언어는 그 언어로 쓴 이름.</summary>
    public static string Label(Setting s, int index)
    {
        switch (s)
        {
            case Setting.Sfx: return index + "%";
            case Setting.Brightness: return Math.Round(Value(s, index) * 100f) + "%";
            case Setting.Dither: return "setting.dither." + index;
            case Setting.TextSize: return "setting.textSize." + index;
            case Setting.Language: return LanguageNames[index];
            default: return Value(s, index).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
