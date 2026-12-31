using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>손에 든 물건을 보는 쪽으로 가볍게 놓았을 때 날아가는 길(TossFlight)과 멈출 자리를 물건마다 정한다. 손을 떠난 순간의 회전은 끝까지 그대로다.
/// 길이 받칠 수 있는 설비 윗면(RestTop)에 닿으면 닿은 그 자리에 둔다. 거기가 좁거나 다른 물건에 막혀 받치지 못하면 미끄러져 곁의 바닥으로 떨어진다(상판의 다른 자리로 옮기지 않음).
/// 바닥에서는 다른 물건과 겹치거나 걸어가서 집을 수 없는 자리면 가장 가까운 빈 자리로 휜다. 입력이 들어왔을 때만 부른다.</summary>
public class SetDownSpot : MonoBehaviour
{
    public struct Landing
    {
        public Pose pose;
        /// <summary>물건 상자(물건 자세 기준 m).</summary>
        public Bounds bounds;
        public TossFlight flight;
        /// <summary>위에서 본 크기(Footprint.At에 pose와 함께 줌).</summary>
        public Rect Size => Footprint.Shadow(bounds, pose.rotation);
    }

    [SerializeField] OreSet ores;
    [SerializeField] WorkMode work;
    [SerializeField] PlayerRig player;
    [Tooltip("던져 놓은 물건과 물건을 받칠 수 있는 윗면")]
    [SerializeField] LooseItems loose;
    [Tooltip("조준 판정용이라 물건이 지나가도 되는 상자(화로 앞 빈 공간을 덮는 상자. 화로 본체는 CarryBlocker가 막음)")]
    [SerializeField] Collider[] notSolid;
    [Tooltip("1인칭 카메라(던지는 방향)")]
    [SerializeField] Transform view;
    [Tooltip("보는 방향으로 던지는 속도(m/s). 클수록 멀리. 위를 봐도 솟지 않고 같은 거리에 떨어짐")]
    [SerializeField, Min(0f)] float speed = 2.6f;
    [Tooltip("던진 물건에 걸리는 중력(m/s²). 클수록 빨리 떨어짐")]
    [SerializeField, Min(1f)] float gravity = 16f;
    [Tooltip("닿은 자리를 못 쓰고 둘레에도 빈 자리가 없을 때 대신 찾는 자리(발 앞 m)")]
    [SerializeField, Min(0f)] float nearest = 0.5f;

    const float WalkSlack = 0.5f;   // 착지 지점과 걸을 수 있는 바닥 사이(이 안에 서면 숙여서 닿음)
    const float Skin = 0.01f;       // 스치는 것은 겹침으로 보지 않음
    static readonly Collider[] Overlaps = new Collider[64];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    const int Body = 2;             // CarryBlocker(실제 몸체 모양 충돌)
    const float TopReach = 0.95f;   // 설비 위 물건과 설 수 있는 바닥 사이
    static readonly float[] Rings = { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.8f, 1f, 1.3f };
    static readonly float[] BesideRings = { 0.4f, 0.55f, 0.7f, 0.85f, 1f, 1.2f, 1.4f, 1.7f, 2f, 2.4f };

    static readonly List<Vector3> Points = new List<Vector3>();
    readonly List<Footprint> _taken = new List<Footprint>();   // 이번에 같이 던지는 물건들의 자리
    NavMeshPath _path;

    void Awake() => _path = new NavMeshPath();

    /// <summary>한 번에 놓을 물건들의 자리를 새로 찾기 시작한다.</summary>
    public void Begin()
    {
        _taken.Clear();
        Physics.SyncTransforms();
    }

    /// <summary>body 자리에는 놓지 않는다(작업자가 설 자리 등). Begin 뒤에 부른다.</summary>
    public void Reserve(in Footprint body) => _taken.Add(body);

