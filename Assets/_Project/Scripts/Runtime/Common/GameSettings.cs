using System;
using UnityEngine;

/// <summary>환경설정의 지금 값(모든 씬 공용, PlayerPrefs에 저장). 화면 값은 TitlePalettePass가 그리는 TitleRetroSettings의 런타임 복사본에 바로 넣어
/// 일시 정지 중에도 다음 프레임부터 보이고, 원본 머티리얼 에셋은 바뀌지 않는다. 저장한 값이 없으면 머티리얼 값에서 가장 가까운 선택지로 시작한다.</summary>
public static class GameSettings
{
    static readonly string[] Properties = { null, "_CellSize", "_Levels", "_Dither", "_Mix", null, "_Brightness", null };   // Setting 순서
    static readonly int[] _index = new int[Properties.Length];
    static Material _retro;

    /// <summary>효과음 배율(0~1). 효과음마다 한 번만 곱한다(SfxVolume 또는 GrindSound).</summary>
    public static float Sfx { get { Load(); return SettingOptions.Value(Setting.Sfx, _index[(int)Setting.Sfx]); } }
    public static event Action SfxChanged;
    public static event Action LanguageChanged;

    /// <summary>글자 크기 배율(보통 = 1). ScaledText가 원래 크기에 곱한다.</summary>
    public static float TextScale { get { Load(); return SettingOptions.Value(Setting.TextSize, _index[(int)Setting.TextSize]); } }
    public static event Action TextSizeChanged;

    public static Material RetroMaterial { get { Load(); return _retro; } }

    public static int Index(Setting s) { Load(); return _index[(int)s]; }

    public static void Set(Setting s, int index)
    {
        Load();
        if (_index[(int)s] == index) return;
        _index[(int)s] = index;
        PlayerPrefs.SetFloat(Key(s), SettingOptions.Value(s, index));
        Apply(s);
        if (s == Setting.Sfx) SfxChanged?.Invoke();
        if (s == Setting.TextSize) TextSizeChanged?.Invoke();
        if (s != Setting.Language) return;
        PlayerPrefs.Save();   // 일시 정지를 풀지 않고 꺼도 남게
        LanguageChanged?.Invoke();
    }

    static string Key(Setting s) => "Setting." + s;

    static void Load()
    {
        if (_retro) return;
        _retro = new Material(Resources.Load<Material>("TitleRetroSettings"));
        for (int i = 0; i < _index.Length; i++)
        {
            var s = (Setting)i;
            _index[i] = SettingOptions.Nearest(s, PlayerPrefs.GetFloat(Key(s), Default(s)));
            Apply(s);
        }
    }

    static float Default(Setting s) =>
        s == Setting.Sfx || s == Setting.TextSize ? 1f : s == Setting.Language ? SettingOptions.DefaultLanguage(Application.systemLanguage) : _retro.GetFloat(Properties[(int)s]);

    static void Apply(Setting s)
    {
        if (Properties[(int)s] != null) _retro.SetFloat(Properties[(int)s], SettingOptions.Value(s, _index[(int)s]));
    }
}
