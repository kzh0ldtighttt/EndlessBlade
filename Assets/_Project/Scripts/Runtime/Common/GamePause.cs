using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Esc나 오른쪽 위 일시 정지 버튼(씬에서 비우면 Esc만)으로 게임을 멈추고, 그 뒤의 새 키·클릭·터치로 다시 움직이게 한다.
/// resumeButton이 있으면(재련 씬의 환경설정) Esc나 그 버튼으로만 재개해, 설정을 만지는 동안 정지가 풀리지 않는다.
/// cursorOnlyWhenPaused면 하드웨어 커서를 일시 정지 화면이 열린 동안에만 보인다(씬 시작·재개·씬 종료 때 숨김, 입력 위치는 그대로 받음).
/// 씬마다 하나(PauseOverlay 프리팹)이며 씬과 함께 사라진다. 멈춘 채 사라지면 시간·소리를 되돌린다.
/// 다른 입력 스크립트보다 먼저 돌아 BlocksInput을 세우므로, 멈추거나 재개한 누름이 게임 조작으로 이어지지 않는다.</summary>
[DefaultExecutionOrder(-1000)]
public class GamePause : MonoBehaviour
{
    [Tooltip("누르면 일시 정지하는 버튼 영역(Overlay Canvas)")]
    [SerializeField] RectTransform pauseButton;
    [SerializeField] PauseScreen screen;
    [Tooltip("계속하기 버튼. 있으면 Esc나 이 버튼으로만 재개, 비우면 아무 누름으로 재개")]
    [SerializeField] Button resumeButton;
    [Tooltip("하드웨어 커서를 일시 정지 화면이 열린 동안에만 표시(재련 씬). 끄면 커서는 항상 보임")]
    [SerializeField] bool cursorOnlyWhenPaused;

    static GamePause _active;
    bool _paused, _waitRelease;
    float _timeScale = 1f;

    /// <summary>멈춰 있거나, 재개한 누름을 아직 떼지 않은 동안 true. 게임 입력은 이때 무시한다.</summary>
    public static bool BlocksInput => AssistantJwgSwitch.BlocksInput || (_active != null && (_active._paused || _active._waitRelease));
    public static bool IsPaused => _active != null && _active._paused;

    /// <summary>Esc를 직접 받지 못하는 곳(브라우저의 커서 잠금 해제)에서 일시 정지를 요청한다.</summary>
    public static void Request() { if (_active != null && !AssistantJwgSwitch.BlocksInput && !SceneTransition.Active) _active.Pause(); }

    void Awake()
    {
        if (_active != null && _active != this) { Destroy(gameObject); return; }
        _active = this;
        Cursor.visible = !cursorOnlyWhenPaused;
        if (resumeButton) resumeButton.onClick.AddListener(Resume);
    }

    void OnDestroy()
    {
        if (_active != this) return;
        if (_paused) { Time.timeScale = _timeScale; AudioListener.pause = false; }
        if (cursorOnlyWhenPaused) Cursor.visible = false;   // 씬이 바뀌면 다시 숨김(다음 씬의 GamePause가 자기 설정으로 정함)
        _active = null;
    }

    void Update()
    {
        if (AssistantJwgSwitch.BlocksInput) return;
        if (_paused) { if (resumeButton ? EscPressed() : NewPress()) Resume(); return; }   // 멈춘 프레임의 누름은 여기 오지 않으므로 바로 풀리지 않는다
        if (_waitRelease)
        {
            _waitRelease = PointerActive();   // 뗀 프레임까지 막아야 게임이 '뗌'을 탭으로 읽지 않는다
            if (!_waitRelease) screen.Hide();
            return;
        }
        if (SceneTransition.Active) return;   // 전환이 끝날 때까지 정지에 들어가지 않는다
        if (EscPressed() || PressedOnButton()) Pause();
    }

    static bool EscPressed() => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

    public void Pause()
    {
        if (_paused || AssistantJwgSwitch.BlocksInput) return;
        _paused = true;
        _timeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        if (cursorOnlyWhenPaused) Cursor.visible = true;
        screen.Show();
    }

    void Resume()
    {
        if (!_paused) return;
        PlayerPrefs.Save();   // 바꾼 환경설정(WebGL은 직접 저장해야 남음)
        _paused = false;
        _waitRelease = true;
        Time.timeScale = _timeScale;
        AudioListener.pause = false;
        if (cursorOnlyWhenPaused) Cursor.visible = false;
        screen.Clear();
    }

    bool PressedOnButton()
    {
        var touches = Touchscreen.current;
        if (touches != null)
            foreach (var t in touches.touches)
                if (t.press.wasPressedThisFrame && OnButton(t.position.ReadValue())) return true;
        var mouse = Mouse.current;
        return mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame && OnButton(mouse.position.ReadValue());
    }

    bool OnButton(Vector2 screenPos) =>
        pauseButton && pauseButton.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(pauseButton, screenPos, null);

    static bool NewPress()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;
        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)) return true;
        var touches = Touchscreen.current;
        if (touches != null)
            foreach (var t in touches.touches)
                if (t.press.wasPressedThisFrame) return true;
        return false;
    }

    static bool PointerActive()
    {
        var mouse = Mouse.current;
        if (mouse != null && (Held(mouse.leftButton) || Held(mouse.rightButton) || Held(mouse.middleButton))) return true;
        var touches = Touchscreen.current;
        if (touches != null)
            foreach (var t in touches.touches)
                if (Held(t.press)) return true;
        return false;
    }

    static bool Held(UnityEngine.InputSystem.Controls.ButtonControl b) => b.isPressed || b.wasReleasedThisFrame;
}
