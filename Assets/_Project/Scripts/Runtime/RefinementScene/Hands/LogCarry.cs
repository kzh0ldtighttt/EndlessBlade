using System.Collections;
using UnityEngine;

/// <summary>빈 오른손으로 장작 더미에서 한 개를 들고 다니다 화로에 넣거나 더미에 되돌리거나 바닥에 떨어뜨린다(바닥의 장작은 FloorLogs). 조수가 나르는 장작(Lend → ThrowIn·TakeBack·LayDown)도 같은 재고와 던지는 길을 쓴다. 손목의 자리·각도와 들어 올리는 길은 맨손 광석(HandCarry)과 같고, 손가락만 장작 굵기에 맞춰 감싼다. 더미의 수는 Woodpile이 세고, 손에 드는 장작은 이 오브젝트 하나를 켜고 꺼서 쓴다.</summary>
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
    [Tooltip("더미에서 집고 되돌리는 장작의 자세(Woodpile이 그 장작 모델에 맞춤)")]
    [SerializeField] Transform pile;
    [Tooltip("화구 입구에서 손을 놓는 장작의 자세")]
    [SerializeField] Transform mouth;
    [Tooltip("화구 안 장작(던진 장작이 멎을 자리)")]
    [SerializeField] ForgeLogs hearth;
    [Tooltip("장작이 더미·화구에 닿는 소리")]
    [SerializeField] DropImpact drops;
    [Tooltip("손가락으로 감싸는 반지름(m)")]
    [SerializeField, Min(0.005f)] float gripRadius = 0.04f;
    [Tooltip("들고 다닐 때 손목의 카메라 기준 위치(m). HandCarry와 같은 값")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [SerializeField, Min(0.05f)] float moveSeconds = 0.5f;
    [Tooltip("화구 입구에서 던진 장작이 안에 떨어지기까지(초)")]
    [SerializeField, Min(0.05f)] float tossSeconds = 0.32f;
    [Tooltip("던진 장작이 그리는 포물선 높이(m)")]
    [SerializeField, Min(0f)] float tossArc = 0.05f;
    [Tooltip("조수의 손에서 화구 입구까지 날아가는 빠르기(m/s)")]
    [SerializeField, Min(0.5f)] float throwSpeed = 3f;
    [Tooltip("장작을 집을 때 소리 크기(놓는 소리와 같은 음원)")]
    [SerializeField, Range(0f, 1f)] float pickVolume = 0.4f;

    /// <summary>던져 놓았거나 상점 창구에 나와 있는 장작.</summary>
    public FloorLogs Floor { get; } = new FloorLogs();
    /// <summary>더미 밖에 있는 장작 수(플레이어와 조수가 든 것 포함).</summary>
    public int Out => Floor.Count + (Holding ? 1 : 0) + _lent;
    int _lent;           // 조수가 들었거나 던져 날아가는 장작
    Transform _thrown;   // 조수가 던지는 장작 모델
    Pose _from;
    Vector3 _gripAt;   // 장작 위의 쥐는 점(로컬). 방향은 집을 때마다 손에 맞춰 정함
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
    public Transform Find(Collider touch) => Floor.Find(touch);
    /// <summary>바닥의 장작이 body와 겹침.</summary>
    public bool FloorBlocked(in Footprint body) => Floor.Overlap(body);

    void Awake()
    {
        _gripAt = grip.localPosition;
        log.gameObject.SetActive(false);
    }

    /// <summary>더미의 맨 위 장작을, fallen이 있으면 바닥의 그 장작을 집어 든다. 손이 닿을 때까지 장작은 놓인 자세 그대로이고(손이 장작에 맞춤), 들리는 동안 드는 자세로 돈다.</summary>
    public IEnumerator Take(Transform fallen = null)
    {
        if (!fallen && !stock.Take()) yield break;
        Holding = true;
        var at = fallen ? fallen : pile;
        log.SetPositionAndRotation(at.position, at.rotation);
        grip.SetParent(log, false);
        grip.localPosition = _gripAt;
        var grab = hand.Grab(grip, gripRadius, new Pose(wristPosition, Quaternion.identity), straight: true);   // 부르는 순간 쥐는 각도(InHand)가 정해져 아래 HeldRotation이 씀
        grip.rotation = Along(log.forward);
        if (fallen) Floor.Remove(fallen);
        log.gameObject.SetActive(true);
        yield return grab;
        drops.Knock(DropKind.Log, log.position, pickVolume);
        _from = new Pose(grip.position, log.rotation);
        _blend = 0f;
        _lifted = true;
        while (_blend < 1f) yield return null;
    }

    /// <summary>더미에 되돌려 놓는다. 더미의 장작은 놓인 각도 그대로 남는다.</summary>
    public IEnumerator Return()
    {
        _lifted = false;
        stock.AimFree();
        var at = Natural(new Pose(pile.position, pile.rotation));
        yield return PoseTween.Move(log, at.position, at.rotation, moveSeconds, 0.1f);
        log.gameObject.SetActive(false);
        stock.Put(at.rotation);
        drops.Knock(DropKind.Log, at.position);
        yield return hand.Release();
        End();
    }

    /// <summary>손을 펴서 장작을 놓는다. 부르는 순간 바닥용 장작 fallen으로 바뀌고, 돌려주는 것은 손이 빈손으로 돌아오는 움직임이다.</summary>
    public IEnumerator Drop(out Transform fallen)
    {
        _lifted = false;
        fallen = Floor.Add(log);
        End();
        return hand.Release(still: true);
    }

    /// <summary>화구 입구까지 옮겨 안으로 던지고, 장작이 떨어지는 순간 landed를 부른다(연료 더하기).</summary>
    public IEnumerator Feed(System.Action landed)
    {
        _lifted = false;
        var at = Natural(new Pose(mouth.position, mouth.rotation));
        yield return PoseTween.Move(log, at.position, at.rotation, moveSeconds, 0.05f);
        var down = Natural(hearth.Aim(out var spot));   // 쥐는 점이 장작 자식일 때 셈해야 방향이 맞음
        grip.SetParent(transform, true);   // 손은 입구에 남고 장작만 떨어짐
        var release = StartCoroutine(hand.Release());
        yield return Land(log, down, spot, landed);
        yield return release;
        End();
    }

    /// <summary>조수의 손이 더미의 장작(fallen이 있으면 바닥의 그 장작)에 닿음: 하나 가져간다. 없으면 false.</summary>
    public bool Lend(Transform fallen = null)
    {
        if (!ReferenceEquals(fallen, null) && !Floor.Has(fallen)) return false;   // 플레이어가 먼저 집음(더미에서 대신 가져가지 않음)
        var at = fallen ? fallen.position : PilePoint;
        if (!fallen && !stock.Take()) return false;
        if (fallen) Floor.Remove(fallen);
        _lent++;
        drops.Knock(DropKind.Log, at, pickVolume);
        return true;
    }

    /// <summary>조수가 든 장작을 더미에 되돌려 놓는다.</summary>
    public void TakeBack()
    {
        _lent--;
        stock.AimFree();
        stock.Put(pile.rotation);
        drops.Knock(DropKind.Log, pile.position);
    }

    /// <summary>조수가 든 장작을 at 둘레 빈 바닥에 내려놓는다(다시 집을 수 있음).</summary>
    public Transform LayDown(Pose at, SetDownSpot setDown)
    {
        _lent--;
        var fallen = Floor.Add(log, new Pose(at.position + Vector3.up * gripRadius, at.rotation));
        var touch = fallen.GetComponent<Collider>();
        touch.enabled = false;   // 자기 자신과 겹친 것으로 보지 않게
        if (setDown.RestNear(fallen, at.position, out var rest)) fallen.SetPositionAndRotation(rest.position, rest.rotation);
        touch.enabled = true;
        drops.Knock(DropKind.Log, fallen.position);
        return fallen;
    }

    /// <summary>조수의 손(from)에서 화구 입구를 지나 플레이어와 같은 길로 떨어진다. 떨어지는 순간 landed를 부른다.</summary>
    public void ThrowIn(Pose from, System.Action landed) => StartCoroutine(Thrown(from, landed));

    IEnumerator Thrown(Pose from, System.Action landed)
    {
        if (!_thrown) _thrown = Instantiate(log, log.parent);
        _thrown.SetPositionAndRotation(from.position, from.rotation);
        _thrown.gameObject.SetActive(true);
        yield return Toss(_thrown, new Pose(mouth.position, mouth.rotation), Mathf.Max(0.05f, Vector3.Distance(from.position, mouth.position) / throwSpeed));
        yield return Land(_thrown, hearth.Aim(out var spot), spot, landed);
        _lent--;
    }

    /// <summary>화구 안 down까지 떨어뜨린 뒤 연료로 바꾸고, 그 자리에서 타기 시작하게 한다.</summary>
    IEnumerator Land(Transform thrown, Pose down, LogHeap.Lying spot, System.Action landed)
    {
        yield return Toss(thrown, down, tossSeconds);
        thrown.gameObject.SetActive(false);
        landed();
        hearth.Receive(spot, down);
        drops.Knock(DropKind.Log, down.position);
    }

    /// <summary>장작을 down까지 포물선으로 날린다(떨어지는 순간까지 느려지지 않음).</summary>
    IEnumerator Toss(Transform thrown, Pose down, float seconds)
    {
        var from = new Pose(thrown.position, thrown.rotation);
        for (float k = 0f; k < 1f;)
        {
            yield return null;
            k = Mathf.Min(1f, k + Time.deltaTime / seconds);
            thrown.SetPositionAndRotation(Vector3.Lerp(from.position, down.position, k) + Vector3.up * (tossArc * 4f * k * (1f - k)), Quaternion.Slerp(from.rotation, down.rotation, k));
        }
    }

    /// <summary>spot에 길이 방향(+z)을 맞춘 장작 자세. 둥글고 앞뒤가 같으므로, 지금 선 방향에서 손목이 가장 덜 꺾이는 쪽과 굴림을 고른다.</summary>
    Pose Natural(Pose spot) => new Pose(spot.position, Along(spot.rotation * Vector3.forward) * Quaternion.Inverse(grip.localRotation));

    /// <summary>쥐는 점이 axis(장작 길이 방향)를 따르면서 손이 가장 덜 꺾이는 회전(월드).</summary>
    Quaternion Along(Vector3 axis)
    {
        var held = HeldRotation;
        var from = held * Vector3.forward;
        return Quaternion.FromToRotation(from, Vector3.Dot(axis, from) < 0f ? -axis : axis) * held;
    }

    /// <summary>상점에서 산 장작 하나를 at에 내놓는다.</summary>
    public Transform Deliver(Pose at) => Floor.Add(log, at);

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
        var rotation = HeldRotation * Quaternion.Inverse(grip.localRotation);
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
