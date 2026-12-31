using System.Collections.Generic;
using UnityEngine;

/// <summary>북쪽 벽 두 창구와 게시판. 접수 창구 = 주문 한 건 받기(받는 순간 도안·요구 수치를 뽑아 납품까지 유지, 이미 있으면 안내 없이 E 무시). 납품·판매 창구 = 든 칼날·검을 주문과 비교해 판매(거절이면 검·계약 그대로),
/// 빈손이면 안내도 동작도 없음(광석 구매는 상점 ShopCounter). 조준·E는 DesktopControls가 넘기고, 판정은 ContractJudge, 돈은 Purse, 표시는 TradeHud·InteractionHud.
/// 게시판 = 수리 의뢰(RepairDesk) 고르기. 플레이어의 제작 주문과 수리는 합쳐 한 번에 한 건이고(조수가 맡은 수리는 따로라 제작 주문은 함께 받을 수 있음), 맡은 검은 납품 창구에서 돌려주고 보수를 받는다(조건 미달이면 검·의뢰 그대로).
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
    [Tooltip("판매 대금이 지급되는 순간 한 번(금전등록기 결제음). 거절엔 없음")]
    [SerializeField] AudioSource saleSource;
    [SerializeField] AudioClip saleClip;
    [SerializeField, Range(0f, 1f)] float saleVolume = 0.8f;
    [Tooltip("수주가 성립하면 한 번 울릴 접수 창구 종, 납품이 정산되면 한 번 울릴 판매 창구 종. 거절엔 없음")]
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
    /// <summary>납품한 검이 놓이는 자리.</summary>
    public Vector3 DeliveryPoint => deliveryRest.position;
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
        if (_selling) return;   // 납품을 확정하면 그 순간의 구간에서 멈춤
        if (Free) { ShowFree(); return; }
        if (_order != null)
        {
            _order.Tick(Time.deltaTime);
            tradeHud.ShowTime(_order);
        }
        ShowProgress();
    }

    OreView Tracked => repair.Order != null ? ores.Loan : ores.IsSold(ores.Index) ? null : ores.Current;

    /// <summary>의뢰가 없으면 칼날(형태를 갖춘 것)을 들었거나 작업대에서 작업하는 동안 그 칼날의 현재치만 보인다.</summary>
    void ShowFree()
    {
        var blade = work.HeldItem || work.Working ? Tracked : null;
        var session = blade ? forging.SessionOf(blade) : null;
        if (session != null && session.IsShaped) tradeHud.ShowFree(GrindMap.Percent(session.Grind), session.Durability);
        else tradeHud.HideOrder();
    }

    /// <summary>납품 판정에 쓸 작업물(수리 = 맡은 검, 제작 = 지금 재료)의 현재치. 재료가 없으면 0.</summary>
    void ShowProgress()
    {
        var sword = Tracked;
        var session = sword ? forging.SessionOf(sword) : null;
        tradeHud.ShowProgress(session == null ? 0 : GrindMap.Percent(session.Grind), session == null ? 0 : session.Durability);
    }

    /// <summary>창구를 조준한 프레임: 할 일이 있으면 안내, use면 실행. 할 일이 없으면 안내 없이 무시. 조건 미달로 납품·반환하지 못했으면 false.</summary>
    public bool Aim(WorkStation station, bool use)
    {
        if (_selling) hud.ShowPrompt("");
        else if (station == repair.Board) AimBoard(use);
        else if (station == orderWindow) AimOrder(use);
        else return AimDelivery(use);
        return true;
    }

    void AimBoard(bool use)
    {
        bool can = Free && repair.Open;
        hud.ShowPrompt(can ? "prompt.repairs" : "");
        if (use && can) repair.OpenBoard();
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

    bool AimDelivery(bool use)
    {
        if (!work.HeldItem) { hud.ShowPrompt(""); return true; }
        var sword = ores.Current;
        var rest = new Pose(deliveryRest.position, deliveryRest.rotation);
        if (ores.OnLoan) return AimReturn(use, rest);
        if (_order == null || !sword.IsFinished || !work.CanHandOver(rest)) { hud.ShowPrompt(""); return true; }   // 손이 닿지 않으면 확인표도 없음
        var facts = Facts(sword);
        hud.ShowPrompt("prompt.sell", null, tradeHud.Check(facts, _order.Need));
        if (!use) return true;
        var result = ContractJudge.Judge(_order, facts);
        if (result.refusal != Refusal.None) { tradeHud.ShowRefusal(result.refusal, facts.design); return false; }
        _selling = true;   // 확정: 인도가 끝날 때까지 다른 입력 무시
        if (!Deliver(rest, result)) _selling = false;
        return true;
    }

    void Settle(Settlement result)
    {
        _order = null;
        Pay(result.Total, result.fame);
        tradeHud.ShowSettlement(result);
    }

    /// <summary>맡은 검을 든 채 납품 창구: 조건을 채웠으면 돌려주고 보수를 받는다.</summary>
    bool AimReturn(bool use, Pose rest)
    {
        if (!work.CanHandOver(rest)) { hud.ShowPrompt(""); return true; }
        var need = repair.Order.Need;
        var facts = Facts(ores.Current);
        hud.ShowPrompt("prompt.return", null, tradeHud.Check(facts, need));
        if (!use) return true;
        var refusal = ContractJudge.Check(need, facts);
        if (refusal != Refusal.None) { tradeHud.ShowRefusal(refusal, facts.design); return false; }
        _selling = true;
        if (!Return(rest, need.pay)) _selling = false;
        return true;
    }

    // 람다를 Aim 안에 두면 조준만 해도 매 프레임 캡처 객체가 생겨 따로 둔다
    bool Deliver(Pose rest, Settlement result) => work.HandOver(rest, () => Settle(result));
    bool Return(Pose rest, int pay) => work.HandOver(rest, () => { repair.Complete(); Pay(pay, 0); tradeHud.ShowRepairPay(pay); });

    /// <summary>인도가 끝난 순간 한 번: 대금·소리·종, 넘긴 검을 치우고 놓여 있는 다음 재료로.</summary>
    void Pay(int money, int fame)
    {
        tradeHud.HideOrder();
        Earn(money, fame);
        ores.Sell();
        forging.SelectNext();
        _selling = false;
    }

    void Earn(int money, int fame)
    {
        _purse.Earn(money, fame);
        if (saleSource && saleClip) saleSource.PlayOneShot(saleClip, saleVolume);
        if (saleBell) saleBell.Ring(true);
    }

    /// <summary>조수가 맡은 검을 납품 창구에 돌려주고 보수를 받는다(정산 화면 없이 골드·소리만). 맡은 의뢰가 없거나 플레이어가 납품하는 중이면 false.</summary>
    public bool DeliverHelp()
    {
        if (_selling || repair.HelperOrder == null) return false;
        int pay = repair.HelperOrder.job.pay;
        repair.CompleteHelp();
        Earn(pay, 0);
        return true;
    }

    SwordFacts Facts(OreView sword)
    {
        var f = new SwordFacts { design = sword.Design, grindPercent = GrindMap.Percent(forging.Grind), quenches = forging.Durability };
        var fit = sword.ActiveFittings;
        if (!fit) return f;
        fit.CollectAttachments(_parts);
        foreach (var p in _parts) f.gem |= p.def.slot == PartSlot.Ornament;
        return f;
    }
}
