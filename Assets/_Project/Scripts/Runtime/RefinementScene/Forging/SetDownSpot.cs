using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>손에 든 물건을 보는 쪽으로 가볍게 던졌을 때 날아가는 길(TossFlight)과 누울 자리를 물건마다 정한다. 닿은 자리가 다른 물건과 겹치거나 걸어가서 집을 수 없으면 가장 가까운 빈 자리로 휜다.
/// 벽·설비를 지나지 않고, 놓인 물건·같이 던진 물건과 겹치지 않으며, 다시 집을 수 있는 자리만 준다. 입력이 들어왔을 때만 부른다.</summary>
public class SetDownSpot : MonoBehaviour
{
    public struct Landing
    {
        public Pose pose;
        /// <summary>물건 상자(물건 자세 기준 m).</summary>
        public Bounds bounds;
        public TossFlight flight;
        /// <summary>바닥에서 차지하는 크기(물건 로컬 x, z).</summary>
        public Rect Size => Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
    }

    [SerializeField] OreSet ores;
    [SerializeField] WorkMode work;
    [SerializeField] PlayerRig player;
    [Tooltip("1인칭 카메라(던지는 방향)")]
    [SerializeField] Transform view;
    [Tooltip("보는 방향으로 던지는 속도(m/s). 클수록 멀리")]
    [SerializeField, Min(0f)] float speed = 2.6f;
    [Tooltip("던진 물건에 걸리는 중력(m/s²). 클수록 빨리 떨어짐")]
    [SerializeField, Min(1f)] float gravity = 16f;
    [Tooltip("닿은 자리를 못 쓰고 둘레에도 빈 자리가 없을 때 대신 찾는 자리(발 앞 m)")]
    [SerializeField, Min(0f)] float nearest = 0.5f;

    const float WalkSlack = 0.5f;   // 착지 지점과 걸을 수 있는 바닥 사이(이 안에 서면 숙여서 닿음)
    const float Skin = 0.01f;       // 스치는 것은 겹침으로 보지 않음
    static readonly Collider[] Overlaps = new Collider[64];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly float[] Rings = { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.8f, 1f, 1.3f };

    readonly List<Footprint> _taken = new List<Footprint>();   // 이번에 같이 던지는 물건들의 자리
    NavMeshPath _path;

    void Awake() => _path = new NavMeshPath();

    /// <summary>한 번에 놓을 물건들의 자리를 새로 찾기 시작한다.</summary>
    public void Begin()
    {
        _taken.Clear();
        Physics.SyncTransforms();
    }

    /// <summary>든 물건 item을 보는 쪽(좌우로 fan도 비켜)으로 던진 길과 누울 자리. 안전한 자리가 없으면 false.</summary>
    public bool Toss(Transform item, float fan, out Landing landing)
    {
        var bounds = Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var feet = player.transform.position;
        float heading = Heading(item);
        var lying = Lay(ore, bounds, feet, heading);
        Func<Vector3, Quaternion, bool> blocked = (center, rotation) => Obstructed(center, rotation, bounds.extents);
        var flight = TossFlight.Throw(item.position + item.rotation * bounds.center, item.rotation, lying.rotation,
            Quaternion.Euler(0f, fan, 0f) * view.forward * speed, gravity, (lying.position + lying.rotation * bounds.center).y, feet, blocked);
        if (flight == null) return false;
        var end = new Vector3(flight.End.x, feet.y, flight.End.z);
        var result = flight;
        Func<Vector3, Pose, bool> reachable = (at, pose) =>
        {
            result = flight.Bent(at - end, pose.rotation);
            return result.ClearerThan(flight, blocked);
        };
        if (!Settle(ore, bounds, heading, end, reachable, out landing.pose)
            && !Settle(ore, bounds, heading, feet + Quaternion.Euler(0f, view.eulerAngles.y, 0f) * Vector3.forward * nearest, reachable, out landing.pose)) return false;
        landing.flight = result;
        return true;
    }

    /// <summary>at 둘레에서 item을 눕혀 둘 빈 자리(조수가 도로 내려놓을 때).</summary>
    public bool RestNear(Transform item, Vector3 at, out Pose pose)
    {
        Physics.SyncTransforms();   // _taken은 그대로: 지금 날아가는 물건의 착지 자리를 피함
        var bounds = Measure(item, out var ore);
        return Settle(ore, bounds, Heading(item), at, (_, __) => true, out pose);
    }

    /// <summary>at에서 가까운 순서로, 걸어가 집을 수 있고 비어 있으며 accept(바닥 점, 자세)를 통과하는 자리.</summary>
    bool Settle(OreView ore, Bounds bounds, float heading, Vector3 at, Func<Vector3, Pose, bool> accept, out Pose pose)
    {
        var size = new Landing { bounds = bounds }.Size;
        foreach (float ring in Rings)
            for (int d = 0; d < (ring == 0f ? 1 : 8); d++)
            {
                var spot = at + Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward * ring;
                if (!Walkable(spot)) continue;
                for (int k = 0; k < 4; k++)   // 좁으면 돌려서
                {
                    pose = Lay(ore, bounds, spot, heading + k * 45f);
                    var body = Footprint.At(size, pose);
                    if (Taken(body) || !Free(pose, bounds) || !accept(spot, pose)) continue;
                    _taken.Add(body);
                    return true;
                }
            }
        pose = default;
        return false;
    }

