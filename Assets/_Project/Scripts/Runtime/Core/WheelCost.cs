using System;

/// <summary>숫돌 확장 비용(G): 넓힐수록 기하급수로 비싸진다. 최소 폭에서 w까지의 누적 비용 C(w) = total·(2^((w−min)/doubling) − 1) / (2^((max−min)/doubling) − 1)
/// (최대 폭까지 = total). 한 번의 확정 비용 = ⌈C(To)⌉ − ⌈C(From)⌉이라 나눠 넓혀도 합이 같다. 축소·같은 폭은 0, 환불 없음.</summary>
public static class WheelCost
{
    public static float Cumulative(float width, float min, float max, float total, float doubling)
    {
        if (max <= min || doubling <= 0f) return 0f;
        float t = Math.Max(0f, Math.Min(width, max) - min);
        double full = Math.Pow(2.0, (max - min) / doubling) - 1.0;
        return (float)Math.Min(total, total * (Math.Pow(2.0, t / doubling) - 1.0) / full);
    }

    public static int Of(WheelWidthChange change, float min, float max, float total, float doubling)
    {
        if (change.Grown <= 0f) return 0;
        return Ceil(Cumulative(change.To, min, max, total, doubling)) - Ceil(Cumulative(change.From, min, max, total, doubling));
    }

    static int Ceil(float v) => (int)Math.Ceiling(v - 1e-3f);   // 부동소수 잡음으로 1G 더 붙지 않게
}
