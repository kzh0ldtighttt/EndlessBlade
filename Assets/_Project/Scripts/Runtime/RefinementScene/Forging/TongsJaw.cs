using UnityEngine;

/// <summary>집게 모델(이 오브젝트, 원점 = 리벳 축)의 두 팔을 리벳 축(로컬 y)으로 반대로 돌려 벌리고 오므린다.
/// 손에 들면 모델을 길이 축(로컬 z)으로 돌려 턱이 위아래로 벌어지게 한다(원석의 윗면·아랫면을 묾). 목표에 닿으면 멈춘다.</summary>
public class TongsJaw : MonoBehaviour
{
    [SerializeField] Transform armA;
    [SerializeField] Transform armB;
    [Tooltip("손에 들었을 때 길이 축 회전(도). 90 = 턱이 위아래로 벌어짐, 작업대에 놓일 땐 0(눕힘)")]
    [SerializeField] float heldRoll = 90f;
    [Tooltip("가장 다문 각도(도, 음수 = 0도보다 더 다묾). 닫힌 턱 틈보다 얇은 칼날도 물 수 있게")]
    [SerializeField, Range(-20f, 0f)] float minAngle = -10f;
    [Tooltip("최대로 벌린 각도(팔 하나, 도). 물 두께를 알면 그 두께 + 여유만큼만 벌림")]
    [SerializeField, Range(0f, 45f)] float openAngle = 28f;
    [Tooltip("물기 전 턱 끝이 소재 윗면·아랫면에서 떨어질 여유(m, 한쪽)")]
    [SerializeField, Min(0f)] float openClearance = 0.01f;
    [Tooltip("리벳에서 집는 점(Grip)까지 거리(m). 실측: 턱 안쪽 틈 절반 = closedHalfGap + gripRadius·sin(각도)")]
    [SerializeField, Min(0.01f)] float gripRadius = 0.13f;
    [Tooltip("닫힌(0도) 상태에서 집는 점의 턱 안쪽 틈 절반(m)")]
    [SerializeField, Min(0f)] float closedHalfGap = 0.004f;
    [Tooltip("팔이 벌어지는 방향이 반대면 켬")]
    [SerializeField] bool flip;
    [SerializeField, Min(1f)] float degreesPerSecond = 160f;

    Quaternion _baseA, _baseB, _baseModel;
    float _angle, _targetAngle, _roll, _targetRoll, _held, _rollOffset;

    void Awake()
    {
        _baseA = armA.localRotation;
        _baseB = armB.localRotation;
        _baseModel = transform.localRotation;
        enabled = false;
    }

    public void SetHeld(bool held)
    {
        _held = held ? 1f : 0f;
        Aim(_targetAngle, HeldRoll);
    }

    /// <summary>문 소재가 집게 길이 축으로 돌아간 각도(도). 턱이 소재의 두께 방향을 물도록 같이 돈다.</summary>
    public void SetRollOffset(float degrees)
    {
        _rollOffset = degrees;
        if (_held > 0f) Aim(_targetAngle, HeldRoll);
    }

    float HeldRoll => _held > 0f ? heldRoll + _rollOffset : 0f;

    public void Open() => Aim(openAngle, _targetRoll);

    /// <summary>두께 thickness(m)가 지나갈 만큼만(+ 여유) 벌린다.</summary>
    public void Open(float thickness) => Aim(Mathf.Min(openAngle, AngleFor(thickness * 0.5f + openClearance)), _targetRoll);
    public void Close() => Aim(0f, _targetRoll);

    /// <summary>두께 thickness(m)를 턱 안쪽이 맞닿게 문다.</summary>
    public void Grip(float thickness) => Aim(AngleFor(thickness * 0.5f), _targetRoll);

    /// <summary>집는 점의 턱 안쪽 틈 절반이 halfGap(m)이 되는 팔 각도.</summary>
    float AngleFor(float halfGap) => Mathf.Max(minAngle, Mathf.Asin(Mathf.Clamp((halfGap - closedHalfGap) / gripRadius, -1f, 1f)) * Mathf.Rad2Deg);

    void Aim(float angle, float roll)
    {
        _targetAngle = angle;
        _targetRoll = roll;
        enabled = _angle != angle || _roll != roll;
    }

    void Update()
    {
        float step = degreesPerSecond * Time.deltaTime;
        _angle = Mathf.MoveTowards(_angle, _targetAngle, step);
        _roll = Mathf.MoveTowards(_roll, _targetRoll, step);
        float a = flip ? -_angle : _angle;
        transform.localRotation = _baseModel * Quaternion.AngleAxis(_roll, Vector3.forward);
        armA.localRotation = Quaternion.AngleAxis(a, Vector3.up) * _baseA;
        armB.localRotation = Quaternion.AngleAxis(-a, Vector3.up) * _baseB;
        if (_angle == _targetAngle && _roll == _targetRoll) enabled = false;
    }
}
