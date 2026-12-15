using UnityEngine;
using UnityEngine.UI;

public enum ForgeHint { None, Tongs, Ore, Forge, Heating, Anvil, Strike, Reheat, Quench, Cycle, CycleOrComplete, Complete }

/// <summary>다음 행동 안내. 진행 상태에서 안내를 고르고, 바뀐 때만 글자를 갱신한다.
/// 타격 횟수는 띄우지 않는다. 후속 가공 사이클 안내에는 {0} = 끝낸 사이클, {1} = 최대 사이클을 넣는다.</summary>
public class ForgingHud : MonoBehaviour
{
    [SerializeField] Text hint;
    [Tooltip("ForgeHint 순서(None, Tongs, Ore, Forge, Heating, Anvil, Strike, Reheat, Quench, Cycle, CycleOrComplete, Complete)대로의 안내 문구")]
    [SerializeField] string[] messages =
    {
        "", "작업대의 집게를 터치하세요", "집게로 원석을 집으세요", "화로를 터치해 원석을 달구세요", "달구는 중…",
        "모루를 터치하세요", "원석을 터치해 두드리세요", "화로를 터치해 다시 달구세요", "기름통을 터치해 담금질하세요",
        "화로를 터치해 다시 달구세요 ({0}/{1})", "화로: 한 번 더 · 작업대: 완료 ({0}/{1})", "작업대를 터치해 완료하세요 ({0}/{1})"
    };

    ForgeHint _hint = (ForgeHint)(-1);
    int _cycles = -1;

    public void Show(ForgingSession s)
    {
        var h = HintOf(s);
        if (h == _hint && s.Cycles == _cycles) return;
        _hint = h;
        _cycles = s.Cycles;
        hint.text = (int)h < messages.Length ? string.Format(messages[(int)h], s.Cycles, s.MaxCycles) : "";
    }

    static ForgeHint HintOf(ForgingSession s)
    {
        if (s.Step == ForgeStep.ToQuench) return s.Busy ? ForgeHint.Heating : ForgeHint.Quench;
        if (s.Step == ForgeStep.NextCycle)
            return s.Busy ? ForgeHint.None : s.Next == ForgeTarget.Complete ? ForgeHint.Complete : s.CanComplete ? ForgeHint.CycleOrComplete : ForgeHint.Cycle;
        if (s.Step == ForgeStep.Quenching || s.IsDone) return ForgeHint.None;
        if (s.NeedsReheat) return ForgeHint.Reheat;
        switch (s.Step)
        {
            case ForgeStep.SelectTongs: return ForgeHint.Tongs;
            case ForgeStep.PickOre: return ForgeHint.Ore;
            case ForgeStep.ToForge: return ForgeHint.Forge;
            case ForgeStep.Heating: return ForgeHint.Heating;
            case ForgeStep.ToAnvil: return s.Busy ? (s.IsShaped ? ForgeHint.None : ForgeHint.Heating) : ForgeHint.Anvil;
            default: return ForgeHint.Strike;
        }
    }
}
