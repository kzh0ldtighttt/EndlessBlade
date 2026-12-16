using System;
using UnityEngine;

public enum WalkSide { Front, Back, Left, Right }

/// <summary>네 방향 무작위 걷기 계산(씬과 무관한 순수 로직).</summary>
public static class WalkPlan
{
    static readonly Vector2[] Axes = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

    /// <summary>at에서 앞·뒤·좌·우를 무작위 순서로 보고, 구역(가운데 0, ±half) 안이면서 clear(길이 막히지 않음)인 첫 도착점을 고른다. 모두 안 되면 false.</summary>
    public static bool TryNext(Vector2 at, Vector2 half, float distance, System.Random rng, Func<Vector2, bool> clear, out Vector2 to)
    {
        for (int tried = 0; tried != 15;)
        {
            int i = rng.Next(4);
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
}
