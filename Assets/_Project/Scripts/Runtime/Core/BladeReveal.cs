using UnityEngine;

/// <summary>원석 → 칼날 외형 전환의 칼날 시작 형태. 원석 표면 밖(또는 gap보다 가까이)으로 나온 칼날 꼭짓점을
/// 가장 가까운 원석 꼭짓점의 법선 방향으로 원석 안쪽 gap 위치까지 넣는다. 처음엔 칼날이 원석에 완전히 가려져 튀지 않고,
/// 두 표면 사이가 항상 gap 이상 떨어져 깊이 겹침(깜빡임)이 없다. 좌표계는 모두 같아야 한다(균일 스케일).</summary>
public static class BladeReveal
{
    public static Vector3[] InsideStart(Vector3[] blade, Vector3[] rock, Vector3[] rockNormals, float gap)
    {
        var start = new Vector3[blade.Length];
        for (int i = 0; i < blade.Length; i++)
        {
            var p = blade[i];
            int nearest = 0;
            float nearestSq = float.PositiveInfinity;
            for (int j = 0; j < rock.Length; j++)
            {
                float d = (rock[j] - p).sqrMagnitude;
                if (d >= nearestSq) continue;
                nearestSq = d;
                nearest = j;
            }
            var n = rockNormals[nearest];
            float outside = Vector3.Dot(p - rock[nearest], n);   // > 0 = 원석 밖
            start[i] = outside > -gap ? p - n * (outside + gap) : p;
        }
        return start;
    }
}
