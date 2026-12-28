using UnityEngine;

/// <summary>장작 더미의 재고. 집으면 하나 줄고 되돌리거나 상점에서 사면 하나 늘며, 남은 수만큼 아래부터 보인다. 집는 자세(pick)는 맨 위 장작을 따라간다.</summary>
public class Woodpile : MonoBehaviour
{
    [Tooltip("더미의 장작 모델(아래부터 쌓인 순서)")]
    [SerializeField] GameObject[] logs;
    [Tooltip("장작을 집고 되돌리는 자세(LogCarry와 같은 것)")]
    [SerializeField] Transform pick;
    [Tooltip("맨 위 장작에서 집는 자세까지 띄우는 높이(m)")]
    [SerializeField, Min(0f)] float pickLift = 0.03f;
    [Tooltip("시작할 때 있는 장작 수(화로 안의 장작과 별개)")]
    [SerializeField, Min(0)] int start = 10;
    [Tooltip("쌓아 둘 수 있는 수. 들고 있던 장작을 되돌릴 자리가 남게 모델 수보다 1 작게")]
    [SerializeField, Min(1)] int max = 20;

    public int Count { get; private set; }
    public int Max => max;
    /// <summary>손이 닿는지 재는 점: 더미가 낮아져도 꼭대기 높이로 잰다(남은 수에 따라 못 집는 일이 없게).</summary>
    public Vector3 ReachPoint => logs[logs.Length - 1].transform.position;

    void Awake()
    {
        Count = Mathf.Min(start, max);
        Show();
    }

    /// <summary>사 온 장작 하나를 쌓는다. 가득이면 그대로 두고 false.</summary>
    public bool Add()
    {
        if (Count >= max) return false;
        Put();
        return true;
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

    /// <summary>되돌릴 빈 자리로 pick을 옮긴다(내려놓기 시작할 때).</summary>
    public void AimFree() => Aim(Mathf.Min(Count, logs.Length - 1));

    /// <summary>들고 있던 장작을 되돌린다(집은 것이라 가득이어도 받음).</summary>
    public void Put()
    {
        Count++;
        Show();
    }

    void Aim(int index)
    {
        var at = logs[index].transform;
        pick.SetPositionAndRotation(at.position + Vector3.up * pickLift, Quaternion.LookRotation(at.forward));
    }

    void Show()
    {
        for (int i = 0; i < logs.Length; i++) logs[i].SetActive(i < Count);
    }
}
