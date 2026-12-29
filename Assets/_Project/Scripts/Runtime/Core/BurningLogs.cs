using System.Collections.Generic;
using UnityEngine;

/// <summary>화로 안 장작 하나하나가 얼마나 탔는지(순수 로직). 남은 연료(장작 수)만 보고 따라가며 연료는 바꾸지 않는다.
/// 먼저 넣은 것부터 다 타 없어지고, 탄 정도는 넣은 뒤 지난 연소량 / (지난 연소량 + 없어질 때까지 남은 연소량)이라 넣을 때 0, 없어질 때 1이다.</summary>
public sealed class BurningLogs
{
    struct Log { public int id; public float burnt; }

    const float Tiny = 1e-4f;
    readonly List<Log> _logs = new List<Log>();   // 오래된 순서
    float _left;

    /// <param name="left">남은 연료(장작 수)</param>
    /// <param name="spread">처음 들어 있는 장작이 한 개 차례마다 더 타 있는 양(장작 수). 처음부터 서로 다르게 보이도록</param>
    public BurningLogs(float left, float spread)
    {
        _left = left;
        int n = Needed(left);
        for (int i = 0; i < n; i++) _logs.Add(new Log { id = i, burnt = (n - i) * spread });
    }

    public int Count => _logs.Count;
    /// <summary>i번째로 오래된 장작의 모델 번호(타는 동안 바뀌지 않음).</summary>
    public int Id(int i) => _logs[i].id;

    /// <summary>i번째로 오래된 장작의 탄 정도(0 = 새것, 1 = 다 탐).</summary>
    public float Burnt(int i)
    {
        float remains = Mathf.Max(0f, _left - (_logs.Count - 1) + i), burnt = _logs[i].burnt;
        return burnt + remains > 0f ? burnt / (burnt + remains) : 1f;
    }

    /// <summary>남은 연료가 left(장작 수)로 바뀜: 줄어든 만큼 모두 타고, 하나 넣었으면 새 장작이 생긴다.</summary>
    public void Set(float left)
    {
        bool added = left > _left + 0.5f;
        float burnt = Mathf.Max(0f, _left + (added ? 1f : 0f) - left);
        for (int i = 0; i < _logs.Count; i++) _logs[i] = new Log { id = _logs[i].id, burnt = _logs[i].burnt + burnt };
        _left = left;
        int n = Needed(left);
        while (_logs.Count > 0 && _logs.Count + (added ? 1 : 0) > n) _logs.RemoveAt(0);
        if (added) _logs.Add(new Log { id = FreeId() });
    }

    int FreeId()
    {
        int id = 0;
        while (_logs.Exists(l => l.id == id)) id++;
        return id;
    }

    static int Needed(float left) => Mathf.CeilToInt(left - Tiny);
}
