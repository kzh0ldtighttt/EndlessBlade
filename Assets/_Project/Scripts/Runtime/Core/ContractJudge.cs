using System;

/// <summary>납품 거절 사유(여럿 겹침).</summary>
[Flags]
public enum Refusal { None = 0, WrongDesign = 1, LowGrind = 2, LowQuench = 4 }

/// <summary>제출한 실제 검: 도안, 재련 세션의 연마율(%, 화면 표시와 같은 반올림)·담금질 횟수, 조립된 가드·손잡이 콘셉트(없으면 None)·보석 유무.</summary>
public struct SwordFacts
{
    public PartDefinition design;
    public int grindPercent, quenches;
    public PartConcept guard, handle;
    public bool gem;
    public bool Set => guard != PartConcept.None && guard == handle;
}

/// <summary>판정 결과. refusal이 None이 아니면 거절(나머지 0).</summary>
public struct Settlement
{
    public Refusal refusal;
    public bool satisfied;
    public int basePay, grindBonus, quenchBonus, gemPay, fame;
    public int Total => basePay + grindBonus + quenchBonus + gemPay;
}

/// <summary>계약과 제출한 검으로 거절·불만족·만족과 대금·보너스·명성을 정한다(씬과 무관한 순수 로직).</summary>
public static class ContractJudge
{
    public static Settlement Judge(SwordContract c, SwordFacts f)
    {
        var r = new Settlement();
        if (f.design != c.design) r.refusal |= Refusal.WrongDesign;
        if (f.grindPercent < c.minGrind) r.refusal |= Refusal.LowGrind;
        if (f.quenches < c.minQuench) r.refusal |= Refusal.LowQuench;
        if (r.refusal != Refusal.None) return r;
        bool grind = f.grindPercent >= c.needGrind, quench = f.quenches >= c.needQuench;
        r.satisfied = grind && quench;
        r.basePay = r.satisfied ? c.basePrice : (int)Math.Round(c.basePrice * c.unsatisfiedRate, MidpointRounding.AwayFromZero);
        r.grindBonus = grind ? c.grindBonus : 0;
        r.quenchBonus = quench ? c.quenchBonus : 0;
        r.gemPay = f.gem ? c.gemPrice : 0;
        r.fame = (r.satisfied ? c.satisfiedFame : c.unsatisfiedFame) + (f.Set ? c.setFame : 0) + (f.gem ? c.gemFame : 0);
        return r;
    }
}
