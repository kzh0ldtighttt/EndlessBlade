using UnityEngine;
using UnityEngine.UI;

/// <summary>Text 하나를 지금 언어에 맞춘다: 글꼴은 항상, key가 있으면 글자도. key를 비우면 글자는 다른 스크립트가 넣는다(안내, 설정 값).</summary>
[RequireComponent(typeof(Text))]
public class LocalizedText : MonoBehaviour
{
    [Tooltip("번역 표의 key(Resources/Localization/texts). 비우면 글꼴만 바꿈")]
    [SerializeField] string key;

    Text _text;
    Font _own;

    void Awake()
    {
        _text = GetComponent<Text>();
        _own = _text.font;
    }

    void OnEnable()
    {
        GameSettings.LanguageChanged += Apply;
        Apply();
    }

    void OnDisable() => GameSettings.LanguageChanged -= Apply;

    void Apply()
    {
        _text.font = Loc.Font(_own);
        if (key.Length > 0) _text.text = Loc.Get(key);
    }
}
