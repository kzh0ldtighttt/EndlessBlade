using System.Collections.Generic;
using UnityEngine;

/// <summary>북쪽 벽 두 창구와 게시판. 접수 창구 = 주문 한 건 받기(받는 순간 도안·요구 수치를 뽑아 납품까지 유지, 이미 있으면 안내 없이 E 무시). 납품·판매 창구 = 든 칼날·검을 주문과 비교해 판매(거절이면 검·계약 그대로),
/// 아무것도 들지 않았으면 판매로 빈 광석 자리 하나를 구매. 조준·E는 DesktopControls가 넘기고, 판정은 ContractJudge, 돈은 Purse, 표시는 TradeHud·InteractionHud.
/// 게시판 = 수리 의뢰(RepairDesk) 고르기. 제작 주문과 수리는 합쳐 한 번에 한 건이고, 맡은 검은 납품 창구에서 돌려주고 보수를 받는다(조건 미달이면 검·의뢰 그대로).
/// 판매는 확정 순간 잠가(_selling) 검 인도와 보상 지급을 한 번만 한다.</summary>
public class TradeCounter : MonoBehaviour
{
    [SerializeField] WorkStation orderWindow;
    [SerializeField] WorkStation deliveryWindow;
    [Tooltip("납품 창구 받침 위 칼날 자리(칼날 피벗 위치·자세). 판매하면 여기 놓은 뒤 사라짐")]
    [SerializeField] Transform deliveryRest;
    [Tooltip("주문을 뽑는 범위·대금·보너스 조건")]
    [SerializeField] SwordContract terms;
    [Tooltip("도안서(여기서 고를 수 있는 칼날 중에서 주문 도안을 뽑음)")]
    [SerializeField] DesignLectern lectern;
    [SerializeField, Min(0)] int startMoney = 30;
    [Tooltip("광석 순서(OreSet)대로 표시 이름(번역 표 key)")]
    [SerializeField] string[] oreKeys = { "ore.copper", "ore.silver", "ore.gold" };
    [Tooltip("광석 순서대로 구매 가격(G)")]
    [SerializeField] int[] orePrices = { 20, 30, 40 };
    [Tooltip("판매 대금이 지급되는 순간 한 번(금전등록기 결제음). 거절·광석 구매엔 없음")]
    [SerializeField] AudioSource saleSource;
    [SerializeField] AudioClip saleClip;
    [SerializeField, Range(0f, 1f)] float saleVolume = 0.8f;
    [Tooltip("수주가 성립하면 한 번 울릴 접수 창구 종, 납품이 정산되면 한 번 울릴 판매 창구 종. 거절·광석 구매엔 없음")]
    [SerializeField] ServiceBell orderBell, saleBell;
    [Tooltip("게시판 수리 의뢰")]
    [SerializeField] RepairDesk repair;
    [SerializeField] WorkMode work;
    [SerializeField] OreSet ores;
    [SerializeField] ForgingController forging;
    [SerializeField] InteractionHud hud;
    [SerializeField] TradeHud tradeHud;

    readonly Purse _purse = new Purse();
    readonly List<SwordAssembly.Attachment> _parts = new List<SwordAssembly.Attachment>();
    readonly System.Random _rng = new System.Random();
    SwordOrder _order;
    bool _selling;

    public Purse Purse => _purse;
    /// <summary>받은 주문(없으면 null).</summary>
    public SwordOrder Order => _order;
    public bool Owns(WorkStation station) => station && (station == orderWindow || station == deliveryWindow || station == repair.Board);
    /// <summary>게시판 화면이 떠 있음(이동·조준 대신 화면이 입력을 받음).</summary>
    public bool BoardOpen => repair.BoardOpen;
    public void CloseBoard() => repair.CloseBoard();
    /// <summary>정산 결과가 확인을 기다림.</summary>
    public bool ResultOpen => tradeHud.ResultOpen;
    public void ConfirmResult() => tradeHud.ConfirmResult();
    bool Free => _order == null && repair.Order == null;

    void Start()
    {
        _purse.Changed += () => tradeHud.ShowPurse(_purse);
        _purse.Earn(startMoney, 0);
        tradeHud.HideOrder();
        repair.Accepted += () => tradeHud.ShowOrder(repair.Order.Need);
    }

    void Update()
    {
        if (_order == null || _selling) return;   // 납품을 확정하면 그 순간의 구간에서 멈춤
        _order.Tick(Time.deltaTime);
        tradeHud.ShowTime(_order);
    }

