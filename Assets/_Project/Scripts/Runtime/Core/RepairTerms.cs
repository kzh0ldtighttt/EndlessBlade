using System;
using UnityEngine;

/// <summary>수리 의뢰 한 종류의 난이도·작업량·완료 조건·보수. 값 형식이라 뽑거나 수락한 뒤 데이터를 바꿔도 그 의뢰는 그대로다.</summary>
[Serializable]
public struct RepairJob
{
    [Tooltip("난이도 이름과 의뢰 글(번역 표 key)")]
    public string gradeKey, requestKey;
    [Tooltip("난이도 봉랍 수")]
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
}

/// <summary>게시판에 붙는 수리 의뢰들(난이도 순서).</summary>
[CreateAssetMenu(menuName = "EndlessBlade/Repair Terms", fileName = "Repairs")]
public class RepairTerms : ScriptableObject
{
    public RepairJob[] jobs;
}

/// <summary>게시판의 의뢰 한 장: 조건과 맡길 칼날.</summary>
public sealed class RepairOffer
{
    public readonly RepairJob job;
    public readonly PartDefinition blade;

    public RepairOffer(RepairJob job, PartDefinition blade) { this.job = job; this.blade = blade; }

    public TradeNeed Need => new TradeNeed { design = blade, minGrind = job.minGrind, minQuench = job.quenches, pay = job.pay };
}
