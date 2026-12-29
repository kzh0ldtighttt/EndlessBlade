using System;
using System.Collections.Generic;

/// <summary>조립대 파츠 재고(순수 로직). 붙인 순간 Take로 하나 줄고, 조수가 도착한 순간 값을 치르고 찬다(스스로 = Refill, 시켜서 = Stock). 상점에서 산 것은 Deliver로 트레이 밖에 나온다. 목록에 없는 파츠는 줄지 않는다.</summary>
public sealed class PartShelf
{
    readonly SupplyTable.Item[] _items;
    readonly int[] _count;
    readonly int[] _out;   // 트레이에서 들고 나가 아직 돌아오지 않은 수(손·바닥·조수)
    public event Action Changed;

    public PartShelf(SupplyTable table)
    {
        _items = table ? (SupplyTable.Item[])table.items.Clone() : new SupplyTable.Item[0];
        _count = Array.ConvertAll(_items, i => Math.Min(i.start, i.max));
        _out = new int[_items.Length];
    }

    int IndexOf(PartDefinition part)
    {
        for (int i = 0; i < _items.Length; i++)
            if (_items[i].part == part) return i;
        return -1;
    }

    public IReadOnlyList<SupplyTable.Item> Items => _items;
    public int Count(PartDefinition part) => _count[IndexOf(part)];

    /// <summary>더 받을 수 있는 개수(목록에 없으면 0).</summary>
    public int Room(PartDefinition part)
    {
        int i = IndexOf(part);
        return i < 0 ? 0 : Math.Max(0, _items[i].max - _count[i]);
    }

    /// <summary>파츠 하나를 넣는다. 목록에 없거나 가득이면 그대로 두고 false.</summary>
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

    /// <summary>쓰지 않고 들고 나간다. 재고가 없으면 false.</summary>
    public bool Borrow(PartDefinition part)
    {
        if (!Take(part)) return false;
        int i = IndexOf(part);
        if (i >= 0) _out[i]++;
        return true;
    }

    /// <summary>들고 나간 것을 되돌려 놓는다. 자리가 없으면 false.</summary>
    public bool Return(PartDefinition part)
    {
        if (!Add(part)) return false;
        int i = IndexOf(part);
        _out[i] = Math.Max(0, _out[i] - 1);
        return true;
    }

    /// <summary>트레이에 있는 것과 들고 나온 것(손·바닥·창구)을 합친 수.</summary>
    public int Owned(PartDefinition part)
    {
        int i = IndexOf(part);
        return i < 0 ? 0 : _count[i] + _out[i];
    }

    /// <summary>산 파츠 하나가 트레이 밖(상점 창구)에 나온다. 목록에 없거나 가진 수가 가득이면 false.</summary>
    public bool Deliver(PartDefinition part)
    {
        int i = IndexOf(part);
        if (i < 0 || Owned(part) >= _items[i].max) return false;
        _out[i]++;
        return true;
    }

    bool Gone(int i) => _count[i] + _out[i] == 0;
    /// <summary>트레이에 최대치의 가운데(5개면 3개)까지 차지 않았고, 들고 나간 것까지 합쳐 더 가질 수 있음.</summary>
    bool Low(int i) => _count[i] < (_items[i].max + 1) / 2 && _count[i] + _out[i] < _items[i].max;

    /// <summary>money로 살 수 있는, 하나도 없는 품목이 있음(트레이가 비어도 손·바닥·창구에 있으면 없는 것이 아님).</summary>
    public bool CanRefill(int money)
    {
        for (int i = 0; i < _items.Length; i++) if (Gone(i) && _items[i].price <= money) return true;
        return false;
    }

    /// <summary>하나도 없는 품목마다 값을 치르고 하나씩 채운다. 돈이 모자란 품목은 빈 채로 둔다. 채운 개수.</summary>
    public int Refill(Purse purse)
    {
        int filled = 0;
        for (int i = 0; i < _items.Length; i++)
        {
            if (!Gone(i) || !purse.Spend(_items[i].price)) continue;
            _count[i]++;
            filled++;
        }
        if (filled > 0) Changed?.Invoke();
        return filled;
    }

    /// <summary>money로 최대치의 가운데까지 채울 품목이 있음.</summary>
    public bool CanStock(int money)
    {
        for (int i = 0; i < _items.Length; i++) if (Low(i) && _items[i].price <= money) return true;
        return false;
    }

    /// <summary>품목마다 최대치의 가운데까지 값을 치르고 채운다. 돈이 모자라도 고르게 차도록 적은 품목부터 하나씩. 채운 개수.</summary>
    public int Stock(Purse purse)
    {
        int filled = 0, most = 0;
        foreach (var item in _items) most = Math.Max(most, item.max);
        for (int level = 0; level < most; level++)
            for (int i = 0; i < _items.Length; i++)
            {
                if (_count[i] != level || !Low(i) || !purse.Spend(_items[i].price)) continue;
                _count[i]++;
                filled++;
            }
        if (filled > 0) Changed?.Invoke();
        return filled;
    }
}
