using UnityEngine;

/// <summary>내려놓인 물건이 한자리에 가만히 있은 시간(순수 로직). 들려 있거나 움직이면 처음부터 다시 센다.</summary>
public struct LeftTimer
{
    const float Still = 1e-6f;   // 이보다 덜 움직였으면 가만히 있음(m²)

    Vector3 _at;

    public float Seconds { get; private set; }

    public void Tick(bool left, Vector3 at, float dt)
    {
        Seconds = left && (at - _at).sqrMagnitude < Still ? Seconds + dt : 0f;
        _at = at;
    }

    public void Restart() => Seconds = 0f;
}
