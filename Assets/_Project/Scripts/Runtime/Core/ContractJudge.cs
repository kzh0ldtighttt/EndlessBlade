using System;

/// <summary>납품 거절 사유(여럿 겹침).</summary>
[Flags]
public enum Refusal { None = 0, WrongDesign = 1, LowGrind = 2, LowQuench = 4 }

/// <summary>제출한 실제 검: 도안, 재련 세션의 연마율(%, 화면 표시와 같은 GrindMap.Percent)·담금질 횟수, 보석 유무.</summary>
public struct SwordFacts
{
    public PartDefinition design;
    public int grindPercent, quenches;
    public bool gem;
}

/// <summary>받은 일(제작 주문·수리 의뢰)에서 화면에 보이고 판정에 쓰는 최소 조건.</summary>
public struct TradeNeed
{
    public PartDefinition design;
    public int minGrind, minQuench, pay;
    /// <summary>보석이 대금에 영향을 줌(제작 주문만).</summary>
    public bool gemPays;
}

/// <summary>판정 결과. refusal이 None이 아니면 거절(나머지 0).</summary>
public struct Settlement
{
    public Refusal refusal;
    public int basePay, grindBonus, quenchBonus, gemPay, fame;
    public int Total => basePay + grindBonus + quenchBonus + gemPay;
}

/// <summary>수주와 제출한 검으로 거절·대금·보너스·명성을 정한다(씬과 무관한 순수 로직). 보너스는 항목마다 따로: 만족 목표에 도달하면 높은 배율, 아니면 낮은 배율.</summary>
public static class ContractJudge
{
    public static Settlement Judge(SwordOrder o, SwordFacts f)
    {
        var r = new Settlement { refusal = Check(o.Need, f) };
        if (r.refusal != Refusal.None) return r;
        var c = o.terms;
        bool grind = f.grindPercent >= o.goalGrind, quench = f.quenches >= o.goalQuench;
        r.basePay = c.basePrice;
        r.grindBonus = Bonus(c.basePrice, grind ? c.grindBonus.y : c.grindBonus.x);
        r.quenchBonus = Bonus(c.basePrice, quench ? c.quenchBonus.y : c.quenchBonus.x);
        r.gemPay = f.gem ? c.gemPrice : 0;
        r.fame = (grind && quench ? c.satisfiedFame : c.unsatisfiedFame) + (f.gem ? c.gemFame : 0);
        return r;
    }

    /// <summary>최소 조건에 못 미친 항목 모두.</summary>
    public static Refusal Check(in TradeNeed need, in SwordFacts f) =>
        (f.design != need.design ? Refusal.WrongDesign : 0) | (f.grindPercent < need.minGrind ? Refusal.LowGrind : 0) | (f.quenches < need.minQuench ? Refusal.LowQuench : 0);

    static int Bonus(int price, float rate) => (int)Math.Round((double)price * rate, MidpointRounding.AwayFromZero);
}
