using System;

/// <summary>소지금(G)과 명성. 바뀌면 Changed.</summary>
public sealed class Purse
{
    public int Money { get; private set; }
    public int Fame { get; private set; }
    public event Action Changed;

    public void Earn(int money, int fame)
    {
        Money += Math.Max(0, money);
        Fame += Math.Max(0, fame);
        Changed?.Invoke();
    }

    /// <summary>amount만큼 쓴다. 모자라면 그대로 두고 false.</summary>
    public bool Spend(int amount)
    {
        if (amount < 0 || amount > Money) return false;
        Money -= amount;
        Changed?.Invoke();
        return true;
    }
}
