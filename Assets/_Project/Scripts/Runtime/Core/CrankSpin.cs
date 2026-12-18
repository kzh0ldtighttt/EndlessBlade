using System;

/// <summary>숫돌 크랭크 회전(순수 로직). 잡은 채 흔든 양(push, 화면 높이 비율)만큼 가속하고, 손을 떼면 마찰로 서서히 멈춘다. maxSpeed보다 빨라지지 않는다.
/// 속도 단위는 초당 회전수, Angle은 누적 회전 각도(도).</summary>
public sealed class CrankSpin
{
    readonly float _gain, _maxSpeed, _drag;

    public CrankSpin(float gain, float maxSpeed, float drag)
    {
        _gain = gain;
        _maxSpeed = Math.Max(0.01f, maxSpeed);
        _drag = Math.Max(0f, drag);
    }

    public float Speed { get; private set; }
    public float Angle { get; private set; }
    /// <summary>최고 속도 대비 비율(0~1).</summary>
    public float Ratio => Speed / _maxSpeed;

    /// <param name="push">이번 프레임에 잡고 흔든 양(위아래 이동 거리, 방향 무관)</param>
    public void Tick(float dt, float push)
    {
        Speed = Math.Min(_maxSpeed, Math.Max(0f, Speed + Math.Abs(push) * _gain - _drag * dt));
        Angle = (Angle + Speed * 360f * dt) % 360f;
    }
}
