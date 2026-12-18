using System;

/// <summary>연마 스트로크 판정(순수 로직). 숫돌이 닿는 칼날 위치 u(0 = 밑동, 1 = 칼끝)를 매 프레임 받아,
/// 닿은 채 밑동 근처에서 시작해 칼끝까지 되돌아가지 않고 지나가면 유효 스트로크 한 번이다.
/// 떨어지거나(touching = false) 칼날 밖으로 나가거나 backTolerance보다 많이 되돌아가면 그 스트로크는 버리고 밑동에서 다시 시작해야 한다(제자리 왕복으로는 끝나지 않음).</summary>
public sealed class GrindStroke
{
    readonly float _startBand, _endBand, _backTolerance;
    float _reach = -1f;   // 지금 스트로크가 닿은 가장 먼 u(-1 = 진행 중인 스트로크 없음)

    public GrindStroke(float startBand = 0.1f, float endBand = 0.03f, float backTolerance = 0.05f)
    {
        _startBand = startBand;
        _endBand = endBand;
        _backTolerance = backTolerance;
    }

    /// <summary>진행 중인 스트로크가 지나온 비율(0~1, 없으면 0).</summary>
    public float Current => Math.Max(0f, _reach);
    public bool Active => _reach >= 0f;

    /// <summary>이번 프레임의 접촉 위치. 이 프레임에 스트로크를 끝까지 마쳤으면 true.</summary>
    public bool Step(float u, bool touching)
    {
        if (!touching || u < 0f || u > 1f) { _reach = -1f; return false; }
        if (_reach < 0f || u < _reach - _backTolerance)
        {
            _reach = u <= _startBand ? u : -1f;   // 시작은 밑동 근처에서만
            return false;
        }
        _reach = Math.Max(_reach, u);
        if (_reach < 1f - _endBand) return false;
        _reach = -1f;   // 다음 스트로크는 다시 밑동에서
        return true;
    }
}
