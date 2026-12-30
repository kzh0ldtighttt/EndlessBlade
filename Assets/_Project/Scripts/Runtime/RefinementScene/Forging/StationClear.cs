using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>작업을 시작하기 전에 작업면의 임시 물건(던져 놓은 것)을 하나씩 집어 옆 바닥에 떨군다. 하나라도 옮길 자리가 없으면 아무것도 건드리지 않는다.
/// 빈손이 있으면 그 손으로 집고, 두 손이 다 차 있으면 물건만 들려 옮겨진다. 언제 치울지는 WorkMode, 자리는 SetDownSpot, 소리·반동은 DropImpact.</summary>
public class StationClear : MonoBehaviour
{
    [SerializeField] LooseItems loose;
    [SerializeField] SetDownSpot setDown;
    [SerializeField] DropImpact drops;
    [SerializeField] PartCarry parts;
    [SerializeField] PlayerRig player;
    [SerializeField] HandReach right, left;
    [Tooltip("집을 때 오른손목의 카메라 기준 위치(m, 왼손은 좌우 반대). HandCarry와 같은 값")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [Tooltip("손가락으로 감싸는 반지름 범위(m)")]
    [SerializeField] Vector2 gripRadius = new Vector2(0.012f, 0.045f);
    [Tooltip("떨구기 전에 집어 올리는 높이(m)")]
    [SerializeField, Min(0f)] float raise = 0.12f;
    [SerializeField, Min(0.05f)] float raiseSeconds = 0.18f;

    const float StandHalf = 0.35f;   // 작업자가 설 자리에 비워 둘 반폭(m)

    readonly List<LooseItems.Item> _items = new List<LooseItems.Item>();
    readonly List<SetDownSpot.Landing> _spots = new List<SetDownSpot.Landing>();

    /// <summary>치울 물건이 있음(마지막 Plan 기준).</summary>
    public bool Any => _items.Count > 0;

    /// <summary>body를 치우는 중.</summary>
    public bool Moving(Transform body)
    {
        foreach (var i in _items) if (i.Body == body) return true;
        return false;
    }

    /// <summary>station 위에서 치울 물건과 옮길 자리를 정한다. 옮길 자리가 없는 물건이 있으면 false.</summary>
    /// <param name="keep">치우지 않을 가공 재료</param>
    /// <param name="stand">작업자가 옮겨 설 자리(없으면 지금 자리)</param>
    /// <param name="only">있으면 이 자리와 겹치는 물건만 치움</param>
    public bool Plan(WorkStation station, OreView keep, Pose? stand, Footprint? only)
    {
        _items.Clear();
        _spots.Clear();
        setDown.Begin();
        foreach (var item in loose.All())
        {
            if ((keep && item.Body == keep.transform) || loose.StationUnder(item.Touch) != station) continue;
            if (only is Footprint f && !f.Overlaps(Footprint.At(SetDownSpot.SizeOf(item.Body), new Pose(item.Body.position, item.Body.rotation)))) continue;
            _items.Add(item);
        }
        if (_items.Count == 0) return true;
        KeepWayClear(player.transform.position, stand is Pose p ? p.position : player.transform.position);
        foreach (var item in _items)
        {
            if (!setDown.Beside(item.Body, loose.TopAt(item.Touch.bounds.center), raise, out var spot)) { _items.Clear(); return false; }
            _spots.Add(spot);
        }
        return true;
    }

    /// <summary>지금 선 자리에서 작업 자리까지는 비워 둔다.</summary>
    void KeepWayClear(Vector3 from, Vector3 to)
    {
        var way = new Vector2(to.x - from.x, to.z - from.z);
        setDown.Reserve(new Footprint(new Vector2(from.x + to.x, from.z + to.z) * 0.5f, new Vector2(StandHalf, StandHalf + way.magnitude * 0.5f), Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg));
    }

    /// <summary>Plan에서 정한 물건을 차례로 옮긴다. 모두 바닥에 자리 잡으면 끝난다.</summary>
    public IEnumerator Run(bool rightFree, bool leftFree)
    {
        var hand = rightFree ? right : leftFree ? left : null;
        foreach (var item in _items) if (item.Part != null) parts.Floor.Claim(item.Part);   // 옮기는 동안 조수가 가져가지 않게
        var falls = new List<Coroutine>();
        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var grip = hand ? new GameObject("ClearGrip").transform : null;
            if (hand) yield return Grab(hand, grip, item.Body, _spots[i].bounds);
            yield return PoseTween.Move(item.Body, item.Body.position + Vector3.up * raise, item.Body.rotation, raiseSeconds, 0f);
            if (hand) grip.SetParent(null, true);   // 손은 놓은 자리에 남고 물건만 떨어짐
            falls.Add(StartCoroutine(Fall(item, _spots[i])));
            if (!hand) continue;
            yield return hand.Release(still: true);
            Destroy(grip.gameObject);
        }
        foreach (var f in falls) yield return f;
        _items.Clear();
        Physics.SyncTransforms();
    }

    IEnumerator Fall(LooseItems.Item item, SetDownSpot.Landing spot)
    {
        yield return drops.Drop(item.Body, spot, item.Kind);
        if (item.Part != null) parts.Floor.Add(item.Part);
    }

    /// <summary>물건 가운데를 긴 쪽을 가로질러, 손이 가장 덜 꺾이는 방향으로 감싼다.</summary>
    IEnumerator Grab(HandReach hand, Transform grip, Transform item, Bounds bounds)
    {
        grip.position = item.position + item.rotation * bounds.center;
        grip.SetParent(item, true);
        var wrist = hand == right ? wristPosition : Vector3.Scale(wristPosition, new Vector3(-1f, 1f, 1f));
        bool wide = bounds.size.x > bounds.size.z;
        float radius = Mathf.Clamp(Mathf.Min(wide ? bounds.size.z : bounds.size.x, bounds.size.y) * 0.5f, gripRadius.x, gripRadius.y);
        var grab = hand.Grab(grip, radius, new Pose(wrist, Quaternion.identity), straight: true);   // 부르는 순간 쥐는 각도(InHand)가 정해짐
        var natural = hand.OreRotation * Quaternion.Inverse(hand.InHand);
        var from = natural * Vector3.forward;
        var along = item.rotation * (wide ? Vector3.right : Vector3.forward);
        grip.rotation = Quaternion.FromToRotation(from, Vector3.Dot(along, from) < 0f ? -along : along) * natural;
        return grab;
    }
}
