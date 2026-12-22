using System;

/// <summary>환경설정 항목. 저장 키로도 쓰이므로 이름을 바꾸지 말 것.</summary>
public enum Setting { Sfx, CellSize, Levels, Dither, Mix }

/// <summary>환경설정 항목마다 고를 수 있는 값과 화면에 보일 글자(씬과 무관한 순수 로직). 슬라이더는 값 대신 순서(index)를 움직인다.</summary>
public static class SettingOptions
{
    static readonly float[] CellSizes = { 1f, 2f, 3f, 4f, 5f, 6f };
    static readonly float[] LevelSteps = { 8f, 16f, 32f, 64f };
    static readonly float[] Dithers = { 0f, 16f, 32f };
    static readonly string[] DitherNames = { "끄기", "중간", "최대" };
    static readonly float[] Mixes = { 0f, 0.5f, 1f };
    static readonly float[] Percents = BuildPercents();

    static float[] BuildPercents()
    {
        var v = new float[101];
        for (int i = 0; i < v.Length; i++) v[i] = i / 100f;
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

    public static string Label(Setting s, int index) =>
        s == Setting.Sfx ? index + "%" : s == Setting.Dither ? DitherNames[index] : Value(s, index).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
}
