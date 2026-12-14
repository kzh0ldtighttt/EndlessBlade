using UnityEngine;
using UnityEngine.UI;

public enum ForgeHint { None, Tongs, Ore, Forge, Heating, Anvil, Hammer, Strike, Reheat, Done }

/// <summary>다음에 터치할 대상 안내와 누적/목표 타격 표시. 값이 바뀐 때만 글자를 갱신한다.</summary>
public class ForgingHud : MonoBehaviour
{
    [SerializeField] Text hint;
    [SerializeField] Text count;
    [Tooltip("ForgeHint 순서(None, Tongs, Ore, Forge, Heating, Anvil, Hammer, Strike, Reheat, Done)대로의 안내 문구")]
    [SerializeField] string[] messages =
    {
        "", "집게를 터치하세요", "작업대의 원석을 터치하세요", "화로를 터치해 원석을 달구세요", "달구는 중…",
        "모루를 터치하세요", "망치를 터치하세요", "원석을 터치해 두드리세요", "화로를 터치해 다시 달구세요", "기본 칼날 완성!"
    };
    [Tooltip("{0} = 누적 타격, {1} = 목표 타격")]
    [SerializeField] string countFormat = "타격 {0} / {1}";

    ForgeHint _hint = (ForgeHint)(-1);
    int _hits = -1, _target = -1;

    public void Show(ForgeHint h, int hits, int target)
    {
        if (h != _hint)
        {
            _hint = h;
            hint.text = (int)h < messages.Length ? messages[(int)h] : "";
        }
        if (hits == _hits && target == _target) return;
        _hits = hits;
        _target = target;
        count.text = string.Format(countFormat, hits, target);
    }
}
