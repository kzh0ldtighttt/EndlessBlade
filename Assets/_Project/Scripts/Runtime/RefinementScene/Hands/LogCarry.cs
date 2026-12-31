using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>장작을 들고 다니다 화로에 넣거나 더미에 되돌리거나 바닥에 떨어뜨린다(바닥의 장작은 FloorLogs). 하나는 오른손에 쥐고, 두 번째를 집으면 모두 위로 편 왼손바닥에 쌓으며(PalmLogs) 5개까지 든다. 넣고 되돌리고 놓는 것은 맨 위부터 하나씩이고 나머지는 손에 남는다.
/// 조수가 나르는 장작(Lend → ThrowIn·TakeBack·LayDown)도 같은 재고와 던지는 길을 쓴다. 손목의 자리·각도는 맨손 광석(HandCarry)과 같고, 받침대에는 열린 위쪽으로만 드나들며, 손가락만 장작 굵기에 맞춰 감싼다. 더미의 수는 Woodpile이 센다.</summary>
[DefaultExecutionOrder(100)]
public class LogCarry : MonoBehaviour
{
    [Tooltip("오른손(집고 놓음)")]
    [SerializeField] HandReach hand;
    [Tooltip("왼손(두 개부터 손바닥에 쌓음)")]
    [SerializeField] HandReach left;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("손에 드는 장작의 본(평소 꺼 둠, 복사해서 씀)")]
    [SerializeField] Transform log;
    [Tooltip("장작을 쥐는 점(장작 자식, +z = 장작 길이 방향)")]
    [SerializeField] Transform grip;
    [Tooltip("장작 재고")]
    [SerializeField] Woodpile stock;
    [Tooltip("더미에서 집고 되돌리는 장작의 자세(Woodpile이 그 장작 모델에 맞춤)")]
    [SerializeField] Transform pile;
    [Tooltip("화구 입구에서 손을 놓는 장작의 자세")]
    [SerializeField] Transform mouth;
    [Tooltip("화구에 던져 넣는 움직임(조수와 함께 씀)")]
    [SerializeField] LogThrow thrower;
    [Tooltip("장작이 더미·화구에 닿는 소리")]
    [SerializeField] DropImpact drops;
    [Tooltip("손가락으로 감싸는 반지름(m)")]
    [SerializeField, Min(0.005f)] float gripRadius = 0.034f;
    [Tooltip("들고 다닐 때 손목의 카메라 기준 위치(m). HandCarry와 같은 값")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [SerializeField, Min(0.05f)] float moveSeconds = 0.5f;
    [Tooltip("집은 장작을 드는 자리나 손바닥까지 옮기는 시간(초). 놓을 때는 moveSeconds")]
    [SerializeField, Min(0.05f)] float pickSeconds = 0.2f;
    [Tooltip("장작을 놓은 뒤 손이 밀던 쪽으로 더 나가며 멈추는 시간(초)")]
    [SerializeField, Min(0.01f)] float followSeconds = 0.12f;
    [Tooltip("더미에서 꺼낼 때 장작이 이만큼(0~1) 나온 뒤에 드는 각도로 돌기 시작(받침대 기둥에 걸리지 않게)")]
    [SerializeField, Range(0f, 0.9f)] float turnAfter = 0.35f;
    [Tooltip("장작을 집을 때 소리 크기(놓는 소리와 같은 음원)")]
    [SerializeField, Range(0f, 1f)] float pickVolume = 0.4f;

    /// <summary>던져 놓았거나 상점 창구에 나와 있는 장작.</summary>
    public FloorLogs Floor { get; } = new FloorLogs();
    /// <summary>더미 밖에 있는 장작 수(플레이어와 조수가 든 것 포함).</summary>
    public int Out => Floor.Count + _held.Count + _lent;
    int _lent;           // 조수가 들었거나 던져 날아가는 장작
    readonly PalmLogs _held = new PalmLogs();
    readonly List<Transform> _spares = new List<Transform>();   // 손에 드는 장작 모델(꺼진 것을 돌려 씀)
    Transform _moving;   // 오른손이 옮기는 중이라 손바닥을 따라가지 않는 장작
    bool _loading;       // 마지막으로 든 장작을 더미에서 집음(더미에서 이어 집는 중)
    Transform _thrown;   // 조수가 던지는 장작 모델
    Pose _from;
    Vector3 _gripAt;   // 장작 위의 쥐는 점(로컬). 방향은 집을 때마다 손에 맞춰 정함
    float _blend;
    bool _lifted, _racked;   // _racked = 받침대에서 꺼내는 중

    public bool Holding => _held.Count > 0;
    public bool Full => _held.Count >= PalmLogs.Max;
    /// <summary>왼손바닥에 쌓아 듦(아니면 오른손에 하나).</summary>
    public bool OnPalm { get; private set; }
    /// <summary>더미를 조준하면 되돌리지 않고 더 집을 차례: 더미에서 집는 중이고 손과 더미에 여유가 있음. 다른 데서 가져온 장작이나 한 번 되돌린 뒤에는 되돌리기.</summary>
    public bool WantsMore => _loading && !Full && Stocked;
    /// <summary>더미에서 손이 닿아야 하는 점(월드).</summary>
    public Vector3 PilePoint => stock.ReachPoint;
    /// <summary>더미에 집을 장작이 있음.</summary>
    public bool Stocked => stock.Count > 0;
    /// <summary>더미에 빈 자리가 있음.</summary>
    public bool PileRoom => stock.Count < stock.Max;
    /// <summary>화구 입구에서 손이 닿아야 하는 점(월드).</summary>
    public Vector3 MouthPoint => mouth.position;

    /// <summary>손에 든 장작 가운데 다음에 놓을 것.</summary>
    public Transform Held => _held.Top;
    /// <summary>판정 상자의 바닥 장작(없으면 null).</summary>
    public Transform Find(Collider touch) => Floor.Find(touch);
    /// <summary>바닥의 장작이 body와 겹침.</summary>
    public bool FloorBlocked(in Footprint body) => Floor.Overlap(body);

    void Awake()
    {
        _gripAt = grip.localPosition;
        grip.SetParent(transform, true);   // 본을 복사할 때 딸려 가지 않게
        log.gameObject.SetActive(false);
    }

    /// <summary>더미의 맨 위 장작을, fallen이 있으면 바닥의 그 장작을 하나 더 든다. 손이 닿을 때까지 장작은 놓인 자세 그대로이고(손이 장작에 맞춤), 들리는 동안 드는 자세로 돈다. 더미의 수·든 수·소리는 손이 닿은 순간에 한 번만 처리하고, 그때까지 다른 쪽이 먼저 가져갔으면 빈손으로 돌아온다.</summary>
    public IEnumerator Take(Transform fallen = null)
    {
        _racked = ReferenceEquals(fallen, null);
        if (Full || !(_racked ? Stocked : Floor.Has(fallen))) yield break;
        if (Holding && !OnPalm)   // 두 번째: 왼손을 내미는 동안 오른손의 것을 그 손바닥으로 옮기고, 오른손은 거두지 않고 바로 다음 것으로
        {
            left.OfferNow();
            _lifted = false;
            yield return ToPalm(_held.Top, 0, null, pickSeconds);
            OnPalm = true;
            Detach();
        }
        float? over = _racked ? stock.ClearHeight : (float?)null;
        var item = Spare();
        if (_racked ? Stocked : Floor.Has(fallen))
        {
            if (_racked) stock.AimTop();
            var at = _racked ? pile : fallen;
            item.SetPositionAndRotation(at.position, at.rotation);
            yield return Grasp(item, over, true);
        }
        if (!(_racked ? stock.Take() : Floor.Has(fallen)))   // 그 사이 조수가 집어 감
        {
            Detach();
            hand.Withdraw();
            yield break;
        }
        if (_racked) item.SetPositionAndRotation(pile.position, pile.rotation);   // 조수가 위의 것을 가져갔으면 그 아래 것
        else Floor.Remove(fallen);
        _moving = item;
        _held.Add(item);
        _loading = _racked;
        item.gameObject.SetActive(true);
        drops.Knock(DropKind.Log, item.position, pickVolume);
        if (OnPalm)
        {
            yield return ToPalm(item, _held.Count - 1, over, pickSeconds);
            _moving = null;
            Detach();
            hand.Withdraw();
            yield break;
        }
        _moving = null;
        _from = new Pose(grip.position, item.rotation);
        _blend = 0f;
        _lifted = true;
        while (_blend < 1f) yield return null;
    }

    Transform Spare()
    {
        foreach (var s in _spares) if (!s.gameObject.activeSelf) return s;
        var made = Instantiate(log, log.parent);
        _spares.Add(made);
        return made;
    }

    /// <summary>오른손을 뻗어 item을 쥔다(over = 이 높이를 지나 위에서).</summary>
    IEnumerator Grasp(Transform item, float? over, bool swift = false)
    {
        grip.SetParent(item, false);
        grip.localPosition = _gripAt;
        var grab = hand.Grab(grip, gripRadius, new Pose(wristPosition, Quaternion.identity), straight: true, over: over, swift: swift);   // 부르는 순간 쥐는 각도(InHand)가 정해져 아래 HeldRotation이 씀
        grip.rotation = Along(item.forward);
        return grab;
    }

    /// <summary>쥐는 점을 장작에서 떼어 그 자리에 둔다(손이 장작을 따라가지 않게).</summary>
    void Detach() => grip.SetParent(transform, true);

    /// <summary>오른손의 item을 손바닥 위 i번째 자리로 옮긴다. over가 있으면 그 높이로 빠져나온 뒤 돈다.</summary>
    IEnumerator ToPalm(Transform item, int i, float? over, float seconds)
    {
        var from = new Pose(item.position, item.rotation);
        var body = left.PalmTop.rotation;
        _held.Turn(i, Quaternion.Inverse(body) * Along(body * Vector3.right) * Quaternion.Inverse(grip.localRotation));
        for (float k = 0f; k < 1f;)
        {
            k = Mathf.Min(1f, k + Time.deltaTime / seconds);
            float s = k * k * (3f - 2f * k);
            var to = _held.Slot(i, left.PalmTop, thrower.LogRadius);
            var point = over is float top ? PoseTween.Over(from.position, to.position, new Vector3(from.position.x, top, from.position.z), s) : Vector3.Lerp(from.position, to.position, s) + Vector3.up * (0.2f * s * (1f - s));
            item.SetPositionAndRotation(point, Quaternion.Slerp(from.rotation, to.rotation, over == null ? s : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(turnAfter, 1f, s))));
            if (k < 1f) yield return null;
        }
    }

    /// <summary>놓을 장작을 오른손에 쥔다. 손바닥에 쌓아 들었으면 맨 위 것을 집는다.</summary>
    IEnumerator Lead()
    {
        if (OnPalm) yield return Grasp(_held.Top, null);
        _moving = _held.Top;
        _lifted = false;
    }

    /// <summary>더미에 하나 되돌려 놓는다. 더미의 장작은 놓인 각도 그대로 남는다.</summary>
    public IEnumerator Return()
    {
        yield return Lead();
        var item = _moving;
        stock.AimFree();
        var at = Natural(new Pose(pile.position, pile.rotation));
        yield return Lower(item, at);
        Detach();
        item.gameObject.SetActive(false);
        _held.RemoveTop();
        _loading = false;
        stock.Put(at.rotation);
        drops.Knock(DropKind.Log, at.position);
        yield return hand.Release(over: stock.ClearHeight);
        yield return End();
    }

    /// <summary>든 장작을 받침대 위에서 놓을 방향으로 돌린 뒤 빈 자리 at으로 내린다(꺼낼 때와 거꾸로).</summary>
    IEnumerator Lower(Transform item, Pose at)
    {
        var from = new Pose(item.position, item.rotation);
        var above = new Vector3(at.position.x, stock.ClearHeight, at.position.z);
        for (float k = 0f; k < 1f;)
        {
            k = Mathf.Min(1f, k + Time.deltaTime / moveSeconds);
            float s = k * k * (3f - 2f * k);
            item.SetPositionAndRotation(PoseTween.Over(from.position, at.position, above, s), Quaternion.Slerp(from.rotation, at.rotation, Mathf.SmoothStep(0f, 1f, s / (1f - turnAfter))));
            if (k < 1f) yield return null;
        }
    }

    /// <summary>손을 펴서(손바닥에 쌓았으면 맨 위) 장작 하나를 놓는다. 부르는 순간 바닥용 장작 fallen으로 바뀌고, 돌려주는 것은 손이 빈손으로 돌아오는 움직임이다(아직 든 것이 있으면 null).</summary>
    public IEnumerator Drop(out Transform fallen)
    {
        _lifted = false;
        Detach();
        fallen = Floor.Add(_held.Top);
        _held.Top.gameObject.SetActive(false);
        _held.RemoveTop();
        if (Holding) return null;
        var from = OnPalm ? left : hand;
        OnPalm = false;
        return from.Release(still: true);
    }

    /// <summary>하나를 화구 입구로 밀어 내다 손을 펴며 놓는다. 장작은 밀던 속도 그대로 날아가고, 떨어지는 순간 landed를 부른다(연료 더하기).</summary>
    public IEnumerator Feed(System.Action landed)
    {
        yield return Lead();
        var item = _moving;
        var at = Natural(new Pose(mouth.position, mouth.rotation));
        var toss = thrower.Aim(at, 0f, out var spot);
        yield return thrower.Push(item, toss);
        Detach();   // 손은 입구에 남고 장작만 날아감
        var release = StartCoroutine(hand.Release());
        StartCoroutine(FollowThrough(thrower.Velocity(toss)));
        yield return thrower.Fly(item, toss, spot, () => { _held.RemoveTop(); landed(); });
        yield return release;
        yield return End();
    }

    /// <summary>손을 편 뒤 밀던 쪽으로 조금 더 나가며 멈춘다.</summary>
    IEnumerator FollowThrough(Vector3 velocity)
    {
        for (float t = 0f; t < followSeconds; t += Time.deltaTime)
        {
            grip.position += velocity * ((1f - t / followSeconds) * Time.deltaTime);
            yield return null;
        }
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

    /// <summary>조수의 손(from)에서 열린 옆 투입구 port를 지나 화구에 떨어진다. 떨어지는 순간 landed를 부르고, 그때까지 덮개는 닫히지 않는다.</summary>
    public void ThrowIn(Pose from, SidePort port, System.Action landed) => StartCoroutine(Thrown(from, port, landed));

    IEnumerator Thrown(Pose from, SidePort port, System.Action landed)
    {
        port.Begin();
        var gate = port.Gate;
        if (Vector3.Dot(from.rotation * Vector3.forward, gate.rotation * Vector3.forward) < 0f) from.rotation *= Quaternion.Euler(0f, 180f, 0f);   // 앞뒤가 같은 장작: 덜 도는 쪽으로
        if (!_thrown) _thrown = Instantiate(log, log.parent);
        _thrown.SetPositionAndRotation(from.position, from.rotation);
        _thrown.gameObject.SetActive(true);
        var toss = thrower.Aim(gate, port.ThroughWall + thrower.LogLength * 0.5f, out var spot);
        yield return thrower.Push(_thrown, toss);
        yield return thrower.Fly(_thrown, toss, spot, landed);
        port.End();
        _lent--;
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

    /// <summary>조수가 상점에서 산 장작 하나를 바로 손에 든다.</summary>
    public bool LendNew()
    {
        _lent++;
        return true;
    }

    /// <summary>손이 광석을 든 각도(OreRotation) 그대로일 때 쥐는 점의 회전(월드).</summary>
    Quaternion HeldRotation => hand.OreRotation * Quaternion.Inverse(hand.InHand);

    /// <summary>오른손을 비웠음: 손바닥에도 남은 것이 없으면 왼손을 거둔다.</summary>
    IEnumerator End()
    {
        _moving = null;
        if (Holding || !OnPalm) yield break;
        OnPalm = false;
        yield return left.Release();
    }

    void LateUpdate()
    {
        if (OnPalm) _held.Follow(left.PalmTop, thrower.LogRadius, _moving);
        if (!_lifted) return;
        var item = _held.Top;
        var rotation = HeldRotation * Quaternion.Inverse(grip.localRotation);
        var point = viewer.TransformPoint(wristPosition) + hand.WristToGrip(hand.OreRotation);
        var toGrip = Quaternion.Inverse(item.rotation) * (grip.position - item.position);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / pickSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            if (_racked)   // 받침대에서는 위로 빠져나온 뒤 돌며 다가옴
            {
                point = PoseTween.Over(_from.position, point, new Vector3(_from.position.x, stock.ClearHeight, _from.position.z), s);
                rotation = Quaternion.Slerp(_from.rotation, rotation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(turnAfter, 1f, s)));
            }
            else
            {
                point = Vector3.Lerp(_from.position, point, s);   // 바닥 장작은 광석처럼 손이 닿은 점을 직선으로
                rotation = Quaternion.Slerp(_from.rotation, rotation, s);
            }
        }
        item.SetPositionAndRotation(point - rotation * toGrip, rotation);
    }
}