    /// <summary>들고 있던 방향에서 눕히기만 한 수평 각도(도).</summary>
    static float Heading(Transform item) => (Quaternion.FromToRotation(item.up, Vector3.up) * item.rotation).eulerAngles.y;

    /// <summary>플레이어가 at 곁까지 걸어가 벽·설비에 막히지 않고 집을 수 있음.</summary>
    bool Walkable(Vector3 at)
    {
        if (!NavMesh.SamplePosition(at, out var near, WalkSlack, NavMesh.AllAreas) || !NavMesh.SamplePosition(player.transform.position, out var from, WalkSlack, NavMesh.AllAreas)) return false;
        if (!NavMesh.CalculatePath(from.position, near.position, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete) return false;
        var low = new Vector3(near.position.x, at.y, near.position.z) + Vector3.up * 0.1f;
        var way = at + Vector3.up * 0.1f - low;
        int n = Physics.RaycastNonAlloc(low, way.normalized, Hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Loose(Hits[i].collider)) return false;
        return true;
    }

    /// <summary>물건 가운데가 at(바닥 점)에 오게 눕힌 자세. 가드가 칼날보다 아래로 나오면 가드와 칼끝이 함께 닿게 기울인다.</summary>
    static Pose Lay(OreView ore, Bounds bounds, Vector3 at, float yaw)
    {
        float drop = 0f, tip = 0f, length = 1f;
        if (ore && ore.IsLong)
        {
            var shape = ore.ShapeBounds;
            drop = Mathf.Max(0f, shape.min.y - bounds.min.y);
            tip = drop > 0f ? shape.min.z : 0f;
            length = shape.size.z;
        }
        var rotation = Quaternion.Euler(Mathf.Atan2(drop, length) * Mathf.Rad2Deg, yaw, 0f);
        var center = rotation * bounds.center;
        float low = (rotation * new Vector3(0f, bounds.min.y, tip)).y;
        return new Pose(new Vector3(at.x - center.x, at.y - low, at.z - center.z), rotation);
    }

    bool Taken(in Footprint body)
    {
        foreach (var t in _taken) if (t.Overlaps(body)) return true;
        return false;
    }

    /// <summary>pose에 놓은 물건 상자가 아무것과도 겹치지 않음(손에 든 것은 뺌).</summary>
    bool Free(Pose pose, Bounds bounds)
    {
        int n = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * bounds.center, bounds.extents, Overlaps, pose.rotation, ~0, QueryTriggerInteraction.Ignore);   // 벽 충돌 상자(CarryBlocker)는 조준 광선이 무시하는 레이어라 모든 레이어를 봄
        for (int i = 0; i < n; i++) if (!Held(Overlaps[i])) return false;
        return true;
    }

    /// <summary>날아가는 물건 상자가 벽이나 설비와 겹침(옮길 수 있는 물건은 지나감).</summary>
    bool Obstructed(Vector3 center, Quaternion rotation, Vector3 extents)
    {
        int n = Physics.OverlapBoxNonAlloc(center, Vector3.Max(extents - Vector3.one * Skin, Vector3.one * 0.005f), Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Loose(Overlaps[i])) return true;
        return false;
    }

    /// <summary>설비가 아니라 옮길 수 있는 것(광석·집게·망치·장작·바닥 파츠).</summary>
    bool Loose(Collider c)
    {
        if (c == work.TongsTouch || c == work.HammerTouch || work.FindLog(c) || work.OnFloorPart(c)) return true;
        for (int i = 0; i < ores.Count; i++) if (c.transform.IsChildOf(ores[i].transform)) return true;
        return false;
    }

    /// <summary>지금 들고 있는 재료·도구(든 장작·파츠에는 켜진 콜라이더가 없음).</summary>
    bool Held(Collider c)
    {
        var item = work.HeldItem;
        return (item && c.transform.IsChildOf(item)) || (c == work.TongsTouch && AimRules.Has(work.Hands, HandState.Tongs)) || (c == work.HammerTouch && AimRules.Has(work.Hands, HandState.Hammer));
    }

    /// <summary>보이는 전체 크기(물건 자세 기준 m, 가드·손잡이 포함).</summary>
    static Bounds Measure(Transform item, out OreView ore)
    {
        bool any = item.TryGetComponent(out ore);
        var result = any ? ore.ShapeBounds : default;
        var toItem = Matrix4x4.TRS(item.position, item.rotation, Vector3.one).inverse;
        foreach (var r in item.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled) continue;
            var b = r.localBounds;
            var m = toItem * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (any) result.Encapsulate(p); else result = new Bounds(p, Vector3.zero);
                any = true;
            }
        }
        return result;
    }
}
