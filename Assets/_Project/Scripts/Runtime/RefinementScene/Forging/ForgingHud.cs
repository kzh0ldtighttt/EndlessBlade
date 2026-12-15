using UnityEngine;
using UnityEngine.UI;

public enum ForgeHint { None, Tongs, Ore, Forge, Heating, Anvil, Strike, Reheat, Quench }

/// <summary>다음 행동 안내. 진행 상태에서 안내를 고르고, 바뀐 때만 글자를 갱신한다.
/// 타격 횟수는 띄우지 않고, 칼날 완성 뒤엔 담금질 안내만(담금질 중·완료는 없음).</summary>
public class ForgingHud : MonoBehaviour
{
    [SerializeField] Text hint;
    [Tooltip("ForgeHint 순서(None, Tongs, Ore, Forge, Heating, Anvil, Strike, Reheat, Quench)대로의 안내 문구")]
    [SerializeField] string[] messages =
    {
        "", "작업대의 집게를 터치하세요", "집게로 원석을 집으세요", "화로를 터치해 원석을 달구세요", "달구는 중…",
        "모루를 터치하세요", "원석을 터치해 두드리세요", "화로를 터치해 다시 달구세요", "기름통을 터치해 담금질하세요"
    };

    ForgeHint _hint = (ForgeHint)(-1);

    public void Show(ForgingSession s) => Show(HintOf(s));

    void Show(ForgeHint h)
    {
        if (h == _hint) return;
        _hint = h;
        hint.text = (int)h < messages.Length ? messages[(int)h] : "";
    }

    static ForgeHint HintOf(ForgingSession s)
    {
        if (s.Step == ForgeStep.ToQuench) return s.Busy ? ForgeHint.None : ForgeHint.Quench;
        if (s.IsShaped) return ForgeHint.None;
        if (s.NeedsReheat) return ForgeHint.Reheat;
        switch (s.Step)
        {
            case ForgeStep.SelectTongs: return ForgeHint.Tongs;
            case ForgeStep.PickOre: return ForgeHint.Ore;
            case ForgeStep.ToForge: return ForgeHint.Forge;
            case ForgeStep.Heating: return ForgeHint.Heating;
            case ForgeStep.ToAnvil: return s.Busy ? ForgeHint.Heating : ForgeHint.Anvil;
            default: return ForgeHint.Strike;
        }
    }
}
