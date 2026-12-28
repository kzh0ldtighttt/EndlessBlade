using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>수주 한 건: 받는 순간 뽑아 납품까지 바뀌지 않는 도안·최소치·비공개 만족 목표와 흐른 시간(씬과 무관한 순수 로직). 공용 조건(SwordContract)은 읽기만 한다.</summary>
public sealed class SwordOrder
{
    public readonly SwordContract terms;
    public readonly PartDefinition design;
    public readonly int minGrind, minQuench;
    /// <summary>만족 목표. 화면에 보이지 않는다.</summary>
    public readonly int goalGrind, goalQuench;

    /// <summary>제한 시간 구간 수. Section이 이 값이면 시간이 바닥난 것.</summary>
    public const int Sections = 3;
    float _elapsed;

    public void Tick(float seconds) => _elapsed += seconds;

    /// <summary>지금 구간(0부터). 구간 끝 시각은 다음 구간에 든다.</summary>
    public int Section
    {
        get
        {
            int i = 0;
            while (i < Sections && _elapsed >= End(i)) i++;
            return i;
        }
    }

    /// <summary>구간 i에 남은 비율(1 = 시작 전, 0 = 지남).</summary>
    public float Left(int i) => _elapsed >= End(i) ? 0f : Mathf.Clamp01((End(i) - _elapsed) / terms.sectionSeconds[i]);

    float End(int i)
    {
        float end = 0f;
        for (int k = 0; k <= i; k++) end += terms.sectionSeconds[k];
        return end;
    }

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
