using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>재사용 검증 도구: 재련 씬 플레이 중 실제 PC 입력(가상 키보드·마우스)으로 조작하고, 프레임마다 손·광석 상태를 기록한다.
/// 사용(execute_code): ForgeFlowProbe.BeginInput() → Aim(점)·Press(Key.E)·Click(화면 점)·Hold(키, 누름)·Pointer(점, 버튼, 이동) → Track("GloveL","GloveR") → … → Dump() → EndInput().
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
    static int _frame, _every, _strikes, _bonusEvery, _clickFrame = -1, _hitsBefore, _stopAt = int.MaxValue, _shakeFrames;
    static Vector2 _shakeAt;
    static float _shakePixels;
    static int _shakeButtons;
    static float _lengthBefore;
    static bool _holdHeat, _boundaryBonus, _lastBonus;
    static readonly System.Collections.Generic.HashSet<Key> Held = new System.Collections.Generic.HashSet<Key>();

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
        Held.Clear();
        for (int i = InputSystem.devices.Count - 1; i >= 0; i--)   // 이름으로 찾음: 도메인 리로드로 참조를 잃은 가상 장치도 지움
            if (InputSystem.devices[i].name.StartsWith("Probe")) InputSystem.RemoveDevice(InputSystem.devices[i]);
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

    /// <summary>키를 누른 채로 두거나(down) 뗀다. 여러 키를 함께 누를 수 있다.</summary>
    public static void Hold(Key key, bool down)
    {
        if (down) Held.Add(key); else Held.Remove(key);
        var state = new KeyboardState();
        foreach (var k in Held) state.Set(k, true);
        InputSystem.QueueStateEvent(_keyboard, state);
    }

    /// <summary>마우스 상태를 그대로 넣는다(buttons: 1 = 왼쪽, 2 = 오른쪽, delta = 이번 프레임 이동 픽셀).</summary>
    public static void Pointer(Vector2 screen, int buttons, Vector2 delta) =>
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen, delta = delta, buttons = (ushort)buttons });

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
        var ore = Object.FindAnyObjectByType<OreSet>().Current;
        if (ore) sb.Append(" oreL=").Append(ore.Length.ToString("F4"));
        return sb.ToString();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { Stop(); return; }
        if (_frame++ % _every == 0) Log.AppendLine(Line());
    }

    /// <summary>모루 작업 모드에서 칠 수 있을 때마다 한 번 클릭해 형태가 완성될 때까지 친다. bonusEvery번째 타격은 표시를 눌러 보너스(0 = 없음),
    /// 나머지는 소재 밖을 눌러 일반 타격. holdHeat면 열을 1로 유지(식는 대기 생략). 타격마다 타수·길이 변화를 기록에 남긴다(Dump).</summary>
    /// <param name="stopAt">타수가 이 값 이상이 되면 멈춤(이어 치려면 다시 부름, 타격 번호는 이어짐)</param>
    public static void StrikeAll(int bonusEvery, bool holdHeat, bool boundaryBonus = false, int stopAt = int.MaxValue, bool restart = true)
    {
        if (restart) _strikes = 0;
        _bonusEvery = bonusEvery; _holdHeat = holdHeat; _boundaryBonus = boundaryBonus; _clickFrame = -1; _stopAt = stopAt;
        EditorApplication.update -= StrikeTick;
        EditorApplication.update += StrikeTick;
    }

    static object Session(out System.Type type)
    {
        var session = typeof(ForgingController).GetProperty("_session", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Object.FindAnyObjectByType<ForgingController>());
        type = session.GetType();
        return session;
    }

    static void StrikeTick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= StrikeTick; return; }
        var session = Session(out var type);
        int hits = (int)type.GetProperty("Hits").GetValue(session);
        if (_holdHeat && (ForgeStep)type.GetProperty("Step").GetValue(session) == ForgeStep.Strike) type.GetProperty("Heat").SetValue(session, 1f);
        var work = Object.FindAnyObjectByType<WorkMode>();
        var ore = Object.FindAnyObjectByType<OreSet>().Current;
        if (_clickFrame >= 0 && Time.frameCount < _clickFrame + 3) return;   // 클릭이 처리돼 동작이 시작될 때까지
        if (work.Busy || ore.IsMorphing) return;
        if (_clickFrame >= 0)
        {
            _clickFrame = -1;
            if (hits != _hitsBefore)
                Log.Append("strike ").Append(++_strikes).Append(_lastBonus ? " bonus" : " normal").Append(" form=").Append(((float)type.GetProperty("Form").GetValue(session)).ToString("F3"))
                   .Append(" hits ").Append(_hitsBefore).Append("->").Append(hits).Append(" L ").Append(_lengthBefore.ToString("F4")).Append("->").Append(ore.Length.ToString("F4"))
                   .Append(" dL=").Append(((ore.Length - _lengthBefore) * 1000f).ToString("F1")).Append("mm W=").Append(ore.Width.ToString("F3")).Append(" finished=").Append(ore.IsFinished).AppendLine();   // 타수가 그대로면 빠진 클릭 → 아래에서 다시 누름
        }
        var forging = Object.FindAnyObjectByType<ForgingController>();
        if (hits >= _stopAt && forging.Step == ForgeStep.Strike)
        {
            Log.Append("paused hits=").Append(hits).AppendLine();
            EditorApplication.update -= StrikeTick;
            return;
        }
        if (forging.Step != ForgeStep.Strike)
        {
            Log.Append("done step=").Append(forging.Step).Append(" hits=").Append(hits).Append('/').Append(type.GetProperty("TargetHits").GetValue(session)).AppendLine();
            EditorApplication.update -= StrikeTick;
            return;
        }
        var guide = Object.FindAnyObjectByType<StrikeGuide>();
        var marker = (Transform)typeof(StrikeGuide).GetField("marker", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(guide);
        bool bonus = (_bonusEvery > 0 && (_strikes + 1) % _bonusEvery == 0) || (_boundaryBonus && hits == (int)type.GetProperty("LengthHits").GetValue(session) - 1);   // boundaryBonus: 길이 가공 남은 1타에 보너스(경계 넘김)
        _lastBonus = bonus;
        if (bonus && !marker.gameObject.activeSelf) return;   // 표시가 뜰 때까지
        _hitsBefore = hits;
        _lengthBefore = ore.Length;
        _clickFrame = Time.frameCount;
        Click(bonus ? (Vector2)Camera.main.WorldToScreenPoint(marker.position) : new Vector2(8f, 8f));
    }

    /// <summary>buttons(2 = 오른쪽)를 누른 채 at에서 frames 프레임 동안 위아래로 pixels씩 번갈아 흔든다(크랭크). 끝나면 버튼을 뗀다.</summary>
    public static void Shake(Vector2 at, float pixels, int frames, int buttons = 2)
    {
        _shakeAt = at; _shakePixels = pixels; _shakeFrames = frames; _shakeButtons = buttons;
        Pointer(at, buttons, Vector2.zero);
        EditorApplication.update -= ShakeTick;
        EditorApplication.update += ShakeTick;
    }

    static void ShakeTick()
    {
        if (!EditorApplication.isPlaying || _shakeFrames-- <= 0)
        {
            EditorApplication.update -= ShakeTick;
            if (EditorApplication.isPlaying) Pointer(_shakeAt, 0, Vector2.zero);
            return;
        }
        float dy = (_shakeFrames % 2 == 0 ? 1f : -1f) * _shakePixels;
        Pointer(_shakeAt + new Vector2(0f, dy * 0.5f), _shakeButtons, new Vector2(0f, dy));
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
