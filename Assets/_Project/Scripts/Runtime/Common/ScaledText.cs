using UnityEngine;
using UnityEngine.UI;

/// <summary>Text 하나를 환경설정의 글자 크기에 맞춘다. 원래 크기는 처음 켜질 때 한 번만 기억하고 늘 거기에 배율을 곱하므로, 화면을 다시 열거나 씬을 옮겨도 배율이 쌓이지 않는다.
/// 칸이 고정된 글자는 크게 할 때 칸에 들어가는 만큼만 커지고 원래 크기보다 작아지지 않는다(원래 자동 축소이던 글자는 그 최소 크기까지).</summary>
[RequireComponent(typeof(Text))]
public class ScaledText : MonoBehaviour
{
    [Tooltip("칸이 글자를 따라 커짐(LayoutGroup 안, 가로 Overflow). 끄면 크게 할 때 칸 안에서 멈춤")]
    [SerializeField] bool grows;

    Text _text;
    int _size, _min, _max;
    bool _fit;
    VerticalWrapMode _overflow;

    void Awake()
    {
        _text = GetComponent<Text>();
        _size = _text.fontSize;
        _fit = _text.resizeTextForBestFit;
        _min = _fit ? _text.resizeTextMinSize : _size;
        _max = _fit ? _text.resizeTextMaxSize : _size;
        _overflow = _text.verticalOverflow;
    }

    void OnEnable()
    {
        GameSettings.TextSizeChanged += Apply;
        Apply();
    }

    void OnDisable() => GameSettings.TextSizeChanged -= Apply;

    void Apply()
    {
        float scale = GameSettings.TextScale;
        _text.fontSize = SettingOptions.ScaledSize(_size, scale);
        if (grows) return;
        int max = SettingOptions.ScaledSize(_max, scale);
        _text.resizeTextMaxSize = max;
        _text.resizeTextMinSize = Mathf.Min(_min, max);
        _text.resizeTextForBestFit = _fit || scale > 1f;
        _text.verticalOverflow = scale > 1f ? VerticalWrapMode.Truncate : _overflow;   // Overflow면 Best Fit이 높이를 보지 않음
    }
}
