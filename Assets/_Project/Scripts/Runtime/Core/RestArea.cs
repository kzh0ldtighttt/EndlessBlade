using UnityEngine;

/// <summary>상판(가운데 원점, 반폭 half)에 놓은 물건이 굴러떨어지지 않는지 본다(순수 로직).</summary>
public static class RestArea
{
    const int Across = 5, Along = 9;
    /// <summary>바닥 면적 가운데 상판이 받쳐야 하는 비율.</summary>
    public const float Needed = 0.6f;

    /// <param name="size">물건이 차지하는 크기(물건 로컬 x, z)</param>
    /// <param name="at">상판 기준 물건 원점(x, z)</param>
    /// <param name="yaw">상판 기준 수평 각도(도)</param>
    /// <returns>물건 가운데가 상판 안에 있고 바닥 면적의 Needed 이상이 받쳐짐</returns>
    public static bool Stable(Vector2 half, Rect size, Vector2 at, float yaw)
    {
        if (!Inside(half, Point(size.center, at, yaw))) return false;
        int held = 0;
        for (int i = 0; i < Across; i++)
            for (int k = 0; k < Along; k++)
                if (Inside(half, Point(new Vector2(size.xMin + size.width * (i + 0.5f) / Across, size.yMin + size.height * (k + 0.5f) / Along), at, yaw))) held++;
        return held >= Needed * Across * Along;
    }

    static Vector2 Point(Vector2 local, Vector2 at, float yaw)
    {
        var p = Quaternion.Euler(0f, yaw, 0f) * new Vector3(local.x, 0f, local.y);
        return at + new Vector2(p.x, p.z);
    }

    static bool Inside(Vector2 half, Vector2 p) => Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y;
}
