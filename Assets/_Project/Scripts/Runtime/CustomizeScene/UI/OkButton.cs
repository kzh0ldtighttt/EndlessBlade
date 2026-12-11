using UnityEngine;
using UnityEngine.UI;

/// <summary>필수 파츠가 모두 붙으면 눌러 다음 단계로 넘어가는 Ok 버튼. 그 전에는 글자를 흐리게 하고 눌리지 않는다.</summary>
[RequireComponent(typeof(Button))]
public class OkButton : MonoBehaviour
{
    [SerializeField] SwordAssembly assembly;
    [SerializeField] CustomizeExit exit;
    [SerializeField] Graphic label;
    [SerializeField] PartSlot[] required = { PartSlot.Blade, PartSlot.Guard, PartSlot.Handle };
    [Tooltip("누를 수 없을 때 글자 투명도(원래 투명도에 곱함)")]
    [SerializeField, Range(0f, 1f)] float disabledAlpha = 0.35f;

    Button _button;
    float _alpha = -1f;

    void OnEnable()
    {
        _button = GetComponent<Button>();
        if (_alpha < 0f) _alpha = label.color.a;
        _button.onClick.AddListener(exit.Play);
        assembly.Changed += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        _button.onClick.RemoveListener(exit.Play);
        assembly.Changed -= Refresh;
    }

    void Refresh()
    {
        bool ready = true;
        foreach (var s in required) ready &= assembly.IsAttached(s);
        _button.interactable = ready;
        var c = label.color;
        c.a = ready ? _alpha : _alpha * disabledAlpha;
        label.color = c;
    }
}
