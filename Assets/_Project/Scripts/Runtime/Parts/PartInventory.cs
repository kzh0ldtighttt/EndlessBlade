using System;
using System.Collections.Generic;

/// <summary>고정 칸 수의 파츠 인벤토리 (순수 로직). 빈 칸은 null.</summary>
public class PartInventory
{
    readonly PartDefinition[] _slots;
    public event Action Changed;

    public PartInventory(int size, IEnumerable<PartDefinition> initial)
    {
        _slots = new PartDefinition[size];
        int i = 0;
        foreach (var p in initial) if (i < size) _slots[i++] = p;
    }

    public int Size => _slots.Length;
    public PartDefinition Get(int i) => _slots[i];

    /// <summary>i번 칸의 파츠를 꺼낸다. 비어 있으면 null.</summary>
    public PartDefinition Take(int i)
    {
        var p = _slots[i];
        if (p == null) return null;
        _slots[i] = null;
        Changed?.Invoke();
        return p;
    }

    /// <summary>선호 칸이 비었으면 그곳에, 아니면 첫 빈 칸에 돌려놓는다. 자리가 없으면 false.</summary>
    public bool Return(PartDefinition part, int preferred)
    {
        int target = (preferred >= 0 && preferred < _slots.Length && _slots[preferred] == null) ? preferred : Array.IndexOf(_slots, null);
        if (target < 0) return false;
        _slots[target] = part;
        Changed?.Invoke();
        return true;
    }
}
