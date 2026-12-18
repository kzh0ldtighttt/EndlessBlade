using UnityEngine;

/// <summary>원형 기름 수면의 퍼지는 물결(순수 로직). 접촉점에서 고리 모양 파동이 바깥으로 퍼지며 시간에 따라 잦아들고,
/// 수면 반지름 밖은 0, 가장자리(통 벽)로 갈수록 0으로 줄어든다. 좌표·높이는 수면 가운데 기준 미터.</summary>
public sealed class OilRipples
{
    readonly Vector2[] _origin;
    readonly float[] _age, _amp;
    readonly float _radius, _edge, _speed, _wavelength, _width, _decay;
    int _next;

    /// <param name="capacity">동시에 남는 물결 수(넘치면 가장 오래된 것을 덮음)</param>
    public OilRipples(float radius, float speed, float wavelength, float width, float decay, float edge, int capacity = 8)
    {
        _radius = Mathf.Max(0.01f, radius);
        _speed = Mathf.Max(0f, speed);
        _wavelength = Mathf.Max(0.001f, wavelength);
        _width = Mathf.Max(0.001f, width);
        _decay = Mathf.Max(0.01f, decay);
        _edge = Mathf.Max(0.001f, edge);
        _origin = new Vector2[Mathf.Max(1, capacity)];
        _age = new float[_origin.Length];
        _amp = new float[_origin.Length];
    }

    public float Radius => _radius;

    /// <summary>남은 물결이 모두 눈에 안 띌 만큼 잦아듦.</summary>
    public bool Calm
    {
        get
        {
            for (int i = 0; i < _amp.Length; i++) if (Strength(i) > 1e-5f) return false;
            return true;
        }
    }

    /// <summary>point(수면 가운데 기준)에서 높이 amp인 물결을 새로 일으킨다.</summary>
    public void Add(Vector2 point, float amp)
    {
        _origin[_next] = point;
        _age[_next] = 0f;
        _amp[_next] = amp;
        _next = (_next + 1) % _origin.Length;
    }

    public void Clear() { for (int i = 0; i < _amp.Length; i++) _amp[i] = 0f; }

    public void Advance(float dt) { for (int i = 0; i < _age.Length; i++) _age[i] += dt; }

    /// <summary>point의 수면 높이(m).</summary>
    public float Height(Vector2 point)
    {
        float fromCenter = point.magnitude;
        if (fromCenter >= _radius) return 0f;
        float h = 0f;
        for (int i = 0; i < _amp.Length; i++)
        {
            float a = Strength(i);
            if (a <= 1e-5f) continue;
            float d = Vector2.Distance(point, _origin[i]) - _speed * _age[i];   // 고리 앞머리에서 떨어진 거리
            float k = d / _width;
            h += a * Mathf.Exp(-k * k) * Mathf.Cos(2f * Mathf.PI * d / _wavelength);
        }
        return h * Mathf.Clamp01((_radius - fromCenter) / _edge);   // 벽에서 0: 수면 가장자리가 통에서 떨어지지 않음
    }

    float Strength(int i) => _amp[i] * Mathf.Exp(-_age[i] / _decay);
}
