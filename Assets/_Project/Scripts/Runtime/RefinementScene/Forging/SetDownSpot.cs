using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>손에 든 물건을 보는 쪽으로 가볍게 놓았을 때 날아가는 길(TossFlight)을 물건마다 정한다. 손을 떠난 순간의 회전은 끝까지 그대로다.
/// 길이 받칠 수 있는 설비 윗면(RestTop)이나 바닥에 닿으면 닿은 그 자리에 둔다. 벽·설비·놓여 있는 물건에는 부피(ItemShape)로 부딪혀, 닿은 곳에서 막히거나 미끄러져 떨어진다. 빈자리를 찾아 옮기지 않는다.
/// 멈춘 곳이 걸어가서 집을 수 없는 자리면 던지지 않고 그 자리에서 곧게 떨어뜨린다. 작업 전에 치우기(Beside)와 조수(RestNear)만 빈 바닥을 찾는다. 입력이 들어왔을 때만 부른다.</summary>
public class SetDownSpot : MonoBehaviour
{
    public struct Landing
    {
        public Pose pose;
        /// <summary>물건 상자(물건 자세 기준 m).</summary>
        public Bounds bounds;
        public TossFlight flight;
        public ItemShape shape;
        /// <summary>위에서 본 크기(Footprint.At에 pose와 함께 줌).</summary>
        public Rect Size => Footprint.Shadow(bounds, pose.rotation);
        /// <summary>날기 시작하고 t초 뒤의 물건 자세.</summary>
        public Pose At(float t)
        {
            var center = flight.At(t);
            return new Pose(center.position - center.rotation * bounds.center, center.rotation);
        }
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

    const float WalkSlack = 0.5f;   // 착지 지점과 걸을 수 있는 바닥 사이(이 안에 서면 숙여서 닿음)
    const float Skin = 0.01f;       // 스치는 것은 겹침으로 보지 않음
    static readonly Collider[] Overlaps = new Collider[64];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    const int Body = 2;             // CarryBlocker(실제 몸체 모양 충돌)
    const float TopReach = 0.95f;   // 설비 위 물건과 설 수 있는 바닥 사이
    static readonly float[] Rings = { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.8f, 1f, 1.3f };
    static readonly float[] BesideRings = { 0.4f, 0.55f, 0.7f, 0.85f, 1f, 1.2f, 1.4f, 1.7f, 2f, 2.4f };

    const float Touch = 0.003f;     // 물건끼리 이만큼까지는 닿은 것으로 봄(m)
    const float Near = 3f;          // 이보다 먼 물건은 부딪힐 수 없음(m)
    const float TopThick = 0.1f;

    /// <summary>날아가는 물건이 부딪히는 것: 놓여 있는 물건, 상판, 방금 함께 놓은 물건.</summary>
    sealed class Solid
    {
        public Transform body;   // 부피를 아직 재지 않은 물건
        public ItemShape shape;
        public Bounds bounds;
        public Pose pose;
        public RestTop top;
    }

    readonly List<Solid> _solids = new List<Solid>();
    readonly List<Landing> _kept = new List<Landing>();        // 이번에 먼저 놓은 것
    readonly Dictionary<Transform, ItemShape> _shapes = new Dictionary<Transform, ItemShape>();   // 한 번 놓는 동안 같은 물건을 다시 재지 않게
    readonly List<Transform> _bodies = new List<Transform>();
    readonly List<Footprint> _taken = new List<Footprint>();   // 이번에 같이 던지는 물건들의 자리
    NavMeshPath _path;

    void Awake() => _path = new NavMeshPath();

    /// <summary>한 번에 놓을 물건들의 자리를 새로 찾기 시작한다.</summary>
    public void Begin()
    {
        _taken.Clear();
        _kept.Clear();
        _shapes.Clear();
        Refresh();
    }

    /// <summary>먼저 놓은 것이 자리 잡은 뒤, 남은 것을 지금 모습에서 다시 정한다.</summary>
    public void Refresh()
    {
        Physics.SyncTransforms();
        _solids.Clear();
        foreach (var k in _kept) _solids.Add(new Solid { shape = k.shape, bounds = k.bounds, pose = k.pose });
        var held = work.HeldItem;
        loose.Solids(_bodies);
        foreach (var body in _bodies)
            if (body != held && (body.position - player.transform.position).sqrMagnitude < Near * Near)
                _solids.Add(new Solid { body = body, bounds = ItemMesh.Measure(body, out _), pose = new Pose(body.position, body.rotation) });
        foreach (var t in loose.Tops)
            if (t.Catches) _solids.Add(new Solid { top = t, shape = ItemShape.Block(new Bounds(Vector3.down * (TopThick * 0.5f), new Vector3(t.Size.x, TopThick, t.Size.y))), pose = new Pose(t.transform.position, t.transform.rotation) });
    }

