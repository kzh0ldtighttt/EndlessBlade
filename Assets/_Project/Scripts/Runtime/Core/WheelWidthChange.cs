/// <summary>숫돌 폭 확정 한 번(m): 확정 직전 폭(From)과 확정할 폭(To). 비용은 WheelCost(넓힌 쪽만).</summary>
public readonly struct WheelWidthChange
{
    public readonly float From, To;

    public WheelWidthChange(float from, float to)
    {
        From = from;
        To = to;
    }

    /// <summary>폭이 바뀜(1μm 이상).</summary>
    public bool Changed => System.Math.Abs(To - From) > 1e-6f;
    /// <summary>실제로 늘어난 길이(m, 줄였으면 0).</summary>
    public float Grown => System.Math.Max(0f, To - From);
}
