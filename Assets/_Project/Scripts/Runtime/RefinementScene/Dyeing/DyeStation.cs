using System;
using UnityEngine;

/// <summary>염색대: 받침에 놓인 완성 검의 가드·손잡이 색을 프리셋에서 따로 고른다. 고르면 검에 바로 보이고, 확정하지 않고 끝내면 염색 전 색으로 되돌린다.
/// 색은 검(SwordAssembly)마다 남으며 재질·파츠 정의는 바꾸지 않는다. 진입·종료는 WorkMode가, 입력은 DesktopControls가 부른다.</summary>
public class DyeStation : MonoBehaviour
{
    static readonly PartSlot[] Slots = { PartSlot.Guard, PartSlot.Handle };   // 화면 줄 순서

    [SerializeField] WorkStation station;
    [Tooltip("받침 위 칼날 자리(칼날 피벗 = 바닥 가운데)")]
    [SerializeField] Transform cradle;
    [Tooltip("염색하는 동안 바라볼 점")]
    [SerializeField] Transform look;
    [SerializeField] DyeView view;
    [Tooltip("가드 색 프리셋(화면 첫 칸은 원래 색, 그다음부터 이 순서)")]
    [SerializeField] Color[] guardColors;
    [Tooltip("손잡이 색 프리셋")]
    [SerializeField] Color[] handleColors;

    readonly Color?[] _before = new Color?[2];
    SwordAssembly _sword;
    bool _keep;

    public WorkStation Station => station;
    public Transform Cradle => cradle;
    public Vector3 LookPoint => look.position;
    public bool Active => _sword;

    void Awake() => view.Picked += Pick;

    /// <summary>가드와 손잡이를 모두 갖췄고 둘 중 염색할 수 있는 파츠가 있음.</summary>
    public bool Accepts(OreView ore)
    {
        var sword = ore.GetComponentInChildren<SwordAssembly>();
        return sword && sword.IsAttached(PartSlot.Guard) && sword.IsAttached(PartSlot.Handle) && (sword.CanDye(PartSlot.Guard) || sword.CanDye(PartSlot.Handle));
    }

    public void Begin(OreView ore)
    {
        _sword = ore.Fittings();
        _keep = false;
        for (int row = 0; row < Slots.Length; row++)
        {
            var dye = _before[row] = _sword.DyeOf(Slots[row]);
            if (!_sword.CanDye(Slots[row])) { view.HideRow(row); continue; }
            _sword.TryGetPart(Slots[row], out var def, out _);
            var presets = Presets(row);
            view.ShowRow(row, def.undyedColor, presets, dye.HasValue ? Array.IndexOf(presets, dye.Value) + 1 : 0);
        }
        view.Open();
    }

    /// <summary>지금 보이는 색을 이 검의 색으로 확정(End 전에 부름).</summary>
    public void Confirm() => _keep = true;

    /// <summary>끝냄. 확정하지 않았으면 염색 전으로 되돌린다.</summary>
    public void End()
    {
        if (!_keep) for (int row = 0; row < Slots.Length; row++) _sword.SetDye(Slots[row], _before[row]);
        view.Close();
        _sword = null;
    }

    Color[] Presets(int row) => row == 0 ? guardColors : handleColors;

    void Pick(int row, int chip)
    {
        if (Active) _sword.SetDye(Slots[row], chip == 0 ? (Color?)null : Presets(row)[chip - 1]);
    }
}
