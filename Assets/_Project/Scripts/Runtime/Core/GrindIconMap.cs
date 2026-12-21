/// <summary>연마도 아이콘: 마스크(칼끝 오른쪽)의 가로줄마다 연마 지도(GrindMap) 길이 칸을 정한다.
/// 마스크에서 칼날이 차지한 가장 왼쪽 열 = 칼날 뿌리(bladeStart), 가장 오른쪽 열 = 칼끝(1)이고 그 사이는 고르게 나눈다.</summary>
public static class GrindIconMap
{
    /// <param name="alpha">마스크 알파(행 우선, 길이 width × height)</param>
    /// <returns>열마다 칸 번호(칼날이 없는 열 = -1)</returns>
    public static int[] Columns(byte[] alpha, int width, int height, float bladeStart, int bins)
    {
        var columns = new int[width];
        int first = -1, last = -1;
        for (int x = 0; x < width; x++)
        {
            columns[x] = -1;
            for (int y = 0; y < height; y++)
                if (alpha[y * width + x] > 0) { if (first < 0) first = x; last = x; break; }
        }
        if (first < 0 || bins <= 0) return columns;
        float span = last - first + 1;
        for (int x = first; x <= last; x++)
        {
            float t = bladeStart + (x - first + 0.5f) / span * (1f - bladeStart);
            int b = (int)(t * bins);
            columns[x] = b < 0 ? 0 : b >= bins ? bins - 1 : b;
        }
        return columns;
    }
}
