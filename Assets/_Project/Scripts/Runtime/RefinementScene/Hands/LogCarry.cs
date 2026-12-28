using System.Collections;
using UnityEngine;

/// <summary>빈 오른손으로 장작 더미에서 한 개를 들고 다니다 화로에 넣거나 더미에 되돌리거나 바닥에 떨어뜨린다(바닥의 장작은 FloorLogs). 손목의 자리·각도와 들어 올리는 길은 맨손 광석(HandCarry)과 같고, 손가락만 장작 굵기에 맞춰 감싼다. 더미의 수는 Woodpile이 세고, 손에 드는 장작은 이 오브젝트 하나를 켜고 꺼서 쓴다.</summary>
[DefaultExecutionOrder(100)]
public class LogCarry : MonoBehaviour
{
    [SerializeField] HandReach hand;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("손에 드는 장작(평소 꺼 둠)")]
    [SerializeField] Transform log;
    [Tooltip("장작을 쥐는 점(장작 자식, +z = 장작 길이 방향)")]
    [SerializeField] Transform grip;
    [Tooltip("장작 재고")]
    [SerializeField] Woodpile stock;
    [Tooltip("더미에서 집는 장작의 자세(Woodpile이 맨 위 장작에 맞춤)")]
    [SerializeField] Transform pile;
    [Tooltip("화구 입구에서 손을 놓는 장작의 자세")]
    [SerializeField] Transform mouth;
    [Tooltip("손을 놓은 장작이 떨어지는 화구 안 자세")]
    [SerializeField] Transform bed;
    [Tooltip("손가락으로 감싸는 반지름(m)")]
    [SerializeField, Min(0.005f)] float gripRadius = 0.04f;
    [Tooltip("들고 다닐 때 손목의 카메라 기준 위치(m). HandCarry와 같은 값")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [SerializeField, Min(0.05f)] float moveSeconds = 0.5f;
    [SerializeField, Min(0.05f)] float dropSeconds = 0.25f;

    readonly FloorLogs _floor = new FloorLogs();
    Pose _from;
    Pose _gripInLog;
    float _blend;
    bool _lifted;

    public bool Holding { get; private set; }
    /// <summary>더미에서 손이 닿아야 하는 점(월드).</summary>
    public Vector3 PilePoint => stock.ReachPoint;
    /// <summary>더미에 집을 장작이 있음.</summary>
    public bool Stocked => stock.Count > 0;
    /// <summary>화구 입구에서 손이 닿아야 하는 점(월드).</summary>
    public Vector3 MouthPoint => mouth.position;

    /// <summary>손에 든 장작.</summary>
    public Transform Held => log;
    /// <summary>판정 상자의 바닥 장작(없으면 null).</summary>
    public Transform Find(Collider touch) => _floor.Find(touch);
    /// <summary>바닥의 장작이 body와 겹침.</summary>
    public bool FloorBlocked(in Footprint body) => _floor.Overlap(body);

    void Awake()
    {
        _gripInLog = new Pose(grip.localPosition, grip.localRotation);
        log.gameObject.SetActive(false);
    }

    /// <summary>더미의 맨 위 장작을, fallen이 있으면 바닥의 그 장작을 집어 든다.</summary>
    public IEnumerator Take(Transform fallen = null)
    {
        if (!fallen && !stock.Take()) yield break;
        Holding = true;
        grip.SetParent(log, false);
        grip.SetLocalPositionAndRotation(_gripInLog.position, _gripInLog.rotation);
        var grab = hand.Grab(grip, gripRadius, new Pose(wristPosition, Quaternion.identity), straight: true);   // 부르는 순간 쥐는 각도(InHand)가 정해져 아래 Natural이 씀
        var at = Natural(fallen ? fallen : pile);
        if (fallen) _floor.Remove(fallen);
        log.SetPositionAndRotation(at.position, at.rotation);
        log.gameObject.SetActive(true);
        yield return grab;
        _from = new Pose(grip.position, log.rotation);
        _blend = 0f;
        _lifted = true;
        while (_blend < 1f) yield return null;
    }

    /// <summary>더미에 되돌려 놓는다.</summary>
    public IEnumerator Return()
    {
        _lifted = false;
        stock.AimFree();
        var at = Natural(pile);
        yield return PoseTween.Move(log, at.position, at.rotation, moveSeconds, 0.1f);
        log.gameObject.SetActive(false);
        stock.Put();
        yield return hand.Release();
        End();
    }

    /// <summary>손을 펴서 장작을 floor에 떨어뜨린다.</summary>
    public IEnumerator Drop(Pose floor)
    {
        _lifted = false;
        var fallen = _floor.Add(log);
        End();
        var release = StartCoroutine(hand.Release(still: true));
        yield return PoseTween.Fall(fallen, floor.position, floor.rotation);
        yield return release;
    }

    /// <summary>화구 입구까지 옮겨 손을 놓고, 장작이 안에 떨어지는 순간 landed를 부른다(연료 더하기).</summary>
    public IEnumerator Feed(System.Action landed)
    {
        _lifted = false;
        var at = Natural(mouth);
        var down = Natural(bed);
        yield return PoseTween.Move(log, at.position, at.rotation, moveSeconds, 0.05f);
        grip.SetParent(transform, true);   // 손은 입구에 남고 장작만 떨어짐
        var release = StartCoroutine(hand.Release());
        yield return PoseTween.Move(log, down.position, down.rotation, dropSeconds, 0.03f);
        log.gameObject.SetActive(false);
        landed();
        yield return release;
        End();
    }

    /// <summary>spot에 길이 방향(+z)을 맞춘 장작 자세. 둥글고 앞뒤가 같으므로, 지금 선 방향에서 손목이 가장 덜 꺾이는 쪽과 굴림을 고른다.</summary>
    Pose Natural(Transform spot)
    {
        var held = HeldRotation;
        var from = held * Vector3.forward;
        var axis = Vector3.Dot(spot.forward, from) < 0f ? -spot.forward : spot.forward;
        return new Pose(spot.position, Quaternion.FromToRotation(from, axis) * held * Quaternion.Inverse(_gripInLog.rotation));
    }

    /// <summary>손이 광석을 든 각도(OreRotation) 그대로일 때 쥐는 점의 회전(월드).</summary>
    Quaternion HeldRotation => hand.OreRotation * Quaternion.Inverse(hand.InHand);

    void End()
    {
        log.gameObject.SetActive(false);
        Holding = false;
    }

    void LateUpdate()
    {
        if (!_lifted) return;
        var rotation = HeldRotation * Quaternion.Inverse(_gripInLog.rotation);
        var point = viewer.TransformPoint(wristPosition) + hand.WristToGrip(hand.OreRotation);
        var toGrip = Quaternion.Inverse(log.rotation) * (grip.position - log.position);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / moveSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            point = Vector3.Lerp(_from.position, point, s);   // 광석처럼 손이 닿은 점을 직선으로
            rotation = Quaternion.Slerp(_from.rotation, rotation, s);
        }
        log.SetPositionAndRotation(point - rotation * toGrip, rotation);
    }
}
