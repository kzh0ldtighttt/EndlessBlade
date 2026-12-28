using System;
using UnityEngine;

/// <summary>조립대 트레이에서 쓰면 줄어드는 파츠의 가격·재고(여기 없는 파츠는 무한 공급).</summary>
[CreateAssetMenu(menuName = "EndlessBlade/Part Supply", fileName = "PartSupply")]
public class SupplyTable : ScriptableObject
{
    [Serializable]
    public struct Item
    {
        public PartDefinition part;
        [Tooltip("조수가 채우거나 상점에서 살 때 하나 값(G)")]
        [Min(0)] public int price;
        [Tooltip("처음 재고와 최대 재고(상점 구매 한도, 조수는 빈 것만 하나씩)")]
        [Min(0)] public int start;
        [Min(1)] public int max;
    }

    public Item[] items;
}
