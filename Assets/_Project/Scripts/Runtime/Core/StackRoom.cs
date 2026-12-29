/// <summary>나란한 기둥에 물건을 쌓을 때 다음 것이 올라갈 기둥(순수 로직).</summary>
public static class StackRoom
{
    /// <param name="heights">기둥마다 지금 쌓인 높이(m)</param>
    /// <param name="add">새 물건의 높이(m)</param>
    /// <param name="limit">쌓을 수 있는 높이(m). 빈 기둥에는 넘어도 하나 놓음</param>
    /// <returns>가장 낮은 기둥(같으면 앞쪽). 모두 가득이면 -1</returns>
    public static int Pick(float[] heights, float add, float limit)
    {
        int best = -1;
        for (int i = 0; i < heights.Length; i++)
            if ((heights[i] <= 0f || heights[i] + add <= limit) && (best < 0 || heights[i] < heights[best] - 1e-4f)) best = i;
        return best;
    }
}