    /// <summary>든 물건 item을 보는 쪽(좌우로 fan도 비켜)으로 놓은 길과 멈출 자리. 안전한 자리가 없으면 false.</summary>
    public bool Toss(Transform item, float fan, out Landing landing)
    {
        var bounds = Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var feet = player.transform.position;
        var rotation = item.rotation;
        var center = item.position + rotation * bounds.center;
        float low = Low(item, ore, center);
        Func<Vector3, bool> blocked = at => Obstructed(at, rotation, bounds.extents, low);
        RestTop hit = null;
        var rest = default(Pose);
        bool slipped = false;   // 받치지 못하는 윗면에 닿음: 그 뒤로는 상판의 다른 자리에도 멈추지 않고 바닥까지
        var flight = TossFlight.Throw(center, rotation, Quaternion.Euler(0f, fan, 0f) * view.forward * speed, gravity, feet.y + low, feet, blocked, (from, to) =>
        {
            if (slipped) return float.NaN;
            foreach (var t in loose.Tops)
            {
                float y = t.Height + low;
                if (!t.Catches || to.y > y || from.y < y - 1e-3f) continue;
                var at = TossFlight.Crossing(from, to, y);
                if (!t.Over(at)) continue;
                rest = new Pose(at - rotation * bounds.center, rotation);
                if (Supported(t, rest, bounds, low, at)) { hit = t; return y; }
                slipped = true;
            }
            return float.NaN;
        });
        if (flight == null) return false;
        if (hit)
        {
            landing.pose = rest;
            landing.flight = flight;
            _taken.Add(Footprint.At(landing.Size, rest));
            return true;
        }
        TossFlight result = null;
        var end = new Vector3(flight.End.x, feet.y, flight.End.z);
        Func<Vector3, Pose, bool> reachable = (at, pose) =>
        {
            result = flight.Bent(new Vector3(at.x - end.x, 0f, at.z - end.z));
            return result.ClearerThan(flight, blocked);
        };
        Func<Vector3, int, Pose> stand = Kept(rotation, bounds, low);
        if (!Settle(stand, 1, bounds, end, reachable, out landing.pose, Rings)
            && !Settle(stand, 1, bounds, feet + Quaternion.Euler(0f, view.eulerAngles.y, 0f) * Vector3.forward * nearest, reachable, out landing.pose, Rings)) return false;
        landing.flight = result;
        return true;
    }

    /// <summary>윗면 t가 닿은 그 자리(물건 가운데 at)에서 물건을 받침: 떨어지지 않을 만큼 걸치고, 비어 있고, 다시 집을 수 있음.</summary>
    bool Supported(RestTop t, Pose pose, Bounds bounds, float low, Vector3 at)
    {
        var size = Footprint.Shadow(bounds, pose.rotation);
        return t.Stable(size, pose) && !Taken(Footprint.At(size, pose)) && Free(pose, bounds, t, low) && Approach(at, TopReach, out _);
    }

    /// <summary>놓이는 점 위에 회전 그대로 세운 자세. low = 가운데에서 가장 낮은 점까지.</summary>
    static Func<Vector3, int, Pose> Kept(Quaternion rotation, Bounds bounds, float low) => (spot, _) => new Pose(spot + Vector3.up * low - rotation * bounds.center, rotation);

    /// <summary>윗면 from에 놓인 item을 raise만큼 집어 올린 뒤 가장 가까운 빈 바닥으로 떨구는 길과 자리. 없으면 false.</summary>
    public bool Beside(Transform item, RestTop from, float raise, out Landing landing)
    {
        var bounds = Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var center = item.position + item.rotation * bounds.center + Vector3.up * raise;
        var rotation = item.rotation;
        float low = Low(item, ore, item.position + rotation * bounds.center);
        TossFlight flight = null;
        Func<Vector3, bool> blocked = at => Obstructed(at, rotation, bounds.extents, low, from);
        if (!Settle(Kept(rotation, bounds, low), 1, bounds, new Vector3(center.x, player.transform.position.y, center.z), (_, pose) =>
        {
            flight = TossFlight.Down(center, pose.position + rotation * bounds.center, rotation, gravity);
            return !flight.Hits(blocked);
        }, out landing.pose, BesideRings)) return false;
        landing.flight = flight;
        return true;
    }

