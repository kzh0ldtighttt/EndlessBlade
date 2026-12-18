using UnityEngine;

/// <summary>조수 메롱 한 번의 시간(순수 로직). 시작하면 아무도 안 보면 unseenSeconds 뒤 끝나고,
/// 처음 보인 순간부터 seenHold 사이 무작위 시간 뒤 끝난다(보인 뒤 시선을 돌렸다 다시 봐도 다시 재지 않음).</summary>
public sealed class TeaseTimer
{
    readonly Vector2 _seenHold;
    readonly float _unseenSeconds;
    readonly System.Random _rng;
    float _left;

    public bool Active { get; private set; }
    /// <summary>이번 메롱을 플레이어가 봤음.</summary>
    public bool Seen { get; private set; }
    /// <summary>보인 뒤 정해진 유지 시간(초, 검증용).</summary>
    public float HoldSeconds { get; private set; }

    public TeaseTimer(Vector2 seenHold, float unseenSeconds, System.Random rng)
    {
        _seenHold = seenHold;
        _unseenSeconds = unseenSeconds;
        _rng = rng;
    }

    public void Begin()
    {
        Active = true;
        Seen = false;
        _left = _unseenSeconds;
    }

    public void Cancel() => Active = false;

    /// <summary>매 프레임. 이번 프레임에 끝났으면 true.</summary>
    public bool Tick(float dt, bool visible)
    {
        if (!Active) return false;
        if (visible && !Seen)
        {
            Seen = true;
            _left = HoldSeconds = Mathf.Lerp(_seenHold.x, _seenHold.y, (float)_rng.NextDouble());
        }
        if ((_left -= dt) > 0f) return false;
        Active = false;
        return true;
    }
}
