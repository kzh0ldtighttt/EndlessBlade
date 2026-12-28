using System.Collections;
using UnityEngine;

/// <summary>Transform을 목표 포즈로 부드럽게 옮기거나(위로 볼록한 호) 떨어뜨리는(Fall) 코루틴. carried가 있으면 grip 위치를 따라오며 carriedTo 자세로 함께 돈다.</summary>
public static class PoseTween
{
    public static IEnumerator Move(Transform t, Vector3 toPos, Quaternion toRot, float seconds, float arc,
        Transform carried = null, Transform grip = null, Quaternion carriedTo = default, OreView clearOre = null, float floor = 0f)
    {
        Vector3 fromPos = t.position;
        Quaternion fromRot = t.rotation;
        Quaternion carriedFrom = carried ? carried.rotation : Quaternion.identity;
        for (float k = 0f; ;)
        {
            k = Mathf.Min(1f, k + Time.deltaTime / Mathf.Max(0.01f, seconds));
            float s = k * k * (3f - 2f * k);
            t.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, s) + Vector3.up * (arc * 4f * s * (1f - s)), Quaternion.Slerp(fromRot, toRot, s));
            if (clearOre) t.position += Vector3.up * Mathf.Max(0f, floor - clearOre.WorldBottom);
            if (carried) carried.SetPositionAndRotation(grip.position, Quaternion.Slerp(carriedFrom, carriedTo, s));
            if (k >= 1f) yield break;
            yield return null;
        }
    }

    /// <summary>놓은 물건이 떨어지는 길의 k(0~1) 지점: 풀린 직후 앞으로 밀리다 점점 느려지고, 아래로는 점점 빨라진다.</summary>
    public static Vector3 FallPoint(Vector3 from, Vector3 to, float k)
    {
        var p = Vector3.Lerp(from, to, k * (1.5f - 0.5f * k));
        p.y = Mathf.Lerp(from.y, to.y, k * k);
        return p;
    }

    /// <summary>놓은 물건이 높이만큼의 자유 낙하 시간 동안 toPos로 떨어짐.</summary>
    public static IEnumerator Fall(Transform t, Vector3 toPos, Quaternion toRot)
    {
        var fromPos = t.position;
        var fromRot = t.rotation;
        float seconds = Mathf.Sqrt(2f * Mathf.Max(0.02f, fromPos.y - toPos.y) / 9.81f);
        for (float k = 0f; k < 1f;)
        {
            k = Mathf.Min(1f, k + Time.deltaTime / seconds);
            t.SetPositionAndRotation(FallPoint(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
            if (k < 1f) yield return null;
        }
    }
}