    /// <summary>item의 가운데가 at 위에 오게 yaw 방향으로 눕힌 자세와 그때 차지하는 크기·높이.</summary>
    public static Pose Lie(Transform item, Vector3 at, float yaw, out Rect size, out float height)
    {
        var bounds = Measure(item, out var ore);
        size = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
        height = bounds.size.y;
        return Lay(ore, bounds, at, yaw);
    }

    /// <summary>at 둘레에서 item을 눕혀 둘 빈 자리(조수가 도로 내려놓을 때).</summary>
    public bool RestNear(Transform item, Vector3 at, out Pose pose)
    {
        Physics.SyncTransforms();   // _taken은 그대로: 지금 날아가는 물건의 착지 자리를 피함
        var bounds = Measure(item, out var ore);
        float heading = Heading(item);
        return Settle((spot, k) => Lay(ore, bounds, spot, heading + k * 45f), 4, bounds, at, (_, __) => true, out pose, Rings);
    }

    /// <summary>at에서 rings 거리 순서로, 걸어가 집을 수 있고 비어 있으며 accept(놓이는 점, 자세)를 통과하는 바닥 자리. lay(놓이는 점, 몇 번째 방향)를 turns번까지 해 본다.</summary>
    bool Settle(Func<Vector3, int, Pose> lay, int turns, Bounds bounds, Vector3 at, Func<Vector3, Pose, bool> accept, out Pose pose, float[] rings)
    {
        foreach (float ring in rings)
            for (int d = 0; d < (ring == 0f ? 1 : 8); d++)
            {
                var spot = at + Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward * ring;
                if (!Walkable(spot)) continue;
                for (int k = 0; k < turns; k++)
                {
                    pose = lay(spot, k);
                    var body = Footprint.At(Footprint.Shadow(bounds, pose.rotation), pose);
                    if (Taken(body) || !Free(pose, bounds) || !accept(spot, pose)) continue;
                    _taken.Add(body);
                    return true;
                }
            }
        pose = default;
        return false;
    }

    /// <summary>지금 회전에서 center부터 보이는 가장 낮은 점까지의 높이. 기울어진 물건은 상자 모서리가 비어 있어 실제 꼭짓점으로 잰다.</summary>
    static float Low(Transform item, OreView ore, Vector3 center)
    {
        float low = float.MaxValue;
        if (ore) foreach (var p in ore.ShapePoints) low = Mathf.Min(low, (item.rotation * p).y + item.position.y);
        foreach (var filter in item.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.TryGetComponent(out MeshRenderer r) || !r.enabled || !filter.sharedMesh) continue;
            var m = filter.transform.localToWorldMatrix;
            if (filter.sharedMesh.isReadable) filter.sharedMesh.GetVertices(Points);
            else
            {
                var b = filter.sharedMesh.bounds;
                Points.Clear();
                for (int i = 0; i < 8; i++) Points.Add(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
            }
            foreach (var p in Points) low = Mathf.Min(low, m.m10 * p.x + m.m11 * p.y + m.m12 * p.z + m.m13);
        }
        return low < float.MaxValue ? center.y - low : 0f;
    }

    /// <summary>들고 있던 방향에서 눕히기만 한 수평 각도(도).</summary>
    static float Heading(Transform item) => (Quaternion.FromToRotation(item.up, Vector3.up) * item.rotation).eulerAngles.y;

    /// <summary>플레이어가 at 곁까지 걸어가 벽·설비에 막히지 않고 집을 수 있음.</summary>
    bool Walkable(Vector3 at)
    {
        if (!Approach(at, WalkSlack, out var near)) return false;
        var low = new Vector3(near.x, at.y, near.z) + Vector3.up * 0.1f;
        var way = at + Vector3.up * 0.1f - low;
        int n = Physics.RaycastNonAlloc(low, way.normalized, Hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Loose(Hits[i].collider)) return false;
        return true;
    }

