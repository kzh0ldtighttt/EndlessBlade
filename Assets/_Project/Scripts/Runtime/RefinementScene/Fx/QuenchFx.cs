using System;
using UnityEngine;

/// <summary>담금질 연출. 칼끝이 기름에 닿으면(Enter) 접촉점 물결·기포를 시작하고, 담그는 동안 밀려난 기름 물결을 일정 간격으로 퍼뜨리며,
/// 잠겨 식는 동안 칼날이 수면을 지나는 점(waterline)에서 연기·기포를 낸다(세기 = (1 - 냉각 진행도)^fadePower). 빠질 때(Exit) 작은 물결 한 번 후 멈춘다.</summary>
public class QuenchFx : MonoBehaviour
{
    [Tooltip("기름 수면 물결(OilSurface에 붙인 OilSurfaceWave). 비우면 물결 없음")]
    [SerializeField] OilSurfaceWave wave;
    [Tooltip("잠긴 동안 계속 나는 연기(looping, 시뮬레이션 공간 World, Emission Rate over Time은 코드가 정함)")]
    [SerializeField] ParticleSystem steam;
    [Tooltip("칼날 주변 수면 기포(looping, 시뮬레이션 공간 World, Emission Rate over Time은 코드가 정함)")]
    [SerializeField] ParticleSystem bubbles;
    [Tooltip("냉각 시작 때 연기 개수(초당). 냉각이 진행될수록 줄어듦")]
    [SerializeField, Min(0f)] float steamRate = 16f;
    [Tooltip("냉각 시작 때 기포 개수(초당). 냉각이 진행될수록 줄어듦")]
    [SerializeField, Min(0f)] float bubbleRate = 45f;
    [Tooltip("처음 닿는 순간 한꺼번에 내는 기포 수")]
    [SerializeField, Min(0)] int contactBubbles = 8;
    [Tooltip("세기 감소 곡선 지수. 1 = 진행도에 정비례, 클수록 초반에 빨리 줄어듦")]
    [SerializeField, Min(0.1f)] float fadePower = 1.5f;
    [Tooltip("처음 닿는 순간 물결 높이(m)")]
    [SerializeField, Min(0f)] float contactAmp = 0.004f;
    [Tooltip("더 깊이 담글 때 밀려나는 물결 높이(m)")]
    [SerializeField, Min(0f)] float pushAmp = 0.007f;
    [Tooltip("담그는 동안 밀려나는 물결을 일으키는 간격(초)")]
    [SerializeField, Min(0.03f)] float pushInterval = 0.15f;
    [Tooltip("꺼낼 때 빠지는 지점의 물결 높이(m)")]
    [SerializeField, Min(0f)] float exitAmp = 0.003f;

    Func<Vector3> _waterline;
    Func<float> _cooling;
    float _sink, _push;
    bool _active;

    /// <summary>칼끝이 point에서 수면에 처음 닿음. sinkSeconds 동안 더 담그고, 그 뒤엔 waterline()에서 cooling()(0~1, null이면 0)에 따라 연기·기포를 낸다.</summary>
    public void Enter(Vector3 point, float sinkSeconds, Func<Vector3> waterline, Func<float> cooling)
    {
        _waterline = waterline;
        _cooling = cooling;
        _sink = sinkSeconds;
        _push = 0f;
        _active = true;
        if (wave) wave.Pulse(point, contactAmp);
        Drive(point, 1f);
        if (steam) steam.Play(true);
        if (bubbles) { bubbles.Play(true); bubbles.Emit(contactBubbles); }
    }

    /// <summary>칼끝이 point에서 수면을 빠져나옴. 남은 연기·기포는 수명대로 사라진다.</summary>
    public void Exit(Vector3 point)
    {
        _active = false;
        if (wave) wave.Pulse(point, exitAmp);
        if (steam) steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (bubbles) bubbles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void Update()
    {
        if (!_active) return;
        var p = _waterline();
        if (_sink > 0f)
        {
            _sink -= Time.deltaTime;
            _push += Time.deltaTime;
            if (_push >= pushInterval) { _push -= pushInterval; if (wave) wave.Pulse(p, pushAmp); }
        }
        Drive(p, Mathf.Pow(1f - Mathf.Clamp01(_cooling != null ? _cooling() : 0f), fadePower));
    }

    void Drive(Vector3 p, float strength)
    {
        Rate(steam, p, steamRate * strength);
        Rate(bubbles, p, bubbleRate * strength);
    }

    static void Rate(ParticleSystem ps, Vector3 p, float rate)
    {
        if (!ps) return;
        ps.transform.position = p;
        var emission = ps.emission;
        emission.rateOverTimeMultiplier = rate;
    }
}
