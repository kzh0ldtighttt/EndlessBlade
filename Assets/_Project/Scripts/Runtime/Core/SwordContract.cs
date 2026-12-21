using UnityEngine;

/// <summary>수주 계약 하나: 요구 칼날 도안, 연마율·담금질의 최저(미만이면 납품 거절)·요구(도달하면 만족·보너스) 조건, 대금·보너스·명성.</summary>
[CreateAssetMenu(menuName = "EndlessBlade/Sword Contract", fileName = "Contract")]
public class SwordContract : ScriptableObject
{
    [Tooltip("요구 칼날 도안(광석의 도안 = 칼날 파츠)")]
    public PartDefinition design;
    [Tooltip("연마율 최저(%). 미만이면 납품 거절")]
    [Range(0, 100)] public int minGrind = 30;
    [Tooltip("연마율 요구(%). 도달하면 연마 보너스")]
    [Range(0, 100)] public int needGrind = 80;
    [Tooltip("담금질 최저 횟수. 미만이면 납품 거절")]
    [Min(0)] public int minQuench = 1;
    [Tooltip("담금질 요구 횟수. 도달하면 담금질 보너스")]
    [Min(0)] public int needQuench = 3;
    [Tooltip("기본 판매 대금(G, 만족 정산)")]
    [Min(0)] public int basePrice = 100;
    [Tooltip("불만족 정산(최저 이상·요구 미만)일 때 기본 대금 배율")]
    [Range(0f, 1f)] public float unsatisfiedRate = 0.7f;
    [Min(0)] public int satisfiedFame = 2;
    [Min(0)] public int unsatisfiedFame = 0;
    [Tooltip("연마율 요구 도달 보너스(G)")]
    [Min(0)] public int grindBonus = 30;
    [Tooltip("담금질 요구 도달 보너스(G)")]
    [Min(0)] public int quenchBonus = 30;
    [Tooltip("가드·손잡이 콘셉트 일치 명성")]
    [Min(0)] public int setFame = 1;
    [Tooltip("보석이 붙어 있을 때 추가 대금(G)과 명성")]
    [Min(0)] public int gemPrice = 40;
    [Min(0)] public int gemFame = 1;

    void OnValidate()
    {
        needGrind = Mathf.Max(minGrind, needGrind);
        needQuench = Mathf.Max(minQuench, needQuench);
    }
}