    /// <summary>플레이어가 at에서 수평으로 slack 안까지 걸어갈 수 있음(near = 그 자리).</summary>
    bool Approach(Vector3 at, float slack, out Vector3 near)
    {
        at.y = player.transform.position.y;
        bool found = NavMesh.SamplePosition(at, out var to, slack, NavMesh.AllAreas);
        near = to.position;
        return found && NavMesh.SamplePosition(player.transform.position, out var from, WalkSlack, NavMesh.AllAreas)
            && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>물건 가운데가 at(놓이는 점)에 오게 눕힌 자세. 가드가 칼날보다 아래로 나오면 가드와 칼끝이 함께 닿게 기울인다.</summary>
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

    /// <summary>pose에 놓은 물건 상자가 아무것과도 겹치지 않음(손에 든 것과, 받치고 있는 설비 on은 뺌).</summary>
    bool Free(Pose pose, Bounds bounds, RestTop on = null, float low = 0f)
    {
        var center = pose.position + pose.rotation * bounds.center;
        int n = Physics.OverlapBoxNonAlloc(center, bounds.extents, Overlaps, pose.rotation, ~0, QueryTriggerInteraction.Ignore);   // 벽 충돌 상자(CarryBlocker)는 조준 광선이 무시하는 레이어라 모든 레이어를 봄
        for (int i = 0; i < n; i++) if (!Held(Overlaps[i]) && Array.IndexOf(notSolid, Overlaps[i]) < 0 && !(on && on.Owns(Overlaps[i]) && !work.OnTray(Overlaps[i]))) return false;
        if (!on) return true;
        float sunk = Mathf.Max(0f, Depth(pose.rotation, bounds.extents) - low);   // 기울어진 상자의 빈 모서리가 면 아래로 내려간 만큼
        return !Physics.CheckBox(center + Vector3.up * (2f * Skin + sunk), bounds.extents - Vector3.one * 0.002f, pose.rotation, 1 << Body, QueryTriggerInteraction.Ignore);   // 받치는 면은 띄우고 기둥·덮개만 봄
    }

    /// <summary>돌아간 상자의 가운데에서 가장 낮은 모서리까지.</summary>
    static float Depth(Quaternion r, Vector3 e) => Mathf.Abs((r * Vector3.right).y) * e.x + Mathf.Abs((r * Vector3.up).y) * e.y + Mathf.Abs((r * Vector3.forward).y) * e.z;

    /// <summary>날아가는 물건 상자가 벽이나 설비와 겹침(옮길 수 있는 물건, 윗면보다 높이 지나가는 설비, 떠나온 윗면 from의 설비는 지나감).</summary>
    bool Obstructed(Vector3 center, Quaternion rotation, Vector3 extents, float low, RestTop from = null)
    {
        int n = Physics.OverlapBoxNonAlloc(center, Vector3.Max(extents - Vector3.one * Skin, Vector3.one * 0.005f), Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Loose(Overlaps[i]) && Array.IndexOf(notSolid, Overlaps[i]) < 0 && !(from && from.Owns(Overlaps[i])) && !Above(Overlaps[i], center, low, extents.magnitude)) return true;
        return false;
    }

    /// <summary>물건의 가장 낮은 점이 곁(reach 안)에 있는 설비 c의 받칠 수 있는 윗면보다 위를 지나는 중.</summary>
    bool Above(Collider c, Vector3 center, float low, float reach)
    {
        if (c.gameObject.layer == Body) return false;   // 화로 기둥·덮개처럼 윗면보다 높은 몸체
        foreach (var t in loose.Tops) if (center.y - low >= t.Height - Skin && t.Over(center, reach) && t.Owns(c)) return true;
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
