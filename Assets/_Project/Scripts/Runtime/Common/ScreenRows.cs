using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>환경설정 화면의 해상도·화면 모드 두 줄을 ScreenSettings에 잇는다. 고른 값이 아니라 실제로 적용된 화면을 보여 주므로, 밖에서 바뀌어도(Alt+Enter) 따라간다.
/// 고를 수 없는 환경(WebGL)에서는 두 줄을 숨긴다.</summary>
public class ScreenRows : MonoBehaviour
{
    [SerializeField] GameObject resolutionRow, modeRow;
    [Tooltip("해상도 목록의 순서. 끄는 동안은 글자만 바뀌고 놓을 때 적용(창 크기가 바뀌면 손잡이가 마우스에서 벗어나므로)")]
    [SerializeField] Slider resolution;
    [SerializeField] Text resolutionValue;
    [Tooltip("화면 모드 버튼(ScreenMode 순서)")]
    [SerializeField] Toggle[] modes;

    List<Vector2Int> _sizes;
    int _picked = -1;   // 아직 적용하지 않은 해상도 순서
    Vector2Int _shownSize;
    ScreenMode _shownMode;

    void Awake()
    {
        if (!ScreenSettings.Available)
        {
            resolutionRow.SetActive(false);
            modeRow.SetActive(false);
            enabled = false;
            return;
        }
        resolution.wholeNumbers = true;
        resolution.minValue = 0f;
        resolution.onValueChanged.AddListener(v =>
        {
            _picked = Mathf.RoundToInt(v);
            resolutionValue.text = ScreenRules.Label(_sizes[_picked]);
        });
        for (int i = 0; i < modes.Length; i++)
        {
            var mode = (ScreenMode)i;
            modes[i].onValueChanged.AddListener(on =>
            {
                if (!on) return;
                ScreenSettings.SetMode(mode);
                _shownSize = Vector2Int.zero;   // 적용되지 않았으면 다음 프레임에 실제 모드로 되돌림
            });
        }
    }

    void OnEnable() => Show();

    void OnDisable() => _picked = -1;

    void Update()
    {
        if (_picked >= 0)
        {
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return;
            ScreenSettings.SetSize(_sizes[_picked]);
            _picked = -1;
            _shownSize = Vector2Int.zero;
            return;
        }
        if (_shownSize != ScreenSettings.Size || _shownMode != ScreenSettings.Mode) Show();
    }

    void Show()
    {
        _sizes = ScreenSettings.Sizes();   // 창을 다른 모니터로 옮겼을 수 있어 다시 읽음
        _shownSize = ScreenSettings.Size;
        _shownMode = ScreenSettings.Mode;
        resolution.interactable = _shownMode != ScreenMode.Borderless && _sizes.Count > 1;   // 테두리 없는 창은 데스크톱 크기로 고정
        resolution.SetValueWithoutNotify(0f);
        resolution.maxValue = Mathf.Max(0, _sizes.Count - 1);
        resolution.SetValueWithoutNotify(ScreenRules.Nearest(_sizes, _shownSize));
        resolutionValue.text = ScreenRules.Label(_shownSize);
        for (int i = 0; i < modes.Length; i++) modes[i].SetIsOnWithoutNotify(i == (int)_shownMode);
    }
}
