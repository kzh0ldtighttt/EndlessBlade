using UnityEngine;

/// <summary>담금질 기름이 더러워진 정도(순수 로직). 칼날이 아니라 통에 쌓이는 횟수이고, 다 쓰면 갈 때까지 담글 수 없다. 칼날마다 정해진 담금질 횟수(ForgingSession)와는 별개다.</summary>
[System.Serializable]
public class OilWear
{
    [Tooltip("기름을 갈기 전까지 담금질할 수 있는 횟수")]
    [SerializeField, Min(1)] int maxDips = 10;

    public OilWear() { }
    public OilWear(int maxDips) => this.maxDips = maxDips;

    /// <summary>기름을 간 뒤 담금질한 횟수.</summary>
    public int Dips { get; private set; }
    /// <summary>한 번이라도 써서 갈 수 있음.</summary>
    public bool Used => Dips > 0;
    /// <summary>다 써서 갈기 전에는 담글 수 없음.</summary>
    public bool Spent => Dips >= maxDips;
    /// <summary>더러워진 정도(0 = 새 기름, 1 = 다 씀).</summary>
    public float Dirt => Mathf.Clamp01((float)Dips / maxDips);

    public void Dip() => Dips = Mathf.Min(maxDips, Dips + 1);
    public void Change() => Dips = 0;
}
