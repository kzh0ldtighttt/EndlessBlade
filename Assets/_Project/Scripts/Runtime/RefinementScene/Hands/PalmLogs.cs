using System.Collections.Generic;
using UnityEngine;

/// <summary>손에 든 장작들과 왼손바닥 위 배치: 아래 줄에 셋을 나란히, 그 골 위에 둘. 길이는 몸의 좌우 방향이다.</summary>
public sealed class PalmLogs
{
    public const int Max = 5;

    static readonly Vector2[] Spots = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0.5f, 1f), new Vector2(-0.5f, 1f) };   // 앞뒤(지름), 층
    const float RowRise = 1.732f;   // 골에 얹힌 줄의 높이(반지름)

    readonly List<Transform> _logs = new List<Transform>();
    readonly Quaternion[] _turns = new Quaternion[Max];   // 손바닥 기준 장작 회전

    public int Count => _logs.Count;
    /// <summary>마지막에 든(맨 위) 장작. 없으면 null.</summary>
    public Transform Top => _logs.Count > 0 ? _logs[_logs.Count - 1] : null;

    public void Add(Transform log) => _logs.Add(log);
    public void RemoveTop() => _logs.RemoveAt(_logs.Count - 1);
    public void Turn(int i, Quaternion onPalm) => _turns[i] = onPalm;

    /// <summary>손바닥 위 i번째 장작의 자세(원점 = 장작 가운데).</summary>
    public Pose Slot(int i, Pose palm, float radius) =>
        new Pose(palm.position + palm.rotation * new Vector3(0f, radius * (1f + Spots[i].y * RowRise), Spots[i].x * 2f * radius), palm.rotation * _turns[i]);

    /// <summary>손바닥을 따라 모두 옮긴다(except = 오른손이 옮기는 중인 것).</summary>
    public void Follow(Pose palm, float radius, Transform except)
    {
        for (int i = 0; i < _logs.Count; i++)
        {
            if (_logs[i] == except) continue;
            var at = Slot(i, palm, radius);
            _logs[i].SetPositionAndRotation(at.position, at.rotation);
        }
    }
}
