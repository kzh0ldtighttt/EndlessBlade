using System.Collections;
using UnityEngine;

/// <summary>Transform을 목표 포즈로 부드럽게(위로 볼록한 호) 옮기는 코루틴. carried가 있으면 grip 위치를 따라오며 carriedTo 자세로 함께 돈다.</summary>
public static class PoseTween
{
    /// <summary>둘레가 막힌 자리를 위로 드나드는 길: from에서 to까지, 막힌 쪽(above의 바로 아래)에서는 수직으로 움직이며 above 가까이를 지나 부드럽게 휜다. s = 0~1.</summary>
    public static Vector3 Over(Vector3 from, Vector3 to, Vector3 above, float s)
    {
        float r = 1f - s;
        return from * (r * r * r) + above * (3f * s * r) + to * (s * s * s);
    }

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
}
