using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>테스트 모드에서 조수 외형을 전환하는 키보드 전용 창.</summary>
public sealed class AssistantJwgSwitch : MonoBehaviour
{
    const int MaxLength = 10;
    const float FadeSeconds = 1.25f;
    static string Prompt => Loc.Get("code.enter");

    [SerializeField] AssistantWalker walker;
    [SerializeField] Font font;
    // 정면, 후면, 좌, 우 각 두 컷과 정면·후면 대기 한 컷씩.
    [SerializeField] Texture2D[] frames, masks;

    readonly StringBuilder _code = new StringBuilder(MaxLength);
    Keyboard _keyboard;
    CanvasGroup _overlay;
    Image _shade;
    Text _message;
    bool _entering, _changing, _released;

    public static bool BlocksInput { get; private set; }

    public bool Open()
    {
        if (BlocksInput || SceneTransition.Active || !walker || !font) return false;
        _keyboard = Keyboard.current;
        if (_keyboard == null) return false;
        if (!_overlay) CreateOverlay();
        _code.Clear();
        _message.font = Loc.Font(font);
        _message.text = Prompt;
        _shade.color = new Color(0f, 0f, 0f, 0.68f);
        _overlay.alpha = 1f;
        _overlay.blocksRaycasts = true;
        BlocksInput = _entering = true;
        _keyboard.onTextInput += AddCharacter;
        return true;
    }

    void Update()
    {
        if (_released)
        {
            _released = Keyboard.current != null && Keyboard.current.anyKey.isPressed;
            BlocksInput = _released;
        }
        if (!_entering) return;
        if (_keyboard == null || !_keyboard.added || _keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        if (_keyboard.backspaceKey.wasPressedThisFrame && _code.Length > 0)
        {
            _code.Length--;
            ShowMask();
        }
        if (!_keyboard.enterKey.wasPressedThisFrame && !_keyboard.numpadEnterKey.wasPressedThisFrame) return;
        if (_code.ToString() != "JWG")
        {
            _code.Clear();
            _message.text = Prompt + "\n\n" + Loc.Get("code.invalid");
            return;
        }
        StopTyping();
        _changing = true;
        StartCoroutine(Change());
    }

    void AddCharacter(char character)
    {
        if (char.IsControl(character) || char.IsSurrogate(character) || _code.Length >= MaxLength) return;
        _code.Append(character);
        ShowMask();
    }

    void ShowMask() => _message.text = Prompt + "\n\n" + new string('*', _code.Length);

    IEnumerator Change()
    {
        _message.text = Loc.Get("code.wait");
        float startAlpha = _shade.color.a;
        for (float elapsed = 0f; elapsed < FadeSeconds; elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            _shade.color = new Color(0f, 0f, 0f, Mathf.Lerp(startAlpha, 1f, elapsed / FadeSeconds));
            yield return null;
        }
        _shade.color = Color.black;
        var pinch = walker.GetComponent<AssistantPinch>();
        while (pinch && pinch.Running) yield return null;
        bool changed = walker.UseJwg(frames, masks);
        if (!changed) Debug.LogError("JWG sprite frames or masks are missing.", this);
        yield return new WaitForSecondsRealtime(0.45f);
        for (float elapsed = 0f; elapsed < FadeSeconds; elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            _overlay.alpha = 1f - elapsed / FadeSeconds;
            yield return null;
        }
        _changing = false;
        Close();
    }

    void Close()
    {
        StopTyping();
        if (_overlay)
        {
            _overlay.alpha = 0f;
            _overlay.blocksRaycasts = false;
        }
        _released = true;
    }

    void StopTyping()
    {
        if (_keyboard != null) _keyboard.onTextInput -= AddCharacter;
        _keyboard = null;
        _entering = false;
        _code.Clear();
    }

    void OnDisable()
    {
        bool owned = _entering || _changing || _released;
        if (_changing) StopAllCoroutines();
        Close();
        _released = _changing = false;
        if (owned) BlocksInput = false;
    }

    void CreateOverlay()
    {
        var root = new GameObject("JWG Code Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        _overlay = root.GetComponent<CanvasGroup>();
        var shade = new GameObject("Shade", typeof(RectTransform), typeof(Image));
        shade.transform.SetParent(root.transform, false);
        Stretch((RectTransform)shade.transform);
        _shade = shade.GetComponent<Image>();
        var label = new GameObject("Message", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(root.transform, false);
        Stretch((RectTransform)label.transform);
        _message = label.GetComponent<Text>();
        _message.font = font;
        _message.fontSize = 30;
        _message.alignment = TextAnchor.MiddleCenter;
        _message.color = Color.white;
        _message.raycastTarget = false;
        label.AddComponent<ScaledText>();   // 글자 크기를 정한 뒤에 붙임(붙는 순간의 크기가 원래 크기)
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
