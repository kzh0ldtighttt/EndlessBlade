using System;

/// <summary>상점 상품 분류(화면의 탭 순서).</summary>
public enum ShopKind { Firewood, Ore, Guard, Handle, Gem }

/// <summary>상점 상품 하나(순수 로직). 보관은 각 재고(장작 더미·광석 자리·조립대 선반)가 하고, 여기서는 가격과 거래 순서만 맡는다.</summary>
public sealed class ShopItem
{
    readonly Func<int> _count;
    readonly Func<bool> _receive;

    public ShopKind Kind { get; }
    public int Price { get; }
    public int Max { get; }
    /// <summary>지금 가진 수.</summary>
    public int Count => _count();

    /// <param name="receive">재고에 하나 넣는다. 넣지 못하면 아무것도 바꾸지 않고 false.</param>
    public ShopItem(ShopKind kind, int price, int max, Func<int> count, Func<bool> receive)
    {
        Kind = kind;
        Price = price;
        Max = max;
        _count = count;
        _receive = receive;
    }

    /// <summary>재고를 더 받을 수 있음(구매 버튼이 켜지는 조건, 골드와 무관).</summary>
    public bool HasRoom => Count < Max;
    public bool CanBuy(Purse purse) => purse.Money >= Price && HasRoom;

    /// <summary>수령에 성공한 거래에만 값을 한 번 치른다. 실패하면 소지금과 재고가 그대로다.</summary>
    public bool Buy(Purse purse) => CanBuy(purse) && _receive() && purse.Spend(Price);
}