    /// <summary>Toss로 정한 길대로 놓기로 한다. Refresh 뒤에 정하는 물건은 이것이 놓인 자리에 부딪힌다.</summary>
    public void Keep(in Landing landing)
    {
        _kept.Add(landing);
        _taken.Add(Footprint.At(landing.Size, landing.pose));
    }

    /// <summary>a와 b를 함께 놓으면 날아가는 동안이나 멈춘 자리에서 부피가 겹침. held = b를 아직 손에 든 채 a만 놓을 때.</summary>
    public static bool Crosses(in Landing a, in Landing b, bool held)
    {
        float end = held ? a.flight.Seconds : Mathf.Max(a.flight.Seconds, b.flight.Seconds);
        bool apart = false;   // 손에서 이미 겹쳐 있던 것은 떨어진 뒤부터 봄
        for (float t = 0f; ; t += TossFlight.Step * 0.5f)
        {
            bool meet = a.shape.Overlaps(a.At(t), b.shape, b.At(held ? 0f : t), Touch);
            if (meet && (apart || t >= end)) return true;
            apart |= !meet;
            if (t >= end) return false;
        }
    }

    /// <summary>body 자리에는 놓지 않는다(작업자가 설 자리 등). Begin 뒤에 부른다.</summary>
    public void Reserve(in Footprint body) => _taken.Add(body);

    /// <summary>든 물건 item을 보는 쪽(좌우로 fan도 비켜)으로 놓은 길과 멈출 자세. 다시 집을 수 있는 곳에 멈추지 못하면 곧게 떨어뜨리고, 그것도 안 되면 false. 실제로 놓으면 Keep을 부를 것.</summary>
    public bool Toss(Transform item, float fan, out Landing landing)
    {
        var bounds = ItemMesh.Measure(item, out var ore);
        var feet = player.transform.position;
        var rotation = item.rotation;
        var center = item.position + rotation * bounds.center;
        float low = ItemMesh.Low(item, ore, center);
        landing = new Landing { bounds = bounds, shape = Shape(item, bounds) };
        var shape = landing.shape;
        bool Blocked(Vector3 at, out Vector3 off, out bool holds) => Meets(shape, new Pose(at - rotation * bounds.center, rotation), low, out off, out holds);
        float Top(Vector3 from, Vector3 to)
        {
            foreach (var t in loose.Tops)
            {
                float y = t.Height + low;
                if (!t.Catches || to.y > y || from.y < y - 1e-3f) continue;
                var at = TossFlight.Crossing(from, to, y);
                var pose = new Pose(at - rotation * bounds.center, rotation);
                if (t.Over(at) && t.Stable(Footprint.Shadow(bounds, rotation), pose) && !Blocked(at, out _, out _)) return y;
            }
            return float.NaN;
        }
        var ahead = Quaternion.Euler(0f, fan, 0f) * view.forward * speed;
        for (int k = 0; k < 2; k++)
        {
            var flight = TossFlight.Throw(center, rotation, k == 0 ? ahead : Vector3.zero, gravity, feet.y + low, feet, Blocked, Top);
            if (flight == null || !Reachable(flight.End + Vector3.down * low)) continue;
            landing.flight = flight;
            landing.pose = new Pose(flight.End - rotation * bounds.center, rotation);
            return true;
        }
        return false;
    }

    ItemShape Shape(Transform item, Bounds bounds) => _shapes.TryGetValue(item, out var known) ? known : _shapes[item] = ItemMesh.Shape(item, bounds);

    /// <summary>멈춘 자리(가장 낮은 점의 높이)까지 걸어가 집을 수 있음.</summary>
    bool Reachable(Vector3 at) => at.y > player.transform.position.y + 0.05f ? Approach(at, TopReach, out _) : Walkable(at);

    /// <summary>pose의 물건이 무엇인가에 닿음. off = 거기서 벗어나는 수평 방향(모르면 0), holds = 벗어날 길이 없으면 그 위에 얹혀 있어도 됨.</summary>
    bool Meets(ItemShape shape, Pose pose, float low, out Vector3 off, out bool holds)
    {
        off = Vector3.zero;
        holds = true;
        var center = pose.position + pose.rotation * shape.Bounds.center;
        var lift = Vector3.up * Mathf.Max(0f, shape.Depth(pose.rotation) - low);   // 기울어진 토막 상자의 빈 모서리가 가장 낮은 꼭짓점보다 내려간 만큼
        float reach = shape.Bounds.extents.magnitude;
        foreach (var s in _solids)
        {
            if (s.top)
            {
                if (center.y - reach > s.top.Height || !shape.Overlaps(new Pose(pose.position + lift, pose.rotation), s.shape, s.pose, Touch)) continue;
                off = s.top.Off(Footprint.At(Footprint.Shadow(shape.Bounds, pose.rotation), pose));
                return true;
            }
            var middle = s.pose.position + s.pose.rotation * s.bounds.center;
            float near = reach + s.bounds.extents.magnitude;
            if ((middle - center).sqrMagnitude > near * near) continue;
            s.shape ??= Shape(s.body, s.bounds);
            if (!shape.Overlaps(pose, s.shape, s.pose, Touch)) continue;
            off = Aside(center - middle, s.pose.rotation * s.shape.Long);
            return true;
        }
        var hit = Struck(shape, center, pose, lift, low, reach);
        if (!hit) return false;
        holds = Stands(hit);
        if (holds) off = Aside(center - hit.bounds.center, Vector3.zero);
        return true;
    }

