using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>손에 든 물건을 보는 쪽으로 가볍게 던졌을 때 날아가는 길(TossFlight)과 누울 자리를 물건마다 정한다. 닿은 자리가 다른 물건과 겹치거나 걸어가서 집을 수 없으면 가장 가까운 빈 자리로 휜다.
/// 받칠 수 있는 설비 윗면(RestTop)을 보고 놓으면 보는 자리에 바로 두고, 그렇지 않아도 길이 윗면에 닿으면 그 위에 두고, 거기 자리가 없거나 가장자리라 받쳐지지 않으면 곁의 바닥으로 떨어뜨린다.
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
    [Tooltip("던져 놓은 물건과 물건을 받칠 수 있는 윗면")]
    [SerializeField] LooseItems loose;
    [Tooltip("조준 판정용이라 물건이 지나가도 되는 상자(화로 앞 빈 공간을 덮는 상자. 화로 본체는 CarryBlocker가 막음)")]
    [SerializeField] Collider[] notSolid;
    [Tooltip("1인칭 카메라(던지는 방향)")]
    [SerializeField] Transform view;
    [Tooltip("보는 방향으로 던지는 속도(m/s). 클수록 멀리")]
    [SerializeField, Min(0f)] float speed = 2.6f;
    [Tooltip("던진 물건에 걸리는 중력(m/s²). 클수록 빨리 떨어짐")]
    [SerializeField, Min(1f)] float gravity = 16f;
    [Tooltip("닿은 자리를 못 쓰고 둘레에도 빈 자리가 없을 때 대신 찾는 자리(발 앞 m)")]
    [SerializeField, Min(0f)] float nearest = 0.5f;
    [Tooltip("보고 있는 설비 윗면에 바로 놓을 수 있는 거리(m, 눈에서 윗면까지)")]
    [SerializeField, Min(0f)] float aimReach = 2f;

    const float WalkSlack = 0.5f;   // 착지 지점과 걸을 수 있는 바닥 사이(이 안에 서면 숙여서 닿음)
    const float Skin = 0.01f;       // 스치는 것은 겹침으로 보지 않음
    static readonly Collider[] Overlaps = new Collider[64];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    const int Body = 2;             // CarryBlocker(실제 몸체 모양 충돌)
    const float TopReach = 0.95f;   // 설비 위 물건과 설 수 있는 바닥 사이
    const float TopEdge = 0.25f;    // 상판보다 높이 지나가는 물건은 이만큼 밖에서부터 그 설비와 겹침으로 보지 않음
    static readonly float[] Rings = { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.8f, 1f, 1.3f };
    const float AimEdge = 0.35f;    // 윗면 범위를 이만큼 벗어나 봐도 그 설비를 보고 있으면 그 위에 둠
    const float Lift = 0.1f;        // 던진 물건이 떠오르는 높이
    static readonly float[] TopRings = { 0f, 0.08f, 0.16f, 0.25f, 0.35f, 0.5f, 0.65f, 0.8f, 1f, 1.2f };
    static readonly float[] BesideRings = { 0.4f, 0.55f, 0.7f, 0.85f, 1f, 1.2f, 1.4f, 1.7f, 2f, 2.4f };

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

    /// <summary>든 물건 item을 보는 쪽(좌우로 fan도 비켜)으로 던진 길과 누울 자리. 안전한 자리가 없으면 false.</summary>
    public bool Toss(Transform item, float fan, out Landing landing)
    {
        var bounds = Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var feet = player.transform.position;
        float heading = Heading(item);
        var aimed = AimedTop(Quaternion.Euler(0f, fan, 0f) * view.forward, out var at0);
        if (aimed && Settle(ore, bounds, heading, at0, Onto(item, bounds, aimed, out var onto), out landing.pose, TopRings, aimed)) { landing.flight = onto(); return true; }
        var lying = Lay(ore, bounds, feet, heading);
        float half = (lying.position + lying.rotation * bounds.center).y - feet.y;   // 놓인 면에서 가운데까지
        Func<Vector3, Quaternion, bool> blocked = (center, rotation) => Obstructed(center, rotation, bounds.extents);
        RestTop hit = null;
        Func<Vector3, Vector3, float> onTop = (from, to) =>
        {
            foreach (var t in loose.Tops)
            {
                if (!t.Catches) continue;
                float y = t.Height + half;
                if (to.y > y || from.y < y - 1e-3f || !t.Over(to)) continue;
                hit = t;
                return y;
            }
            return float.NaN;
        };
        TossFlight Throw(Func<Vector3, Vector3, float> top) => TossFlight.Throw(item.position + item.rotation * bounds.center, item.rotation, lying.rotation,
            Quaternion.Euler(0f, fan, 0f) * view.forward * speed, gravity, feet.y + half, feet, blocked, top);

        var flight = Throw(onTop);
        TossFlight result = null;
        var end = Vector3.zero;
        Func<Vector3, Pose, bool> reachable = (at, pose) =>
        {
            result = flight.Bent(new Vector3(at.x - end.x, 0f, at.z - end.z), pose.rotation);
            return result.ClearerThan(flight, blocked);
        };
        if (flight != null && hit)
        {
            end = flight.End;
            if (Settle(ore, bounds, heading, end, reachable, out landing.pose, TopRings, hit)) { landing.flight = result; return true; }
            flight = Throw(null);   // 위에 둘 자리가 없음: 미끄러져 곁의 바닥으로
        }
        if (flight == null) return false;
        end = new Vector3(flight.End.x, feet.y, flight.End.z);
        if (!Settle(ore, bounds, heading, end, reachable, out landing.pose, Rings)
            && !Settle(ore, bounds, heading, feet + Quaternion.Euler(0f, view.eulerAngles.y, 0f) * Vector3.forward * nearest, reachable, out landing.pose, Rings)) return false;
        landing.flight = result;
        return true;
    }

    /// <summary>dir 쪽으로 보고 있는 받칠 수 있는 윗면과 그 위의 점(없거나 다른 것에 가렸으면 null). 물건이 얹힌 곳을 봐도 그 윗면으로 친다.</summary>
    RestTop AimedTop(Vector3 dir, out Vector3 at)
    {
        at = default;
        if (dir.y > -0.01f) return null;
        var eye = view.position;
        int n = Physics.RaycastNonAlloc(eye, dir, Hits, aimReach, ~0, QueryTriggerInteraction.Ignore);
        RestTop best = null;
        float near = aimReach;
        for (int pass = 0; pass < 2 && !best; pass++)   // 바로 보는 윗면부터(나란한 윗면이 있어도), 없으면 가장자리를 벗어나 본 것
            foreach (var t in loose.Tops)
            {
                if (!t.Catches) continue;
                float d = (t.Height - eye.y) / dir.y;
                if (d <= 0f || d >= near) continue;
                var p = eye + dir * d;
                if (pass == 0 ? !t.Over(p) : !(t.Over(p, AimEdge) && Struck(t, n))) continue;
                if (Hidden(t, d, n)) continue;
                best = t;
                near = d;
                at = p;
            }
        return best;
    }

    /// <summary>보는 선(Hits의 앞 n개)이 윗면 t의 설비에 닿음.</summary>
    static bool Struck(RestTop t, int n)
    {
        for (int i = 0; i < n; i++) if (t.Owns(Hits[i].collider)) return true;
        return false;
    }

    /// <summary>윗면 t까지(거리 d) 벽·기둥이나 다른 설비가 가림. 옮길 수 있는 물건과 t 위에 놓인 것은 가리지 않음.</summary>
    bool Hidden(RestTop t, float d, int n)
    {
        for (int i = 0; i < n; i++)
        {
            var c = Hits[i].collider;
            if (Hits[i].distance >= d - Skin || Loose(c) || Held(c) || Array.IndexOf(notSolid, c) >= 0) continue;
            if (c.gameObject.layer == Body || !(t.Owns(c) || t.Holds(Hits[i].point))) return true;
        }
        return false;
    }

    /// <summary>손에 든 item을 윗면 top의 자리로 넘겨 놓는 길의 검사. 통과하면 flight()가 그 길.</summary>
    Func<Vector3, Pose, bool> Onto(Transform item, Bounds bounds, RestTop top, out Func<TossFlight> flight)
    {
        TossFlight path = null;
        flight = () => path;
        var from = item.position + item.rotation * bounds.center;
        return (_, pose) =>
        {
            var to = pose.position + pose.rotation * bounds.center;
            path = TossFlight.Arc(from, item.rotation, to, pose.rotation, Mathf.Max(0f, to.y - from.y) + Lift, gravity);
            bool left = false;   // 손에 든 채 이미 겹쳐 있던 것에서 빠져나온 뒤부터 봄
            return !path.Hits((center, rotation) =>
            {
                bool hit = Obstructed(center, rotation, bounds.extents, top) || Physics.CheckBox(center, Vector3.Max(bounds.extents - Vector3.one * Skin, Vector3.one * 0.005f), rotation, 1 << Body, QueryTriggerInteraction.Ignore);
                left |= !hit;
                return hit && left;
            });
        };
    }

    /// <summary>윗면 from에 놓인 item을 raise만큼 집어 올린 뒤 가장 가까운 빈 바닥으로 떨구는 길과 자리. 없으면 false.</summary>
    public bool Beside(Transform item, RestTop from, float raise, out Landing landing)
    {
        var bounds = Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var center = item.position + item.rotation * bounds.center + Vector3.up * raise;
        TossFlight flight = null;
        Func<Vector3, Quaternion, bool> blocked = (at, rotation) => Obstructed(at, rotation, bounds.extents, from);
        if (!Settle(ore, bounds, Heading(item), new Vector3(center.x, player.transform.position.y, center.z), (_, pose) =>
        {
            flight = TossFlight.Arc(center, item.rotation, pose.position + pose.rotation * bounds.center, pose.rotation, Lift, gravity);
            return !flight.Hits(blocked);
        }, out landing.pose, BesideRings)) return false;
        landing.flight = flight;
        return true;
    }

    /// <summary>item의 가운데가 at 위에 오게 yaw 방향으로 눕힌 자세와 그때 차지하는 크기·높이.</summary>
    public static Pose Lie(Transform item, Vector3 at, float yaw, out Rect size, out float height)
    {
        var bounds = Measure(item, out var ore);
        size = new Landing { bounds = bounds }.Size;
        height = bounds.size.y;
        return Lay(ore, bounds, at, yaw);
    }

    /// <summary>item이 누웠을 때 차지하는 크기(물건 로컬 x, z).</summary>
    public static Rect SizeOf(Transform item) => new Landing { bounds = Measure(item, out _) }.Size;

    /// <summary>at 둘레에서 item을 눕혀 둘 빈 자리(조수가 도로 내려놓을 때).</summary>
    public bool RestNear(Transform item, Vector3 at, out Pose pose)
    {
        Physics.SyncTransforms();   // _taken은 그대로: 지금 날아가는 물건의 착지 자리를 피함
        var bounds = Measure(item, out var ore);
        return Settle(ore, bounds, Heading(item), at, (_, __) => true, out pose, Rings);
    }

    /// <summary>at에서 rings 거리 순서로, 걸어가 집을 수 있고 비어 있으며 accept(놓이는 점, 자세)를 통과하는 자리. on = 바닥 대신 이 윗면에서 찾음.</summary>
    bool Settle(OreView ore, Bounds bounds, float heading, Vector3 at, Func<Vector3, Pose, bool> accept, out Pose pose, float[] rings, RestTop on = null)
    {
        var size = new Landing { bounds = bounds }.Size;
        float turn = on ? on.transform.eulerAngles.y : 0f;   // 돌아가 있는 좁은 윗면에서도 길이 방향으로 찾게
        float along = turn + Mathf.Round(Mathf.DeltaAngle(turn, heading) / 90f) * 90f;
        foreach (float ring in rings)
            for (int d = 0; d < (ring == 0f ? 1 : 8); d++)
            {
                var spot = at + Quaternion.Euler(0f, turn + d * 45f, 0f) * Vector3.forward * ring;
                if (on) spot.y = on.Height;
                if (on ? !on.Over(spot) || !Approach(spot, TopReach, out _) : !Walkable(spot)) continue;
                for (int k = 0; k < (on ? 5 : 4); k++)   // 좁으면 돌려서(윗면에서는 변에 나란히)
                {
                    pose = Lay(ore, bounds, spot, !on || k == 0 ? heading + k * 45f : along + (k - 1) * 90f);
                    var body = Footprint.At(size, pose);
                    if (Taken(body) || (on && !on.Stable(size, pose)) || !Free(pose, bounds, on) || !accept(spot, pose)) continue;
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

    /// <summary>pose에 놓은 물건 상자가 아무것과도 겹치지 않음(손에 든 것과, 받치고 있는 설비 on은 뺌).</summary>
    bool Free(Pose pose, Bounds bounds, RestTop on)
    {
        int n = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * bounds.center, bounds.extents, Overlaps, pose.rotation, ~0, QueryTriggerInteraction.Ignore);   // 벽 충돌 상자(CarryBlocker)는 조준 광선이 무시하는 레이어라 모든 레이어를 봄
        for (int i = 0; i < n; i++) if (!Held(Overlaps[i]) && Array.IndexOf(notSolid, Overlaps[i]) < 0 && !(on && on.Owns(Overlaps[i]) && !work.OnTray(Overlaps[i]))) return false;
        return !on || !Physics.CheckBox(pose.position + pose.rotation * bounds.center + Vector3.up * (2f * Skin), bounds.extents - Vector3.one * 0.002f, pose.rotation, 1 << Body, QueryTriggerInteraction.Ignore);   // 받치는 면은 띄우고 기둥·덮개만 봄
    }

    /// <summary>날아가는 물건 상자가 벽이나 설비와 겹침(옮길 수 있는 물건, 윗면보다 높이 지나가는 설비, 떠나온 윗면 from의 설비는 지나감).</summary>
    bool Obstructed(Vector3 center, Quaternion rotation, Vector3 extents, RestTop from = null)
    {
        int n = Physics.OverlapBoxNonAlloc(center, Vector3.Max(extents - Vector3.one * Skin, Vector3.one * 0.005f), Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Loose(Overlaps[i]) && Array.IndexOf(notSolid, Overlaps[i]) < 0 && !(from && from.Owns(Overlaps[i])) && !Above(Overlaps[i], center)) return true;
        return false;
    }

    /// <summary>center가 설비 c의 받칠 수 있는 윗면보다 위를 지나는 중.</summary>
    bool Above(Collider c, Vector3 center)
    {
        if (c.gameObject.layer == Body) return false;   // 화로 기둥·덮개처럼 윗면보다 높은 몸체
        foreach (var t in loose.Tops) if (center.y > t.Height && t.Over(center, TopEdge) && t.Owns(c)) return true;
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
