using System;

/// <summary>검 능력치 (명세 05). 수치 계산 로직은 여기에 두지 않는다.</summary>
[Serializable]
public struct SwordStats
{
    public float attack, weight, balance, sharpness, durability, attackSpeed;

    public static SwordStats operator +(SwordStats a, SwordStats b) => new SwordStats
    {
        attack = a.attack + b.attack, weight = a.weight + b.weight, balance = a.balance + b.balance,
        sharpness = a.sharpness + b.sharpness, durability = a.durability + b.durability,
        attackSpeed = a.attackSpeed + b.attackSpeed
    };
}
