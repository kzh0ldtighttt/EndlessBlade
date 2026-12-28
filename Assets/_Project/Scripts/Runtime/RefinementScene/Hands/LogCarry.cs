using System.Collections;
using UnityEngine;

/// <summary>빈 오른손으로 장작 더미에서 한 개를 들고 다니다 화로에 넣거나 더미에 되돌린다. 더미의 수는 Woodpile이 세고, 손에 드는 장작은 이 오브젝트 하나를 켜고 꺼서 쓴다.</summary>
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
    [Tooltip("들고 다닐 때 손목의 카메라 기준 위치(m)")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [Tooltip("손 각도를 정하는 쥔 점(몸 기준, m)")]
    [SerializeField] Vector3 holdPosition = new Vector3(0.28f, -0.35f, 0.5f);
    [Tooltip("들고 다닐 때 쥐는 점의 몸 기준 회전(도, +z = 장작 앞쪽 끝)")]
    [SerializeField] Vector3 holdEuler = new Vector3(-30f, -35f, 0f);
    [SerializeField, Min(0.05f)] float moveSeconds = 0.5f;
    [SerializeField, Min(0.05f)] float dropSeconds = 0.25f;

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

    void Awake()
    {
        _gripInLog = new Pose(grip.localPosition, grip.localRotation);
        log.gameObject.SetActive(false);
    }

    public IEnumerator Take()
    {
        if (!stock.Take()) yield break;
        Holding = true;
        grip.SetParent(log, false);
        grip.SetLocalPositionAndRotation(_gripInLog.position, _gripInLog.rotation);
        var at = Natural(pile);
        log.SetPositionAndRotation(at.position, at.rotation);
        log.gameObject.SetActive(true);
        yield return hand.Grab(grip, gripRadius, new Pose(holdPosition, Quaternion.Euler(holdEuler)));
        _from = new Pose(log.position, log.rotation);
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

    /// <summary>들고 다닐 때 쥐는 점의 회전(월드, 고개를 숙여도 몸 기준).</summary>
    Quaternion HeldRotation => Quaternion.Euler(0f, viewer.eulerAngles.y, 0f) * Quaternion.Euler(holdEuler);

    void End()
    {
        log.gameObject.SetActive(false);
        Holding = false;
    }

    void LateUpdate()
    {
        if (!_lifted) return;
        var held = HeldRotation;
        var rotation = held * Quaternion.Inverse(_gripInLog.rotation);
        var point = viewer.TransformPoint(wristPosition) + hand.WristToGrip(held * hand.InHand);
        var position = point - rotation * (Quaternion.Inverse(log.rotation) * (grip.position - log.position));
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / moveSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            position = Vector3.Lerp(_from.position, position, s);
            rotation = Quaternion.Slerp(_from.rotation, rotation, s);
        }
        log.SetPositionAndRotation(position, rotation);
    }
}
