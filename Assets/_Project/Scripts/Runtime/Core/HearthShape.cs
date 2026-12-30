using System;
using UnityEngine;

/// <summary>화구 안쪽 치수(화구 기준점의 m, +z = 정면 입구, y = 위)와, 장작이 어디에 얼마나 파고드는지의 계산. 던지는 길을 고를 때 쓴다(순수 로직).</summary>
[Serializable]
public struct HearthShape
{
    [Tooltip("옆벽·뒷벽 안쪽 면(x, z)")]
    public Rect inside;
    [Tooltip("장작 받침 높이")]
    public float floor;
    [Tooltip("입구 턱: 받침이 끝나는 앞뒤 자리(z)와 윗면 높이(y)")]
    public float lipZ, lipHeight;
    [Tooltip("양 옆벽 투입구: 가운데(z), 폭, 아래·위 높이(y)")]
    public float portZ, portWidth, portBottom, portTop;

    const float Slack = 0.015f;   // 장작끼리 얹힌 기울기 때문에 끝이 살짝 낮은 것까지는 닿음으로 보지 않음

    /// <summary>길이 length, 반지름 radius인 장작(pose, 길이 = z)이 벽·턱·바닥에 파고든 깊이의 최댓값(m). 0 = 닿지 않음.</summary>
    public float Overlap(Pose pose, float length, float radius)
    {
        float most = 0f;
        for (int i = -2; i <= 2; i++) most = Mathf.Max(most, At(pose.position + pose.rotation * Vector3.forward * (length * 0.25f * i), radius));
        return Mathf.Max(0f, most - Slack);
    }

    float At(Vector3 p, float radius)
    {
        if (p.x < inside.xMin || p.x > inside.xMax)   // 옆벽 두께와 그 바깥: 투입구 안이어야 함
            return Mathf.Max(portBottom + radius - p.y, p.y + radius - portTop, Mathf.Abs(p.z - portZ) + radius - portWidth * 0.5f);
        return Mathf.Max((p.z > lipZ ? lipHeight : floor) + radius - p.y, inside.yMin + radius - p.z);
    }
}
