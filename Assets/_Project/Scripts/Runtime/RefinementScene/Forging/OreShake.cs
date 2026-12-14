using UnityEngine;

/// <summary>망치에 맞을 때 원석을 짧고 불규칙하게 떨게 한다(빠르게 감쇠, 강할수록 크게). 방향·진폭은 매번 조금씩 다르다.
/// 위아래는 위로만 튀어 모루를 파고들지 않고, 회전은 주로 수평으로 흔들린다. 집게(TongsRig)는 이보다 늦게 갱신돼 함께 움직인다.</summary>
[DefaultExecutionOrder(50)]
public class OreShake : MonoBehaviour
{
    [Tooltip("가장 세게 맞았을 때 위치 진폭(m)")]
    [SerializeField, Min(0f)] float maxOffset = 0.008f;
    [Tooltip("가장 세게 맞았을 때 회전 진폭(도)")]
    [SerializeField, Min(0f)] float maxAngle = 2.5f;
    [Tooltip("떨림 횟수(초당)")]
    [SerializeField, Min(1f)] float frequency = 22f;
    [Tooltip("진폭이 1/e로 줄어드는 시간(초)")]
    [SerializeField, Min(0.01f)] float decay = 0.07f;
    [Tooltip("이 시간이 지나면 멈추고 제자리로(초)")]
    [SerializeField, Min(0.05f)] float duration = 0.3f;

    Vector3 _basePos, _dir, _axis;
    Quaternion _baseRot;
    float _amp, _t = -1f;

    public bool Shaking => _t >= 0f;

    public void Kick(float strength)
    {
        if (_t < 0f) { _basePos = transform.position; _baseRot = transform.rotation; }   // 떨고 있지 않을 때의 자리 기준
        _amp = Mathf.Clamp01(strength) * Random.Range(0.75f, 1.25f);
        var d = Random.insideUnitCircle.normalized;
        _dir = new Vector3(d.x, Random.Range(0.3f, 0.8f), d.y);
        _axis = new Vector3(Random.Range(-0.3f, 0.3f), 1f, Random.Range(-0.3f, 0.3f)).normalized;
        _t = 0f;
    }

    void LateUpdate()
    {
        if (_t < 0f) return;
        _t += Time.deltaTime;
        if (_t >= duration) { transform.SetPositionAndRotation(_basePos, _baseRot); _t = -1f; return; }
        float w = _amp * Mathf.Exp(-_t / decay) * Mathf.Sin(_t * frequency * 2f * Mathf.PI);
        var offset = new Vector3(_dir.x * w, _dir.y * Mathf.Abs(w), _dir.z * w) * maxOffset;
        transform.SetPositionAndRotation(_basePos + offset, _baseRot * Quaternion.AngleAxis(maxAngle * w, _axis));
    }
}
