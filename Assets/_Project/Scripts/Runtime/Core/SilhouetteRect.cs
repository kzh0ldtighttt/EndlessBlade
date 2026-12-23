using UnityEngine;

/// <summary>마스크에서 그림이 실제로 차지한 영역(투명 여백 제외)을 uv(0~1) 사각형으로 구한다. 여백이 제각각인 아이콘을 같은 길이로 보여 줄 때 쓴다.</summary>
public static class SilhouetteRect
{
    /// <param name="pixels">행 우선(아래 줄부터), 길이 width × height</param>
    /// <returns>그림이 없으면 전체(0,0,1,1)</returns>
    public static Rect Of(Color32[] pixels, int width, int height, byte threshold = 8)
    {
        int x0 = width, x1 = -1, y0 = height, y1 = -1;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a < threshold) continue;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }
        if (x1 < 0) return new Rect(0f, 0f, 1f, 1f);
        return new Rect((float)x0 / width, (float)y0 / height, (x1 - x0 + 1f) / width, (y1 - y0 + 1f) / height);
    }

    /// <summary>그림 영역 area를 크기가 정해진 칸 가운데에 원본 비율로 꽉 채우는 uv. 남는 쪽은 0~1을 벗어나므로 텍스처는 Clamp이고 가장자리가 투명해야 한다.</summary>
    /// <param name="boxAspect">칸의 높이 / 너비</param>
    public static Rect Fit(Rect area, int width, int height, float boxAspect)
    {
        float w = Mathf.Max(area.width * width, area.height * height / boxAspect);   // 칸 너비에 담길 픽셀 수
        var size = new Vector2(w / width, w * boxAspect / height);
        return new Rect(area.center - size * 0.5f, size);
    }
}
