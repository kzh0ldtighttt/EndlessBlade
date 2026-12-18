using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>재사용 검증 도구: 재련 씬 플레이 중 실제 PC 입력(가상 키보드·마우스)으로 조작하고, 프레임마다 손·광석 상태를 기록한다.
/// 사용(execute_code): ForgeFlowProbe.BeginInput() → Aim(점)·Press(Key.E)·Click(화면 점) → Track("GloveL","GloveR") → … → Dump() → EndInput().
/// EndInput은 가상 장치를 지우고 실제 장치·입력 설정을 되돌린다(남기면 사용자가 플레이할 때 키가 안 먹힘).
/// 기록 좌표는 플레이어 몸(발 위치·좌우 회전) 기준(m, x 오른쪽, y 위, z 앞)이고 각도는 몸 기준 오일러(도)다.</summary>
public static class ForgeFlowProbe
{
    static Keyboard _keyboard;
    static Mouse _mouse;
    static InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    static InputSettings.BackgroundBehavior _background;
    static Transform[] _tracked;
    static readonly StringBuilder Log = new StringBuilder();
    static int _frame, _every;

    public static void BeginInput()
    {
        if (_keyboard != null) return;
        var s = InputSystem.settings;
        _editorBehavior = s.editorInputBehaviorInPlayMode;
        _background = s.backgroundBehavior;
        s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        foreach (var d in InputSystem.devices) if (d is Keyboard || d is Mouse) InputSystem.DisableDevice(d);
        _keyboard = InputSystem.AddDevice<Keyboard>("ProbeKeyboard");
        _mouse = InputSystem.AddDevice<Mouse>("ProbeMouse");
    }

    public static void EndInput()
    {
        if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
        if (_mouse != null) InputSystem.RemoveDevice(_mouse);
        _keyboard = null; _mouse = null;
        foreach (var d in InputSystem.devices) if (!d.enabled) InputSystem.EnableDevice(d);
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
        InputSystem.settings.backgroundBehavior = _background;
    }

    /// <summary>키를 누르고 다음 에디터 갱신에서 뗀다(wasPressedThisFrame 한 번).</summary>
    public static void Press(Key key)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
        Next(() => InputSystem.QueueStateEvent(_keyboard, new KeyboardState()));
    }

    /// <summary>화면 점(픽셀, 왼쪽 아래 원점)을 좌클릭한다.</summary>
    public static void Click(Vector2 screen)
    {
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen, buttons = 1 });
        Next(() => InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen }));
    }

    /// <summary>시선을 world 점으로 돌린다(마우스 시점 조작 대신).</summary>
    public static void Aim(Vector3 world)
    {
        var rig = Object.FindAnyObjectByType<PlayerRig>();
        rig.Face(rig.GazeAt(world));
    }

    /// <summary>이름으로 찾은 Transform들을 every 프레임마다 기록한다(광석 길이·집게 상태 포함).</summary>
    public static void Track(int every, params string[] names)
    {
        Stop();
        _tracked = new Transform[names.Length];
        for (int i = 0; i < names.Length; i++) _tracked[i] = GameObject.Find(names[i]).transform;
        _every = Mathf.Max(1, every);
        _frame = 0;
        Log.Length = 0;
        EditorApplication.update += Tick;
    }

    public static void Stop() => EditorApplication.update -= Tick;

    /// <summary>지금까지의 기록을 돌려주고 비운다.</summary>
    public static string Dump()
    {
        var s = Log.ToString();
        Log.Length = 0;
        return s;
    }

    /// <summary>기록에 한 줄을 끼워 넣는다(동작 시작 등 표시용).</summary>
    public static void Mark(string text) => Log.Append("# ").Append(Time.frameCount).Append(' ').AppendLine(text);

    public static string Line()
    {
        var player = Object.FindAnyObjectByType<PlayerRig>().transform;
        var body = Quaternion.Euler(0f, player.eulerAngles.y, 0f);
        var sb = new StringBuilder();
        sb.Append(Time.frameCount).Append(" t=").Append(Time.time.ToString("F3"));
        foreach (var t in _tracked)
        {
            var p = Quaternion.Inverse(body) * (t.position - player.position);
            var e = (Quaternion.Inverse(body) * t.rotation).eulerAngles;
            sb.Append(' ').Append(t.name).Append(" p=").Append(p.ToString("F3")).Append(" e=").Append(e.ToString("F0"));
        }
        var ore = Object.FindAnyObjectByType<OreView>();
        if (ore) sb.Append(" oreL=").Append(ore.Length.ToString("F4"));
        return sb.ToString();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { Stop(); return; }
        if (_frame++ % _every == 0) Log.AppendLine(Line());
    }

    static void Next(System.Action action)
    {
        int start = Time.frameCount;
        EditorApplication.CallbackFunction wait = null;
        wait = () =>
        {
            if (EditorApplication.isPlaying && Time.frameCount <= start + 1) return;
            EditorApplication.update -= wait;
            if (EditorApplication.isPlaying) action();
        };
        EditorApplication.update += wait;
    }
}
