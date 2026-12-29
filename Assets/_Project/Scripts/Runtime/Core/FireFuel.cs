using UnityEngine;

/// <summary>화로에 남은 연료. 장작을 넣으면 기존 잔량에 더하고, 시간이 지나면 줄어든다. 불꽃 세기와 가열 빠르기는 둘 다 이 잔량 하나에서 나온다(씬과 무관한 순수 로직).</summary>
[System.Serializable]
public class FireFuel
{
    [Tooltip("장작 1개가 채우는 연료량")]
    [SerializeField, Min(0.1f)] float perLog = 60f;
    [Tooltip("1초에 줄어드는 연료량. 장작 1개가 타는 시간(초) = 장작 1개 연료량 / 이 값")]
    [SerializeField, Min(0f)] float burnPerSecond = 1f;
    [Tooltip("화로에 들어가는 장작 수(가득)")]
    [SerializeField, Min(1)] int maxLogs = 10;
    [Tooltip("가열이 가장 빨라지는 장작 수. 더 넣어도 빨라지지 않고 밝기와 타는 시간만 늘어남")]
    [SerializeField, Min(1)] int fullHeatLogs = 5;
    [Tooltip("시작할 때 들어 있는 장작 수")]
    [SerializeField, Min(0)] int startLogs = 5;
    [Tooltip("남은 연료(가로 0 = 바닥, 1 = 가득) → 불꽃 세기(0~1). 바닥나면 곡선과 상관없이 0")]
    [SerializeField] AnimationCurve flame = new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 1.2f), new Keyframe(0.5f, 0.75f, 1.2f, 0.5f), new Keyframe(1f, 1f, 0.5f, 0f));
    [Tooltip("남은 연료(가로 0 = 바닥, 1 = 가열이 가장 빨라지는 장작 수) → 가열 빠르기 배율(1 = 화로의 원래 가열 시간). 바닥나면 곡선과 상관없이 0")]
    [SerializeField] AnimationCurve heat = AnimationCurve.Linear(0f, 0.3f, 1f, 1f);

    public FireFuel() { }

    public FireFuel(float perLog, float burnPerSecond, int maxLogs, int startLogs, int fullHeatLogs = 5)
    {
        this.perLog = perLog;
        this.burnPerSecond = burnPerSecond;
        this.maxLogs = maxLogs;
        this.startLogs = startLogs;
        this.fullHeatLogs = fullHeatLogs;
    }

    float Capacity => perLog * maxLogs;
    /// <summary>남은 연료량.</summary>
    public float Left { get; private set; }
    /// <summary>남은 연료를 장작 수로(소수 = 타고 있는 장작의 남은 정도).</summary>
    public float Logs => Left / perLog;
    public bool Burning => Left > 0f;
    /// <summary>장작 1개가 버려지는 양 없이 다 들어갈 자리가 있음.</summary>
    public bool CanAdd => Fits(1);
    /// <summary>장작 logs개를 더 넣어도 가득의 share(0~1)를 넘지 않음.</summary>
    public bool Fits(int logs, float share = 1f) => Left + perLog * logs <= Capacity * share + 0.001f;
    /// <summary>가득에 견준 남은 연료(0~1). 불 색을 정한다.</summary>
    public float Fill01 => Left / Capacity;
    public float Flame => Burning ? Mathf.Clamp01(flame.Evaluate(Left / Capacity)) : 0f;
    public float HeatRate => Burning ? Mathf.Max(0f, heat.Evaluate(Mathf.Min(1f, Left / (perLog * fullHeatLogs)))) : 0f;

    public void Fill() => Left = perLog * Mathf.Min(startLogs, maxLogs);

    public bool Add()
    {
        if (!CanAdd) return false;
        Left = Mathf.Min(Capacity, Left + perLog);
        return true;
    }

    public void Burn(float seconds) => Left = Mathf.Max(0f, Left - burnPerSecond * seconds);
}
