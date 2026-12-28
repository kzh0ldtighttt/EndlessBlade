using System;
using System.Collections.Generic;

/// <summary>조립대 파츠 재고(순수 로직). 붙인 순간 Take로 하나 줄고, 조수가 도착한 순간 Refill로 값을 치르고 빈 품목이 하나씩 찬다. 상점은 Add로 max까지 채운다. 목록에 없는 파츠는 줄지 않는다.</summary>
public sealed class PartShelf
{
    readonly SupplyTable.Item[] _items;
    readonly int[] _count;
    public event Action Changed;

    public PartShelf(SupplyTable table)
    {
        _items = table ? (SupplyTable.Item[])table.items.Clone() : new SupplyTable.Item[0];
        _count = Array.ConvertAll(_items, i => Math.Min(i.start, i.max));
    }

    int IndexOf(PartDefinition part)
    {
        for (int i = 0; i < _items.Length; i++)
            if (_items[i].part == part) return i;
        return -1;
    }

    public IReadOnlyList<SupplyTable.Item> Items => _items;
    public int Count(PartDefinition part) => _count[IndexOf(part)];

    /// <summary>사 온 파츠 하나를 넣는다. 목록에 없거나 가득이면 그대로 두고 false.</summary>
    public bool Add(PartDefinition part)
    {
        int i = IndexOf(part);
        if (i < 0 || _count[i] >= _items[i].max) return false;
        _count[i]++;
        Changed?.Invoke();
        return true;
    }

    public bool Has(PartDefinition part)
    {
        int i = IndexOf(part);
        return i < 0 || _count[i] > 0;
    }

    /// <summary>하나 쓴다. 재고가 없으면 그대로 두고 false.</summary>
    public bool Take(PartDefinition part)
    {
        int i = IndexOf(part);
        if (i < 0) return true;
        if (_count[i] <= 0) return false;
        _count[i]--;
        Changed?.Invoke();
        return true;
    }

    /// <summary>money로 채울 수 있는 빈 품목이 있음.</summary>
    public bool CanRefill(int money)
    {
        for (int i = 0; i < _items.Length; i++) if (_count[i] == 0 && _items[i].price <= money) return true;
        return false;
    }

    /// <summary>하나도 없는 품목마다 값을 치르고 하나씩 채운다. 돈이 모자란 품목은 빈 채로 둔다. 채운 개수.</summary>
    public int Refill(Purse purse)
    {
        int filled = 0;
        for (int i = 0; i < _items.Length; i++)
        {
            if (_count[i] > 0 || !purse.Spend(_items[i].price)) continue;
            _count[i]++;
            filled++;
        }
        if (filled > 0) Changed?.Invoke();
        return filled;
    }
}
