using UnityEngine;

/// <summary>집게 모델(이 오브젝트, 원점 = 리벳 축)의 두 팔을 리벳 축(로컬 y)으로 반대로 돌려 벌리고 오므린다.
/// 손에 들면 모델을 길이 축(로컬 z)으로 돌려 턱이 위아래로 벌어지게 한다(원석의 윗면·아랫면을 묾). 왼손 손잡이 점도 모델 자식이라 손과 함께 돈다.
/// 모든 개폐는 Aim 한 곳을 지나 0~openAngle로 제한되고, 손잡이 간격(HandleGap)은 그 각도에 비례해 손이 쥘 수 있는 범위 안에서만 변한다. 목표에 닿으면 멈춘다.</summary>
public class TongsJaw : MonoBehaviour
{
    [SerializeField] Transform armA;
    [SerializeField] Transform armB;
    [Tooltip("손에 들었을 때 길이 축 회전(도). 90 = 턱이 위아래로 벌어짐, 작업대에 놓일 땐 0(눕힘)")]
    [SerializeField] float heldRoll = 90f;
    [Tooltip("최대로 벌린 각도(팔 하나, 도). 가장 두꺼운 원석(70mm) + 여유가 들어가는 만큼")]
    [SerializeField, Range(1f, 20f)] float openAngle = 9f;
    [Tooltip("물기 전 턱이 소재 윗면·아랫면에서 떨어질 여유(m, 한쪽)")]
    [SerializeField, Min(0f)] float openClearance = 0.005f;
    [Tooltip("두꺼운 소재를 무는 턱 배 부분까지의 거리(리벳에서, m)와 그곳의 닫힌 틈 절반(m). 실측값")]
    [SerializeField, Min(0.01f)] float gripRadius = 0.138f;
    [SerializeField, Min(0f)] float closedHalfGap = 0.0188f;
    [Tooltip("닫으면 두 턱이 맞닿는 끝까지의 거리(리벳에서, m). 배 부분 틈보다 얇은 칼날은 두께에 맞는 안쪽 자리를 이 끝 가까이에서 묾")]
    [SerializeField, Min(0.01f)] float tipRadius = 0.19f;
    [Tooltip("팔이 벌어지는 방향이 반대면 켬")]
    [SerializeField] bool flip;
    [SerializeField, Min(1f)] float degreesPerSecond = 160f;

    [Header("손잡이")]
    [Tooltip("손이 쥐는 자리의 두 손잡이 중심 간격(m): 닫힘(x), 최대로 벌림(y). y는 엄지와 손가락이 두 손잡이를 함께 감쌀 수 있는 한계 안")]
    [SerializeField] Vector2 handleGap = new Vector2(0.024f, 0.044f);
    [Tooltip("리벳에서 손이 쥐는 자리까지(m)")]
    [SerializeField, Min(0.1f)] float handleDistance = 0.39f;
    [Tooltip("손잡이 대가 휘는 구간(리벳에서 손잡이 쪽으로, m)")]
    [SerializeField] Vector2 reinBend = new Vector2(0.05f, 0.3f);

    Quaternion _baseModel;
    TongsReins _reinsA, _reinsB;
    float _angle, _targetAngle, _roll, _targetRoll, _rollOffset;
    bool _held;

    /// <summary>개폐·회전 빠르기 배율(1 = degreesPerSecond).</summary>
    public float Haste { get; set; } = 1f;

    /// <summary>손이 쥐는 자리의 지금 손잡이 중심 간격(m)과 닫혔을 때 간격.</summary>
    public float HandleGap => Mathf.Lerp(handleGap.x, handleGap.y, _angle / openAngle);
    public float ClosedHandleGap => handleGap.x;

    void Awake()
    {
        _baseModel = transform.localRotation;
        _reinsA = new TongsReins(armA, reinBend);
        _reinsB = new TongsReins(armB, reinBend);
        enabled = false;
    }

    void OnDestroy()
    {
        _reinsA?.Dispose();
        _reinsB?.Dispose();
    }

    public void SetHeld(bool held)
    {
        _held = held;
        if (!held) _rollOffset = 0f;
        Aim(_targetAngle);
    }

    /// <summary>문 소재가 집게 길이 축으로 돌아간 각도(도). 턱이 소재의 두께 방향을 물도록 같이 돈다.</summary>
    public void SetRollOffset(float degrees)
    {
        _rollOffset = degrees;
        Aim(_targetAngle);
    }

    public void Open() => Aim(openAngle);

    /// <summary>두께 thickness(m)가 지나갈 만큼만(+ 여유) 벌린다.</summary>
    public void Open(float thickness) => Aim(AngleFor(thickness, openClearance));
    public void Close() => Aim(0f);

    /// <summary>두께 thickness(m)를 턱 안쪽이 맞닿게 문다.</summary>
    public void Grip(float thickness) => Aim(AngleFor(thickness, 0f));

    /// <summary>두께 thickness(m)를 무는 자리까지의 거리(리벳에서, m). 얇을수록 턱 끝 쪽.</summary>
    public float BiteDistance(float thickness) => Mathf.Lerp(tipRadius, gripRadius, thickness * 0.5f / closedHalfGap);

    /// <summary>무는 자리의 턱 안쪽 틈이 두께 + 여유가 되는 팔 각도. 배 부분 틈보다 얇으면 다문 채로 맞는 자리를 묾.</summary>
    float AngleFor(float thickness, float clearance) =>
        Mathf.Asin(Mathf.Clamp01((Mathf.Max(0f, thickness * 0.5f - closedHalfGap) + clearance) / BiteDistance(thickness))) * Mathf.Rad2Deg;

    void Aim(float angle)
    {
        _targetAngle = Mathf.Clamp(angle, 0f, openAngle);
        _targetRoll = _held ? heldRoll + _rollOffset : 0f;
        enabled = _angle != _targetAngle || _roll != _targetRoll;
    }

    void Update()
    {
        float step = degreesPerSecond * Haste * Time.deltaTime;
        _roll = Mathf.MoveTowards(_roll, _targetRoll, step);
        transform.localRotation = _baseModel * Quaternion.AngleAxis(_roll, Vector3.forward);
        if (_angle != _targetAngle)
        {
            _angle = Mathf.MoveTowards(_angle, _targetAngle, step * 0.25f);   // 손가락이 함께 벌어지는 것이 보이게 회전보다 느리게
            float sign = flip ? -1f : 1f;
            float handle = Mathf.Asin((HandleGap - handleGap.x) * 0.5f / handleDistance) * Mathf.Rad2Deg;
            _reinsA.Set(_angle * sign, handle * sign);
            _reinsB.Set(-_angle * sign, -handle * sign);
        }
        if (_angle == _targetAngle && _roll == _targetRoll) enabled = false;
    }
}
