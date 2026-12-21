using System;

/// <summary>숫돌 크랭크 회전(순수 로직). 잡은 채 흔든 양(push, 화면 높이 비율)만큼 가속하고, 손을 떼면 마찰로 멈춘다. maxSpeed보다 빨라지지 않는다.
/// 무거운 숫돌: 멈춰 있을 땐 흔든 양의 heavy배만 가속한다. eased = 속도가 붙는 정도를 부드러운 곡선(smoothstep)으로 올리고 최고 속도 가까이에서 덜 가속해
/// 초반엔 천천히, 이어서 흔들면 곡선으로 빨라지며 최고 속도에 부드럽게 닿는다(아니면 속도에 비례하는 직선, 변경 전 감각 비교용).
/// accelStart·accelTop(초당 회전/초) = 시간 기준 최대 가속: 한 프레임에 큰 입력이 들어와도 dt × 이 값보다 빨라지지 않는다(멈춰 있을 때 accelStart, 속도 비율 EaseUntil부터 accelTop, 0이면 제한 없음).
/// 잡고 있는 동안은 drag(holdDragBySpeed면 drag × 속도 비율: 멈춰 있을 땐 마찰이 없어 약하게 끌어도 움직이기 시작), 손을 뗀 동안은 releaseDrag로 줄어든다. 속도 단위는 초당 회전수, Angle은 누적 회전 각도(도).</summary>
public sealed class CrankSpin
{
    // 곡선: 멈춰 있을 때 heavy × EaseStart배에서 시작해 속도 비율 EaseUntil에서 1배(smoothstep), 최고 속도 앞 Taper 구간에서 TaperFloor배까지 줄임(잡고 있는 동안의 drag를 이기고 최고 속도에 닿는 값)
    const float EaseStart = 0.6f, EaseUntil = 0.5f, Taper = 0.2f, TaperFloor = 0.35f;
    readonly float _gain, _maxSpeed, _drag, _releaseDrag, _heavy, _accelStart, _accelTop;
    readonly bool _eased, _holdBySpeed;

    /// <param name="heavy">멈춰 있을 때 가속 배율(0~1, 1 = 속도와 무관하게 같음)</param>
    /// <param name="releaseDrag">손을 뗀 동안 감속(초당 회전/초). 음수면 drag와 같음</param>
    /// <param name="accelStart">멈춰 있을 때 최대 가속(초당 회전/초). 0 이하면 제한 없음</param>
    /// <param name="accelTop">속도가 붙은 뒤 최대 가속(초당 회전/초)</param>
    /// <param name="holdDragBySpeed">잡고 있는 동안 마찰을 속도 비율만큼만(멈춰 있으면 0)</param>
    public CrankSpin(float gain, float maxSpeed, float drag, float heavy = 1f, float releaseDrag = -1f, bool eased = false, float accelStart = 0f, float accelTop = 0f, bool holdDragBySpeed = false)
    {
        _gain = gain;
        _maxSpeed = Math.Max(0.01f, maxSpeed);
        _drag = Math.Max(0f, drag);
        _releaseDrag = releaseDrag < 0f ? _drag : releaseDrag;
        _heavy = Math.Max(0.01f, Math.Min(1f, heavy));
        _eased = eased;
        _accelStart = accelStart;
        _accelTop = Math.Max(accelStart, accelTop);
        _holdBySpeed = holdDragBySpeed;
    }

    public float Speed { get; private set; }
    public float Angle { get; private set; }
    /// <summary>최고 속도 대비 비율(0~1).</summary>
    public float Ratio => Speed / _maxSpeed;

    /// <param name="push">이번 프레임에 잡고 흔든 양(위아래 이동 거리, 방향 무관)</param>
    /// <param name="holding">크랭크를 잡고 있음(떼면 releaseDrag)</param>
    public void Tick(float dt, float push, bool holding = true)
    {
        float add = Math.Abs(push) * _gain * Momentum(Ratio);
        if (_accelStart > 0f) add = Math.Min(add, (_accelStart + (_accelTop - _accelStart) * Smooth(Ratio / EaseUntil)) * dt);
        Speed = Math.Min(_maxSpeed, Math.Max(0f, Speed + add - (holding ? (_holdBySpeed ? _drag * Ratio : _drag) : _releaseDrag) * dt));
        Angle = (Angle + Speed * 360f * dt) % 360f;
    }

    float Momentum(float r)
    {
        if (!_eased) return _heavy + (1f - _heavy) * r;
        float top = Math.Max(TaperFloor, Math.Min(1f, (1f - r) / Taper));
        float start = _heavy * EaseStart;
        return (start + (1f - start) * Smooth(r / EaseUntil)) * top;
    }

    static float Smooth(float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return t * t * (3f - 2f * t);
    }
}