    /// <summary>창구를 조준한 프레임: 할 일이 있으면 안내, use면 실행. 할 일이 없으면 안내 없이 무시.</summary>
    public void Aim(WorkStation station, bool use)
    {
        if (_selling) hud.ShowPrompt("");
        else if (station == repair.Board) AimBoard(use);
        else if (station == orderWindow) AimOrder(use);
        else AimDelivery(use);
    }

    void AimBoard(bool use)
    {
        hud.ShowPrompt(Free ? "prompt.repairs" : "");
        if (use && Free) repair.OpenBoard();
    }

    void AimOrder(bool use)
    {
        bool can = Free;
        hud.ShowPrompt(can ? "prompt.order" : "");
        if (!use || !can) return;
        _order = SwordOrder.Draw(terms, lectern.Blades, forging.MaxQuenches, _rng);
        tradeHud.ShowOrder(_order.Need, _order);
        if (orderBell) orderBell.Ring(true);
    }

    void AimDelivery(bool use)
    {
        if (!work.HeldItem) { AimBuy(use); return; }
        var sword = ores.Current;
        var rest = new Pose(deliveryRest.position, deliveryRest.rotation);
        if (ores.OnLoan) { AimReturn(use, rest); return; }
        if (_order == null || !sword.IsFinished || !work.CanHandOver(rest)) { hud.ShowPrompt(""); return; }   // 손이 닿지 않으면 확인표도 없음
        var facts = Facts(sword);
        hud.ShowPrompt("prompt.sell", null, tradeHud.Check(facts, _order.Need));
        if (!use) return;
        var result = ContractJudge.Judge(_order, facts);
        if (result.refusal != Refusal.None) { tradeHud.ShowRefusal(result.refusal, facts.design); return; }
        _selling = true;   // 확정: 인도가 끝날 때까지 다른 입력 무시
        if (!work.HandOver(rest, () => Settle(result))) _selling = false;
    }

    void Settle(Settlement result)
    {
        _order = null;
        Pay(result.Total, result.fame);
        tradeHud.ShowSettlement(result);
    }

    /// <summary>맡은 검을 든 채 납품 창구: 조건을 채웠으면 돌려주고 보수를 받는다.</summary>
    void AimReturn(bool use, Pose rest)
    {
        if (!work.CanHandOver(rest)) { hud.ShowPrompt(""); return; }
        var need = repair.Order.Need;
        var facts = Facts(ores.Current);
        hud.ShowPrompt("prompt.return", null, tradeHud.Check(facts, need));
        if (!use) return;
        var refusal = ContractJudge.Check(need, facts);
        if (refusal != Refusal.None) { tradeHud.ShowRefusal(refusal, facts.design); return; }
        _selling = true;
        if (!work.HandOver(rest, () => { repair.Complete(); Pay(need.pay, 0); tradeHud.ShowRepairPay(need.pay); })) _selling = false;
    }

    /// <summary>인도가 끝난 순간 한 번: 대금·소리·종, 넘긴 검을 치우고 놓여 있는 다음 재료로.</summary>
    void Pay(int money, int fame)
    {
        tradeHud.HideOrder();
        _purse.Earn(money, fame);
        if (saleSource && saleClip) saleSource.PlayOneShot(saleClip, saleVolume);
        if (saleBell) saleBell.Ring(true);
        ores.Sell();
        forging.SelectNext();
        _selling = false;
    }

    void AimBuy(bool use)
    {
        int i = ores.FirstSold();
        bool can = i >= 0 && i < orePrices.Length && _purse.Money >= orePrices[i];
        if (can) hud.ShowPrompt("prompt.buy", oreKeys[i], tradeHud.Price(orePrices[i]));
        else hud.ShowPrompt("");
        if (!use || !can || !_purse.Spend(orePrices[i])) return;
        ores[i].Restore();
        forging.Renew(i);
        ores.Restock(i);
        if (ores.IsSold(ores.Index)) forging.Select(ores[i]);   // 지금 광석이 팔린 상태면 산 광석으로
    }

    SwordFacts Facts(OreView sword)
    {
        var f = new SwordFacts { design = sword.Design, grindPercent = GrindMap.Percent(forging.Grind), quenches = forging.Durability };
        var fit = sword.GetComponentInChildren<SwordAssembly>();
        if (!fit) return f;
        fit.CollectAttachments(_parts);
        foreach (var p in _parts) f.gem |= p.def.slot == PartSlot.Ornament;
        return f;
    }
}
