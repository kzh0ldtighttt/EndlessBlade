using System.Collections;
using UnityEngine;

/// <summary>연마대 앞·뒷면 뒤집기 한 번의 순서: 왼손이 손가락을 열어 잠깐 놓음 → 집게와 칼날이 함께 반 바퀴 돎 → 같은 손목 방향으로 다시 쥠.
/// 도는 각도(Face)는 GrindingStation이 칼날에 적용하고, 그동안 접촉·종료를 막을지는 Running으로 본다.</summary>
public sealed class BladeFlip
{
    readonly HandReach _hand;
    readonly TongsRig _tongs;
    readonly float _seconds, _handSeconds;
    float _from, _t = -1f;

    public BladeFlip(HandReach hand, TongsRig tongs, float seconds, float handSeconds)
    {
        _hand = hand;
        _tongs = tongs;
        _seconds = seconds;
        _handSeconds = handSeconds;
    }

    /// <summary>칼날이 길이 축으로 돌아간 각도(도, 0 = 처음 아랫면).</summary>
    public float Face { get; private set; }
    public bool Running { get; private set; }

    public void Reset(float face)
    {
        Face = face;
        _t = -1f;
    }

    public IEnumerator Run()
    {
        if (Running) yield break;
        Running = true;
        yield return _hand.Loosen(_handSeconds);
        _tongs.BeginTurn();
        _from = Face;
        _t = 0f;
        while (_t >= 0f) yield return null;   // Tick이 끝까지 돌림
        yield return _hand.Regrip(_handSeconds);
        Running = false;
    }

    /// <summary>매 프레임 칼날 자세를 정하기 전에 부른다.</summary>
    public void Tick(float dt)
    {
        if (_t < 0f) return;
        _t = Mathf.Min(1f, _t + dt / _seconds);
        float s = Mathf.SmoothStep(0f, 1f, _t);
        Face = _from + 180f * s;
        _tongs.Turn(s);
        if (_t >= 1f) _t = -1f;
    }
}
