using System;
using UnityEngine;

public enum WalkSide { Front, Back, Left, Right }

/// <summary>8방향(대각선 포함) 무작위 걷기 계산(씬과 무관한 순수 로직). 그림은 앞·뒤·좌·우 4종 중 가장 가까운 쪽.</summary>
public static class WalkPlan
{
    const float Diagonal = 0.70710678f;
    static readonly Vector2[] Axes =
    {
        Vector2.up, Vector2.down, Vector2.left, Vector2.right,
        new Vector2(Diagonal, Diagonal), new Vector2(-Diagonal, Diagonal), new Vector2(Diagonal, -Diagonal), new Vector2(-Diagonal, -Diagonal),
    };

    /// <summary>at에서 8방향을 무작위 순서로 보고, 구역(가운데 0, ±half) 안이면서 clear(길이 막히지 않음)인 첫 도착점을 고른다. 모두 안 되면 false.</summary>
    public static bool TryNext(Vector2 at, Vector2 half, float distance, System.Random rng, Func<Vector2, bool> clear, out Vector2 to)
    {
        for (int tried = 0; tried != 255;)
        {
            int i = rng.Next(Axes.Length);
            if ((tried & 1 << i) != 0) continue;
            tried |= 1 << i;
            to = at + Axes[i] * distance;
            if (Mathf.Abs(to.x) <= half.x && Mathf.Abs(to.y) <= half.y && clear(to)) return true;
        }
        to = at;
        return false;
    }

    /// <summary>toViewer 쪽에서 볼 때 move가 앞(다가옴)·뒤·왼쪽·오른쪽 중 어디로 가는지.</summary>
    public static WalkSide SideSeen(Vector2 move, Vector2 toViewer)
    {
        float near = Vector2.Dot(move, toViewer), right = Vector2.Dot(move, new Vector2(-toViewer.y, toViewer.x));
        if (Mathf.Abs(near) >= Mathf.Abs(right)) return near >= 0f ? WalkSide.Front : WalkSide.Back;
        return right >= 0f ? WalkSide.Right : WalkSide.Left;
    }

    /// <summary>걷는 도중 다시 볼 때: 지금 그림(current)을 앞뒤·옆 경계(45°)에서 keepDegrees 더 넘어갈 때까지 유지한다(경계에서 그림·판이 깜빡이지 않게).
    /// 앞뒤 그림은 판이 걷는 방향, 옆 그림은 판이 걷는 방향과 나란하므로 보는 쪽과 판 면 사이 각은 늘 45° - keepDegrees 이상이다.</summary>
    public static WalkSide SideSeen(Vector2 move, Vector2 toViewer, WalkSide current, float keepDegrees)
    {
        float near = Vector2.Dot(move, toViewer), right = Vector2.Dot(move, new Vector2(-toViewer.y, toViewer.x));
        float across = Mathf.Atan2(Mathf.Abs(right), Mathf.Abs(near)) * Mathf.Rad2Deg;   // 0 = 다가오거나 멀어짐, 90 = 옆으로
        bool sideways = current == WalkSide.Left || current == WalkSide.Right ? across > 45f - keepDegrees : across > 45f + keepDegrees;
        if (sideways) return right >= 0f ? WalkSide.Right : WalkSide.Left;
        return near >= 0f ? WalkSide.Front : WalkSide.Back;
    }

    /// <summary>side 그림으로 걸을 때 판 앞면이 향할 수평 방향(단위). 앞·뒤 = 걷는 방향(뒤로 걸으면 보는 쪽엔 뒷면), 좌·우 = 걷는 방향에 수직인 보는 쪽.</summary>
    public static Vector2 FrontFacing(Vector2 move, Vector2 toViewer, WalkSide side)
    {
        if (side == WalkSide.Front || side == WalkSide.Back) return move.normalized;
        var across = new Vector2(-move.y, move.x).normalized;
        return Vector2.Dot(across, toViewer) >= 0f ? across : -across;
    }
}
