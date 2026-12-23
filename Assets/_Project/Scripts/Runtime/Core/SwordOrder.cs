using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>수주 한 건: 받는 순간 뽑아 납품까지 바뀌지 않는 도안·최소치·비공개 만족 목표(씬과 무관한 순수 로직). 공용 조건(SwordContract)은 읽기만 한다.</summary>
public sealed class SwordOrder
{
    public readonly SwordContract terms;
    public readonly PartDefinition design;
    public readonly int minGrind, minQuench;
    /// <summary>만족 목표. 화면에 보이지 않는다.</summary>
    public readonly int goalGrind, goalQuench;

    public TradeNeed Need => new TradeNeed { design = design, minGrind = minGrind, minQuench = minQuench, pay = terms.basePrice, gemPays = true };

    public SwordOrder(SwordContract terms, PartDefinition design, int minGrind, int goalGrind, int minQuench, int goalQuench)
    {
        this.terms = terms; this.design = design;
        this.minGrind = minGrind; this.goalGrind = goalGrind;
        this.minQuench = minQuench; this.goalQuench = goalQuench;
    }

    /// <summary>항목마다 따로 뽑는다. 목표는 최소치보다 높고 연마 100%·담금질 maxQuenches 이하다(maxQuenches는 1 이상).</summary>
    public static SwordOrder Draw(SwordContract terms, IReadOnlyList<PartDefinition> designs, int maxQuenches, System.Random rng)
    {
        int grind = Math.Min(100 - terms.grindStep, Pick(rng, terms.minGrind, terms.grindStep));
        int quench = Math.Min(maxQuenches - 1, Pick(rng, terms.minQuench, 1));
        return new SwordOrder(terms, designs[rng.Next(designs.Count)],
            grind, Math.Min(100, grind + Math.Max(1, Pick(rng, terms.grindExtra, terms.grindStep))),
            quench, Math.Min(maxQuenches, quench + Math.Max(1, Pick(rng, terms.quenchExtra, 1))));
    }

    static int Pick(System.Random rng, Vector2Int range, int step) => range.x + step * rng.Next(Math.Max(0, range.y - range.x) / step + 1);
}
