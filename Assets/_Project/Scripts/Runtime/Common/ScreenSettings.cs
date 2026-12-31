using System.Collections.Generic;
using UnityEngine;

/// <summary>해상도와 화면 모드를 실제 창에 적용하고 저장한다(GameSettings와 같은 PlayerPrefs, 저장 시점도 같음). 창모드와 전체화면은 마지막 해상도를 따로 기억한다.
/// 저장한 값이 없으면 지금 화면을 그대로 둔다. 바꾼 결과는 이번 프레임이 끝난 뒤에 Mode·Size에 나타난다.</summary>
public static class ScreenSettings
{
    const string ModeKey = "Setting.ScreenMode";

    static readonly FullScreenMode[] Modes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed, FullScreenMode.FullScreenWindow };   // ScreenMode 순서
    static Vector2Int _desktop;

    /// <summary>브라우저에서는 페이지가 캔버스 크기와 전체화면을 정하므로 고를 수 없다.</summary>
    public static bool Available => Application.platform != RuntimePlatform.WebGLPlayer;

    public static Vector2Int Size => new Vector2Int(Screen.width, Screen.height);

    public static ScreenMode Mode
    {
        get
        {
            var mode = Screen.fullScreenMode;
            return mode == FullScreenMode.ExclusiveFullScreen ? ScreenMode.Full : mode == FullScreenMode.Windowed ? ScreenMode.Window : ScreenMode.Borderless;
        }
    }

    /// <summary>지금 모니터가 지원하는 해상도(중복 없음, 작은 것부터). 부를 때마다 새로 읽는다.</summary>
    public static List<Vector2Int> Sizes()
    {
        var all = new List<Vector2Int>();
        foreach (var r in Screen.resolutions) all.Add(new Vector2Int(r.width, r.height));
        return ScreenRules.Unique(all);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Restore()
    {
        if (Available && PlayerPrefs.HasKey(ModeKey)) Apply((ScreenMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey), 0, Modes.Length - 1));
    }

    public static void SetMode(ScreenMode mode)
    {
        if (mode == Mode) return;
        if (Mode != ScreenMode.Borderless) Remember(Mode, Size);   // 저장한 적 없이 쓰던 창 크기도 돌아올 때 복원
        PlayerPrefs.SetInt(ModeKey, (int)mode);
        Apply(mode);
    }

    /// <summary>지금 모드의 해상도를 바꾼다. 데스크톱 크기로 고정된 테두리 없는 창에서는 하지 않는다.</summary>
    public static void SetSize(Vector2Int size)
    {
        var mode = Mode;
        if (mode == ScreenMode.Borderless || size == Size) return;
        PlayerPrefs.SetInt(ModeKey, (int)mode);
        Remember(mode, size);
        Apply(mode);
    }

    static void Apply(ScreenMode mode)
    {
        var size = ScreenRules.Pick(mode, Remembered(mode), Sizes(), Desktop());
        if (mode != ScreenMode.Borderless) Remember(mode, size);   // 지원하지 않는 값이었으면 고친 값으로
        if (mode != Mode || size != Size) Screen.SetResolution(size.x, size.y, Modes[(int)mode]);
    }

    /// <summary>창이 있는 모니터의 데스크톱 크기. 전체화면 중에는 모니터가 게임 해상도로 바뀌어 있을 수 있어 그 전에 읽은 값을 쓴다.</summary>
    static Vector2Int Desktop()
    {
        if (Mode != ScreenMode.Full || _desktop.x == 0)
        {
            var display = Screen.mainWindowDisplayInfo;
            _desktop = new Vector2Int(display.width, display.height);
            var sizes = Sizes();
            if (Mode == ScreenMode.Full && sizes.Count > 0) _desktop = sizes[sizes.Count - 1];   // 전체화면으로 시작: 가장 큰 지원 해상도
        }
        return _desktop;
    }

    static string Key(ScreenMode mode, string side) => "Setting." + mode + side;   // Setting.WindowWidth 등

    static void Remember(ScreenMode mode, Vector2Int size)
    {
        PlayerPrefs.SetInt(Key(mode, "Width"), size.x);
        PlayerPrefs.SetInt(Key(mode, "Height"), size.y);
    }

    static Vector2Int? Remembered(ScreenMode mode)
    {
        int w = PlayerPrefs.GetInt(Key(mode, "Width")), h = PlayerPrefs.GetInt(Key(mode, "Height"));
        return w > 0 && h > 0 ? new Vector2Int(w, h) : (Vector2Int?)null;
    }
}