    /// <summary>긴 물건 위에서는 그 옆으로 굴러 내려가는 방향, 짧은 것에서는 가운데에서 멀어지는 방향(수평).</summary>
    static Vector3 Aside(Vector3 from, Vector3 along)
    {
        from.y = 0f;
        var side = new Vector3(along.z, 0f, -along.x);
        if (side.sqrMagnitude > 0.25f) from = side * (Vector3.Dot(from, side) < 0f ? -1f : 1f);
        return from.sqrMagnitude > 1e-6f ? from.normalized : Vector3.zero;
    }

    /// <summary>물건의 부피가 겹친 벽·설비(없으면 null). 놓인 물건은 Meets가 따로 본다.</summary>
    Collider Struck(ItemShape shape, Vector3 center, Pose pose, Vector3 lift, float low, float reach)
    {
        if (!First(center + lift, shape.Bounds.extents, pose.rotation, center, low, reach)) return null;   // 전체 상자부터 봐서 대부분 여기서 끝남
        foreach (var b in shape.Boxes)
        {
            var c = First(pose.position + pose.rotation * b.Center + lift, b.Half, pose.rotation, center, low, reach);
            if (c) return c;
        }
        return null;
    }

    Collider First(Vector3 at, Vector3 half, Quaternion rotation, Vector3 center, float low, float reach)
    {
        int n = Physics.OverlapBoxNonAlloc(at, Vector3.Max(half - Vector3.one * Touch, Vector3.one * 0.002f), Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = Overlaps[i];
            if (!Loose(c) && Array.IndexOf(notSolid, c) < 0 && (Stands(c) || !Above(c, center, low, reach))) return c;
        }
        return null;
    }

    /// <summary>설비 윗면 위로 솟은 것(트레이의 파츠, 거치대 받침, 연마대 손잡이)이라 윗면 위에서도 막힘. 설비 전체를 덮는 판정 상자는 윗면보다 높아도 아님.</summary>
    bool Stands(Collider c)
    {
        if (work.OnTray(c)) return true;
        foreach (var t in loose.Tops) if (t.Owns(c) && c.bounds.min.y > t.Height - 0.15f) return true;
        return false;
    }

    /// <summary>놓이는 점 위에 회전 그대로 세운 자세. low = 가운데에서 가장 낮은 점까지.</summary>
    static Func<Vector3, int, Pose> Kept(Quaternion rotation, Bounds bounds, float low) => (spot, _) => new Pose(spot + Vector3.up * low - rotation * bounds.center, rotation);

    /// <summary>윗면 from에 놓인 item을 raise만큼 집어 올린 뒤 가장 가까운 빈 바닥으로 떨구는 길과 자리. 없으면 false.</summary>
    public bool Beside(Transform item, RestTop from, float raise, out Landing landing)
    {
        var bounds = ItemMesh.Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var center = item.position + item.rotation * bounds.center + Vector3.up * raise;
        var rotation = item.rotation;
        float low = ItemMesh.Low(item, ore, item.position + rotation * bounds.center);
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
        var bounds = ItemMesh.Measure(item, out var ore);
        size = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
        height = bounds.size.y;
        return Lay(ore, bounds, at, yaw);
    }

    /// <summary>at 둘레에서 item을 눕혀 둘 빈 자리(조수가 도로 내려놓을 때).</summary>
    public bool RestNear(Transform item, Vector3 at, out Pose pose)
    {
        Physics.SyncTransforms();   // _taken은 그대로: 지금 날아가는 물건의 착지 자리를 피함
        var bounds = ItemMesh.Measure(item, out var ore);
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

    /// <summary>pose에 놓은 물건 상자가 아무것과도 겹치지 않음(손에 든 것은 뺌).</summary>
    bool Free(Pose pose, Bounds bounds)
    {
        int n = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * bounds.center, bounds.extents, Overlaps, pose.rotation, ~0, QueryTriggerInteraction.Ignore);   // 벽 충돌 상자(CarryBlocker)는 조준 광선이 무시하는 레이어라 모든 레이어를 봄
        for (int i = 0; i < n; i++) if (!Held(Overlaps[i]) && Array.IndexOf(notSolid, Overlaps[i]) < 0) return false;
        return true;
    }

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

}
