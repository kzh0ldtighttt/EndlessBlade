using UnityEngine;

/// <summary>빈손이 쉬는 동안의 아주 느린 손목 움직임(-1~1). 주기 비율이 무리수인 두 파를 섞어 같은 모양이 그대로 반복되지 않는다.</summary>
public static class IdleSway
{
    const float Tau = 2f * Mathf.PI;

    /// <param name="cycles">지난 주기 수(시간 / 주기)</param>
    /// <returns>x = 오르내림, y = 앞뒤 기울기, z = 옆 기울기</returns>
    public static Vector3 At(float cycles) => new Vector3(
        Wave(cycles, 0f),
        Wave(cycles, 0.21f),
        Wave(cycles * 0.73f, 0.4f));

    static float Wave(float cycles, float phase) =>
        0.75f * Mathf.Sin((cycles + phase) * Tau) + 0.25f * Mathf.Sin((cycles * 0.618f + phase) * Tau);
}
