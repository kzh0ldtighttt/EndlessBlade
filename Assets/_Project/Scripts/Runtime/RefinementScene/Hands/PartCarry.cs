using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>가드·핸들·보석을 들고 다니기. 하나는 오른손에 쥐고(보석은 엄지·검지 끝으로 집음), 두 번째를 집으면 둘 다 위로 편 왼손바닥에 쌓으며 모두 Max개까지 든다.
/// 트레이에서 집는 순간 재고(PartShelf)가 하나 줄고 되돌려 놓은 순간 하나 는다. 바닥의 파츠는 Floor가 갖고 있고, 언제 집고 놓을지는 WorkMode가 정한다.</summary>
[DefaultExecutionOrder(100)]
public class PartCarry : MonoBehaviour
{
    public const int Max = 5;

    [SerializeField] HandReach right, left;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [SerializeField] AssemblyBench bench;
    [Tooltip("트레이에 되돌려 놓는 소리")]
    [SerializeField] DropImpact drops;
    [Tooltip("하나를 들 때 오른손목의 카메라 기준 위치(m). HandCarry와 같은 값")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [Tooltip("손가락으로 감싸는 반지름 범위(m)")]
    [SerializeField] Vector2 gripRadius = new Vector2(0.012f, 0.045f);
    [Tooltip("보석을 손끝으로 들 때 손가락 사이 점의 카메라 기준 위치(m)")]
    [SerializeField] Vector3 pinchPosition = new Vector3(0.17f, -0.19f, 0.56f);
    [Tooltip("보석을 집는 손가락이 아래로 숙인 각도(도): 집을 때, 들고 다닐 때")]
    [SerializeField] Vector2 pinchPitch = new Vector2(50f, 15f);
    [Tooltip("보석을 집는 손가락이 안쪽으로 향한 각도(도)")]
    [SerializeField, Range(0f, 60f)] float pinchInward = 20f;
    [Tooltip("엄지와 검지로 집는 두께의 반(m) 범위")]
    [SerializeField] Vector2 pinchRadius = new Vector2(0.006f, 0.025f);
    [Tooltip("손바닥에 쌓을 때 하나씩 번갈아 비트는 각도(도)")]
    [SerializeField, Range(0f, 45f)] float stackTurn = 8f;
    [SerializeField, Min(0.05f)] float moveSeconds = 0.33f;
    [Tooltip("집은 보석을 드는 자리나 손바닥까지 옮기는 시간(초). 가드·핸들과 놓을 때는 moveSeconds")]
    [SerializeField, Min(0.05f)] float gemSeconds = 0.2f;
    [Tooltip("보석을 집을 때 소리 크기(놓는 소리와 같은 음원)")]
    [SerializeField, Range(0f, 1f)] float gemVolume = 0.4f;

    readonly List<LoosePart> _held = new List<LoosePart>();
    Transform _grip;   // 오른손이 쥔 점(쥔 파츠의 자식)
    Pose _from;
    float _blend, _liftSeconds;
    bool _lifted, _pinching;   // _pinching: 오른손이 보석을 손끝으로 집음

    /// <summary>바닥에 놓인 파츠.</summary>
    public LooseParts Floor { get; } = new LooseParts();
    public int Count => _held.Count;
    public LoosePart this[int i] => _held[i];
    public bool Full => _held.Count >= Max;
    /// <summary>왼손바닥에 쌓아 듦(아니면 오른손에 하나).</summary>
    public bool OnPalm { get; private set; }
    /// <summary>든 것 가운데 트레이에 자리가 있는 파츠가 있음.</summary>
    public bool CanStore
    {
        get
        {
            foreach (var p in _held) if (bench.Shelf.Room(p.Part) > 0) return true;
            return false;
        }
    }

    /// <summary>touch의 파츠(바닥이나 트레이)를 집는다. 재고는 손이 닿은 순간에 옮기고, 그때까지 다른 쪽이 먼저 가져갔으면 빈손으로 돌아온다. 보석은 기다림 없이 빠르게 집는다.</summary>
    public IEnumerator Take(Collider touch)
    {
        var part = Floor.Find(touch);
        bool fallen = part != null;
        if (!fallen)
        {
            var pick = bench.PickOf(touch);
            if (pick == null || !bench.Shelf.Has(pick.part)) yield break;
            part = LoosePart.Copy(pick.part, pick.touch.transform);
            part.Body.gameObject.SetActive(false);   // 닿을 때까지는 트레이의 것이 보임
        }
        bool gem = part.Part.slot == PartSlot.Ornament;
        float seconds = gem ? gemSeconds : moveSeconds;
        if (_held.Count == 1 && !OnPalm)
        {
            if (gem) left.OfferNow(); else yield return left.Offer();
            _lifted = false;
            yield return Stack(_held[0], 0, seconds);
            OnPalm = true;
            if (!gem) yield return right.Release();
        }
        yield return Grab(part);
        if (!(fallen ? Floor.Claim(part) : bench.Shelf.Borrow(part.Part)))
        {
            _grip.SetParent(null, true);
            if (!fallen) part.Destroy();
            yield return right.Release();
            yield break;
        }
        part.Body.gameObject.SetActive(true);
        if (gem) drops.Knock(DropKind.Part, part.Body.position, gemVolume);
        if (_held.Count == 0)
        {
            _held.Add(part);
            yield return Lift(seconds);
            yield break;
        }
        yield return Stack(part, _held.Count, seconds);
        _held.Add(part);
        if (gem) right.Withdraw(); else yield return right.Release();
    }

    /// <summary>자리가 있는 파츠를 위에서부터 트레이 제자리에 되돌려 놓는다. 자리가 없는 것은 계속 든다.</summary>
    public IEnumerator Store()
    {
        for (int i = _held.Count - 1; i >= 0; i--)
        {
            var part = _held[i];
            if (bench.Shelf.Room(part.Part) <= 0) continue;
            _lifted = false;
            _held.RemoveAt(i);
            var home = part.Over(bench.PickOf(part.Part).touch.transform);
            yield return Move(part, () => home, moveSeconds);
            if (!bench.Shelf.Return(part.Part))   // 옮기는 사이 조수가 채움
            {
                _held.Insert(i, part);
                if (!OnPalm) yield return Lift(moveSeconds);
                continue;
            }
            if (_grip) _grip.SetParent(null, true);   // 손이 아직 쥔 점을 따라가는 중
            drops.Knock(DropKind.Part, home.position);
            part.Destroy();
        }
        if (_held.Count > 0) yield break;
        var hand = OnPalm ? left : right;
        OnPalm = false;
        yield return hand.Release();
    }

    /// <summary>든 파츠 part를 놓는다. 부르는 순간 손에서 풀리고, 돌려주는 것은 손이 빈손으로 돌아오는 움직임이다(아직 든 것이 있으면 null). part는 바닥에 닿은 뒤 Floor에 넣을 것.</summary>
    public IEnumerator Drop(LoosePart part)
    {
        _held.Remove(part);
        if (_held.Count > 0) return null;
        var hand = OnPalm ? left : right;
        OnPalm = _lifted = false;
        return hand.Release(still: true);
    }

    /// <summary>오른손을 뻗어 파츠 가운데를 긴 쪽을 가로질러 감싼다. 손이 가장 덜 꺾이는 방향으로 쥔다.</summary>
    IEnumerator Grab(LoosePart part)
    {
        if (!_grip) _grip = new GameObject("PartCarryGrip").transform;
        _grip.SetParent(part.Body, false);
        _pinching = part.Part.slot == PartSlot.Ornament;
        if (_pinching)
        {
            _grip.localPosition = Vector3.up * (part.Size.y * 0.25f);   // 위쪽 절반을 집어 손끝이 바닥에 덜 묻힘
            _grip.rotation = Quaternion.Euler(0f, viewer.eulerAngles.y, 0f) * Quaternion.Euler(pinchPitch.x, -pinchInward, 0f);
            return right.Pinch(_grip, _grip.forward, _grip.up, Mathf.Clamp(Mathf.Min(part.Size.x, part.Size.y) * 0.5f, pinchRadius.x, pinchRadius.y), pick: true, fine: true, swift: true);
        }
        _grip.localPosition = Vector3.zero;
        float radius = Mathf.Clamp(Mathf.Min(part.Size.x, part.Size.y) * 0.5f, gripRadius.x, gripRadius.y);
        var grab = right.Grab(_grip, radius, new Pose(wristPosition, Quaternion.identity), straight: true);   // 부르는 순간 쥐는 각도(InHand)가 정해져 아래 Natural이 씀
        var from = Natural * Vector3.forward;
        var along = Vector3.Dot(part.Body.forward, from) < 0f ? -part.Body.forward : part.Body.forward;
        _grip.rotation = Quaternion.FromToRotation(from, along) * Natural;
        return grab;
    }

    IEnumerator Lift(float seconds)
    {
        _liftSeconds = seconds;
        _from = new Pose(_held[0].Body.position, _held[0].Body.rotation);
        _blend = 0f;
        _lifted = true;
        while (_blend < 1f) yield return null;
    }

    IEnumerator Move(LoosePart part, System.Func<Pose> to, float seconds)
    {
        var from = new Pose(part.Body.position, part.Body.rotation);
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            float s = t * t * (3f - 2f * t);
            var end = to();
            part.Body.SetPositionAndRotation(Vector3.Lerp(from.position, end.position, s) + Vector3.up * (0.2f * s * (1f - s)), Quaternion.Slerp(from.rotation, end.rotation, s));
            if (t < 1f) yield return null;
        }
    }

