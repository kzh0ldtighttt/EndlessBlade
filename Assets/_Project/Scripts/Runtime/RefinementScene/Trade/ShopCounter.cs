using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>상점 창구: 조준하고 E를 누르면 상점 화면을 연다. 가진 수는 기존 재고로 센다 — 장작 = 보관대와 그 밖에 나와 있는 것, 광석 = 팔려서 빈 광석 자리(OreSet), 가드·손잡이·보석 = 조립대 선반과 들고 나온 것(PartShelf). 산 물건은 창구 매대에 실물로 나온다(ShopDelivery).
/// 선반 목록(PartSupply)에 없는 파츠(삭제한 파츠, 특수 검 전용 파츠)는 상품이 되지 않는다. 거래 순서는 ShopItem, 표시는 ShopView.</summary>
public class ShopCounter : MonoBehaviour
{
    [SerializeField] WorkStation window;
    [SerializeField] ShopView view;
    [Tooltip("소지금")]
    [SerializeField] TradeCounter trade;
    [SerializeField] InteractionHud hud;
    [Tooltip("클릭·결제·골드 부족·여닫는 소리")]
    [SerializeField] UiSound sound;
    [SerializeField] AssemblyBench bench;
    [SerializeField] OreSet ores;
    [SerializeField] ForgingController forging;
    [SerializeField] Woodpile woodpile;
    [SerializeField] LogCarry logs;
    [Tooltip("산 물건을 매대에 내놓기")]
    [SerializeField] ShopDelivery delivery;
    [Tooltip("장작 하나 가격(G)")]
    [SerializeField, Min(0)] int logPrice = 5;
    [Tooltip("상품 그림에 쓸 장작 모델")]
    [SerializeField] GameObject logModel;
    [Tooltip("광석 순서(OreSet)대로 가격(G)")]
    [SerializeField] int[] orePrices = { 20, 30, 40, 10, 15 };
    [Tooltip("광석 순서대로 상품 이름의 번역 키")]
    [SerializeField] string[] oreNames = { "ore.copper", "ore.silver", "ore.gold", "ore.hematite", "ore.magnetite" };
    [Tooltip("광석 순서대로 상품 그림에 쓸 모델")]
    [SerializeField] GameObject[] oreModels;

    static readonly Quaternion Lying = Quaternion.Euler(-30f, 60f, 0f), Upright = Quaternion.Euler(0f, 0f, -45f), Front = Quaternion.Euler(20f, 0f, 0f);

    readonly List<ShopView.Entry> _entries = new List<ShopView.Entry>();

    ShopItem _handLog;   // 조수가 사서 바로 손에 드는 장작(가격·한도는 상품과 같음)

    /// <summary>조수: 장작 하나를 살 골드와 보유 여유가 있음.</summary>
    public bool CanBuyLog => _handLog.CanBuy(trade.Purse);
    /// <summary>조수의 손이 매대에 닿음: 하나를 사서 바로 듦. 값은 한 번만 치른다.</summary>
    public bool BuyLog() => _handLog.Buy(trade.Purse);
    /// <summary>사 두고 아직 매대에 있는 장작 하나(없으면 null).</summary>
    public Transform WaitingLog => delivery.TopLog;
    public Vector3 LogPoint => delivery.LogPoint;

    public bool IsOpen => view.IsOpen;
    public bool Owns(WorkStation station) => station && station == window;

    void Start()
    {
        Func<int> owned = () => woodpile.Count + logs.Out;
        _handLog = new ShopItem(ShopKind.Firewood, logPrice, woodpile.Max, owned, logs.LendNew);
        Add(new ShopItem(ShopKind.Firewood, logPrice, woodpile.Max, owned, delivery.Log), logModel, null, Lying);
        for (int i = 0; i < orePrices.Length; i++)
        {
            int n = i;
            Add(new ShopItem(ShopKind.Ore, orePrices[i], 1, () => ores.CanRestock(n) ? 0 : 1, () => Restock(n)), oreModels[i], null, Lying, oreNames[i]);
        }
        foreach (var item in bench.Shelf.Items)
        {
            var part = item.part;
            if (!part || !TryKind(part.slot, out var kind)) continue;
            Add(new ShopItem(kind, item.price, item.max, () => bench.Shelf.Owned(part), () => bench.Shelf.Owned(part) < item.max && delivery.Part(part) && bench.Shelf.Deliver(part)), part.prefab, part, kind == ShopKind.Handle ? Upright : Front);
        }
        view.Bought += item => { if (item.Buy(trade.Purse)) sound.Pay(); else sound.Cannot(); };
        view.Clicked += sound.Click;
    }

    void Add(ShopItem item, GameObject model, PartDefinition part, Quaternion turn, string nameKey = null) =>
        _entries.Add(new ShopView.Entry(item, nameKey, target => SwordPortrait.Render(model, part, turn, target)));

    static bool TryKind(PartSlot slot, out ShopKind kind)
    {
        kind = slot == PartSlot.Guard ? ShopKind.Guard : slot == PartSlot.Handle ? ShopKind.Handle : ShopKind.Gem;
        return slot == PartSlot.Guard || slot == PartSlot.Handle || slot == PartSlot.Ornament;
    }

    /// <summary>팔려서 빈 자리에만 새 광석을 들인다. 가진 광석과 진행 상태는 건드리지 않는다.</summary>
    bool Restock(int i)
    {
        if (!ores.CanRestock(i)) return false;
        ores[i].Restore();
        forging.Renew(i);
        if (!delivery.Ore(i)) return false;
        if (ores.IsSold(ores.Index)) forging.Select(ores[i]);   // 지금 광석이 팔린 상태면 산 광석으로
        return true;
    }

    /// <summary>창구를 조준한 프레임: 안내, use면 화면을 연다.</summary>
    public void Aim(bool use)
    {
        hud.ShowPrompt("prompt.use", window.NameKey);
        if (!use) return;
        view.Show(_entries, trade.Purse);
        sound.Board();
    }

    public void Close()
    {
        view.Close();
        sound.Board();
    }
}
