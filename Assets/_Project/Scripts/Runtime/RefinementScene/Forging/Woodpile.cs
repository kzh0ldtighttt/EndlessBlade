using UnityEngine;

/// <summary>장작 보관대의 재고. 집으면 하나 줄고 되돌리면 하나 늘며, 남은 수만큼 아래부터 보인다(보관대는 늘 보임). 집는 자세(pick)는 맨 위 장작과 똑같다. 상점에서 산 장작은 창구에 나오므로(ShopDelivery) 들고 와 쌓는다.</summary>
public class Woodpile : MonoBehaviour
{
    [Tooltip("더미의 장작 모델(아래부터 쌓인 순서)")]
    [SerializeField] GameObject[] logs;
    [Tooltip("장작을 집고 되돌리는 자세(LogCarry와 같은 것)")]
    [SerializeField] Transform pick;
    [Tooltip("시작할 때 있는 장작 수(화로 안의 장작과 별개)")]
    [SerializeField, Min(0)] int start = 10;
    [Tooltip("가질 수 있는 장작 수(보관대 + 창구·바닥·손). 모델 수보다 많지 않게")]
    [SerializeField, Min(1)] int max = 20;

    [Tooltip("손과 장작이 받침대 옆기둥에 닿지 않고 위로 드나드는 높이(보관대 바닥 기준 m, 기둥 꼭대기보다 높게)")]
    [SerializeField, Min(0f)] float clearHeight = 0.88f;

    public int Count { get; private set; }
    public int Max => max;
    /// <summary>손이 닿는지 재는 점: 더미가 낮아져도 꼭대기 높이로 잰다(남은 수에 따라 못 집는 일이 없게).</summary>
    public Vector3 ReachPoint => logs[logs.Length - 1].transform.position;

    /// <summary>받침대 위로 완전히 빠져나온 높이(월드 y). 열린 쪽이 위라, 층과 상관없이 위로 드나든다.</summary>
    public float ClearHeight => transform.position.y + clearHeight;

    void Awake()
    {
        Count = Mathf.Min(start, max);
        Show();
    }

    /// <summary>맨 위 하나를 집는다(pick은 그 장작 자리에 남음). 비었으면 false.</summary>
    public bool Take()
    {
        if (Count == 0) return false;
        Aim(Count - 1);
        Count--;
        Show();
        return true;
    }

    /// <summary>집으러 가기 전에 pick을 맨 위 장작 자리로 옮긴다(재고는 그대로).</summary>
    public void AimTop() => Aim(Count - 1);

    /// <summary>되돌릴 빈 자리로 pick을 옮긴다(내려놓기 시작할 때).</summary>
    public void AimFree() => Aim(Mathf.Min(Count, logs.Length - 1));

    /// <summary>들고 있던 장작을 되돌린다(집은 것이라 가득이어도 받음). rotation = 놓은 각도 그대로.</summary>
    public void Put(Quaternion rotation)
    {
        logs[Mathf.Min(Count, logs.Length - 1)].transform.rotation = rotation;
        Count++;
        Show();
    }

    void Aim(int index)
    {
        var at = logs[index].transform;
        pick.SetPositionAndRotation(at.position, at.rotation);
    }

    void Show()
    {
        for (int i = 0; i < logs.Length; i++) logs[i].SetActive(i < Count);
    }
}