    /// <summary>손바닥 위 i번째로 옮긴다. 긴 쪽의 두 방향 가운데 지금 든 각도에서 덜 도는 쪽으로.</summary>
    IEnumerator Stack(LoosePart part, int i, float seconds)
    {
        float turn = i % 2 == 0 ? stackTurn : -stackTurn;
        if (_pinching)   // 손끝으로 든 보석은 돌리지 않고 그대로 얹음(손목이 꺾이지 않게)
        {
            part.Yaw = Mathf.DeltaAngle(left.PalmTop.rotation.eulerAngles.y, part.Body.eulerAngles.y);
            return Move(part, () => Slot(i, part), seconds);
        }
        part.Yaw = 90f + turn;
        float angle = Quaternion.Angle(part.Body.rotation, Slot(i, part).rotation);
        part.Yaw = turn - 90f;
        if (Quaternion.Angle(part.Body.rotation, Slot(i, part).rotation) > angle) part.Yaw = 90f + turn;
        return Move(part, () => Slot(i, part), seconds);
    }

    /// <summary>손바닥 위 i번째 파츠의 자세: 아래 것들 위에 얹고 긴 쪽을 옆으로.</summary>
    Pose Slot(int i, LoosePart part)
    {
        var palm = left.PalmTop;
        float height = 0f;
        for (int k = 0; k < i; k++) height += _held[k].Size.y;
        return new Pose(palm.position + Vector3.up * (height + part.Size.y * 0.5f), palm.rotation * Quaternion.Euler(0f, part.Yaw, 0f));
    }

    /// <summary>들고 다닐 때 쥐는 점의 회전(월드): 손이 광석을 든 각도 그대로, 보석은 손끝이 앞을 향하게.</summary>
    Quaternion Natural => _pinching ? viewer.rotation * Quaternion.Euler(pinchPitch.y, -pinchInward, 0f) : right.OreRotation * Quaternion.Inverse(right.InHand);

    void LateUpdate()
    {
        if (OnPalm)
        {
            for (int i = 0; i < _held.Count; i++)
            {
                var slot = Slot(i, _held[i]);
                _held[i].Body.SetPositionAndRotation(slot.position, slot.rotation);
            }
            return;
        }
        if (!_lifted) return;
        var rotation = Natural * Quaternion.Inverse(_grip.localRotation);
        var point = _pinching ? viewer.TransformPoint(pinchPosition) : viewer.TransformPoint(wristPosition) + right.WristToGrip(right.OreRotation);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / _liftSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            point = Vector3.Lerp(_from.position, point, s);
            rotation = Quaternion.Slerp(_from.rotation, rotation, s);
        }
        _held[0].Body.SetPositionAndRotation(point, rotation);
    }
}
