using System;
using UnityEngine;

/// <summary>수리 의뢰 한 종류의 난이도·작업량·완료 조건·보수. 값 형식이라 뽑거나 수락한 뒤 데이터를 바꿔도 그 의뢰는 그대로다.</summary>
[Serializable]
public struct RepairJob
{
    [Tooltip("의뢰 글(번역 표 key)")]
    public string requestKey;
    [Tooltip("난이도 봉랍 수(난이도는 이것으로만 보임)")]
    [Range(1, 3)] public int seals;
    [Tooltip("재가열 뒤 모루에서 칠 타수(0 = 단조 없음). 담금질이 있을 때만 쓰임")]
    [Min(0)] public int hits;
    [Tooltip("다시 할 담금질 횟수(0 = 담금질 없음). 다 해야 연마할 수 있음")]
    [Min(0)] public int quenches;
    [Tooltip("맡길 때 연마율(%)과 돌려줄 때 최소 연마율(%)")]
    [Range(0, 99)] public int startGrind;
    [Range(1, 100)] public int minGrind;
    [Tooltip("보수(G). 명성은 없음")]
    [Min(0)] public int pay;
    [Tooltip("맡길 검의 가드에 보석이 달려 있음")]
    public bool gem;
}

/// <summary>게시판에 붙는 수리 의뢰들(난이도 순서).</summary>
[CreateAssetMenu(menuName = "EndlessBlade/Repair Terms", fileName = "Repairs")]
public class RepairTerms : ScriptableObject
{
    public RepairJob[] jobs;
    [Tooltip("의뢰 한 장이 특수 검(PartDefinition.signature가 있는 칼날)으로 나올 확률. 나머지는 일반 검. 보석이 달린 의뢰에는 나오지 않음")]
    [Range(0f, 1f)] public float specialChance = 0.25f;
    [Header("맡길 완제품의 파츠(하나씩 뽑음, 조립대 재고와 무관)")]
    public PartDefinition[] guards;
    public PartDefinition[] handles, gems;

    /// <summary>job 의뢰 한 장을 만든다. 맡길 완제품의 파츠는 여기서 한 번만 정한다. 특수 검은 그 칼날에 지정된 가드·손잡이로만 구성한다.</summary>
    public RepairOffer Draw(in RepairJob job, PartDefinition[] blades, System.Random rng)
    {
        PartDefinition Pick(PartDefinition[] from) => from[rng.Next(from.Length)];
        bool special = !job.gem && rng.NextDouble() < specialChance;   // 전용 가드에는 보석 자리가 없음
        var pool = Array.FindAll(blades, b => b.IsSpecial == special);
        var sword = new SwordLoadout { blade = Pick(pool.Length > 0 ? pool : blades) };
        PartDefinition[] For(PartSlot slot, PartDefinition[] any) => sword.blade.IsSpecial ? Array.FindAll(sword.blade.signature, p => p.slot == slot) : any;
        var guard = Pick(For(PartSlot.Guard, guards));
        sword.Add(guard, sword.blade);
        sword.Add(Pick(For(PartSlot.Handle, handles)), sword.blade);
        if (job.gem) sword.Add(Pick(gems), guard);
        return new RepairOffer(job, sword);
    }
}

/// <summary>게시판의 의뢰 한 장: 조건과 맡길 완제품(양피지 미리보기와 받침에 놓이는 검이 같은 구성을 씀).</summary>
public sealed class RepairOffer
{
    public readonly RepairJob job;
    public readonly SwordLoadout sword;

    public RepairOffer(RepairJob job, SwordLoadout sword) { this.job = job; this.sword = sword; }

    public TradeNeed Need => new TradeNeed { design = sword.blade, minGrind = job.minGrind, minQuench = job.quenches, pay = job.pay };
}
