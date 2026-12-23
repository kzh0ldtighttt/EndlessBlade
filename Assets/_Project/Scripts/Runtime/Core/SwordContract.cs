using UnityEngine;

/// <summary>수주 조건(모든 주문 공용, 플레이 중 바뀌지 않음): 요구 수치를 뽑는 범위, 대금, 보너스 배율, 명성. 뽑은 결과는 주문마다 SwordOrder가 갖는다.</summary>
[CreateAssetMenu(menuName = "EndlessBlade/Sword Contract", fileName = "Contract")]
public class SwordContract : ScriptableObject
{
    [Header("추첨 범위(양 끝 포함)")]
    [Tooltip("최소 연마율(%). 미만이면 납품 거절")]
    public Vector2Int minGrind = new Vector2Int(30, 60);
    [Tooltip("비공개 만족 목표 = 최소 연마율 + 이만큼(%p). 100%를 넘지 않음")]
    public Vector2Int grindExtra = new Vector2Int(15, 40);
    [Tooltip("연마율을 뽑는 간격(%)")]
    [Min(1)] public int grindStep = 5;
    [Tooltip("최소 담금질 횟수. 미만이면 납품 거절. 재련 세션의 최대 횟수보다 1 작은 값까지만 뽑힘")]
    public Vector2Int minQuench = new Vector2Int(1, 2);
    [Tooltip("비공개 만족 목표 = 최소 담금질 + 이만큼(회). 재련 세션의 최대 횟수를 넘지 않음")]
    public Vector2Int quenchExtra = new Vector2Int(1, 2);

    [Header("대금(G)")]
    [Tooltip("기본 대금. 최소치를 채우면 항상 전액")]
    [Min(0)] public int basePrice = 100;
    [Tooltip("연마 보너스 배율(기본 대금 기준): x = 최소치 이상·만족 목표 미만, y = 만족 목표 도달")]
    public Vector2 grindBonus = new Vector2(0.1f, 0.3f);
    [Tooltip("담금질 보너스 배율(기본 대금 기준): x = 최소치 이상·만족 목표 미만, y = 만족 목표 도달")]
    public Vector2 quenchBonus = new Vector2(0.1f, 0.3f);

    [Header("명성·보석")]
    [Tooltip("두 만족 목표에 모두 도달했을 때")]
    [Min(0)] public int satisfiedFame = 2;
    [Min(0)] public int unsatisfiedFame = 0;
    [Tooltip("가드·손잡이 콘셉트 일치 명성")]
    [Min(0)] public int setFame = 1;
    [Tooltip("보석이 붙어 있을 때 추가 대금(G)과 명성")]
    [Min(0)] public int gemPrice = 40;
    [Min(0)] public int gemFame = 1;
}
