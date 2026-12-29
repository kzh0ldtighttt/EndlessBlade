using UnityEngine;

/// <summary>조수가 물건을 다루는 자세.</summary>
public enum HandleStep { Stand, HalfKneel, FloorGrab, BenchGrab }

/// <summary>줍기·내려놓기 자세의 순서와 시간(순수 로직). 손이 물건에 닿는 순간은 한 번 시작할 때 한 번만 알린다.
/// 바닥: 서기 → 무릎 내리기 → 손 닿기 | 잡기 → 일어나기(같은 컷) → 서기. 작업대 높이: 서기 → 손 뻗기 | 잡거나 놓기 → 서기. ( | = 닿는 순간)</summary>
[System.Serializable]
public sealed class HandleTimeline
{
    static readonly HandleStep[] Floor = { HandleStep.Stand, HandleStep.HalfKneel, HandleStep.FloorGrab, HandleStep.FloorGrab, HandleStep.HalfKneel, HandleStep.Stand };
    static readonly HandleStep[] Bench = { HandleStep.Stand, HandleStep.BenchGrab, HandleStep.BenchGrab, HandleStep.Stand };

    [Tooltip("바닥 줍기(초): 서기, 무릎 내리기, 손 닿기, 잡기, 일어나기, 서기")]
    [SerializeField] float[] floorSeconds = { 0.2f, 0.27f, 0.2f, 0.32f, 0.34f, 0.25f };
    [Tooltip("작업대 높이에서 집기·내려놓기(초): 서기, 손 뻗기, 잡거나 놓기, 서기")]
    [SerializeField] float[] benchSeconds = { 0.2f, 0.3f, 0.3f, 0.25f };

    HandleStep[] _steps = Bench;
    float[] _seconds;
    int _index = Bench.Length;
    float _left;

    public bool Done => _index >= _steps.Length;
    public HandleStep Step => _steps[Mathf.Min(_index, _steps.Length - 1)];

    public void Begin(bool floor)
    {
        _steps = floor ? Floor : Bench;
        _seconds = floor ? floorSeconds : benchSeconds;
        _index = 0;
        _left = Seconds(0);
    }

    /// <summary>시간을 보낸다. 이번에 손이 물건에 닿았으면 true.</summary>
    public bool Tick(float dt)
    {
        bool contact = false;
        for (_left -= dt; !Done && _left <= 0f; _left += Seconds(_index))
            contact |= ++_index == _steps.Length / 2;
        return contact;
    }

    float Seconds(int i) => i < _seconds.Length ? Mathf.Max(0f, _seconds[i]) : 0f;
}
