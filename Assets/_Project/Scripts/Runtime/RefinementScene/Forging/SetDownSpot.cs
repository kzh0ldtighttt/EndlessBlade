using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>손에 든 물건이 떨어질 앞쪽 바닥 자리를 물건마다 하나씩 찾는다. 들고 있던 손 바로 아래에서 카메라의 수평 전방으로 조금 나간 자리(코앞)부터 보고, 막혔으면 옆이나 더 가까운 자리로 당긴다.
/// 벽·설비·놓인 물건·같이 놓는 물건과 겹치지 않고, 날아가는 길이 막히지 않으며, 걸어가서 다시 집을 수 있는 자리만 준다. 입력이 들어왔을 때만 부른다.</summary>
public class SetDownSpot : MonoBehaviour
{
    public struct Landing
    {
        public Pose pose;
        /// <summary>물건 상자(물건 자세 기준 m).</summary>
        public Bounds bounds;
        /// <summary>바닥에서 차지하는 크기(물건 로컬 x, z).</summary>
        public Rect Size => Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
    }

    [SerializeField] OreSet ores;
    [SerializeField] WorkMode work;
    [SerializeField] PlayerRig player;
    [Tooltip("1인칭 카메라(수평 전방)")]
    [SerializeField] Transform view;
    [Tooltip("손 바로 아래 지점으로 보는 전방 거리 범위(m, 발 기준). 든 물건의 자리를 이 안으로 자름")]
    [SerializeField] Vector2 handRange = new Vector2(0.3f, 0.7f);
    [Tooltip("손 바로 아래에서 앞으로 밀리는 거리(m)")]
    [SerializeField, Min(0f)] float push = 0.77f;
    [Tooltip("막혔을 때 당겨 오는 가장 가까운 거리(m, 발 기준)")]
    [SerializeField, Min(0f)] float nearest = 0.4f;
    [Tooltip("자리를 옮겨 가며 찾는 간격(m)")]
    [SerializeField, Min(0.05f)] float step = 0.25f;

    const int FlightChecks = 8;
    const float WalkSlack = 0.5f;   // 착지 지점과 걸을 수 있는 바닥 사이(이 안에 서면 숙여서 닿음)
    static readonly Collider[] Overlaps = new Collider[32];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly float[] Sides = { 0f, 0.3f, -0.3f, 0.6f, -0.6f };   // 옆으로 비키는 거리(m)

    readonly List<Footprint> _taken = new List<Footprint>();   // 이번에 같이 놓는 물건들의 자리

    /// <summary>한 번에 놓을 물건들의 자리를 새로 찾기 시작한다.</summary>
    public void Begin()
    {
        _taken.Clear();
        Physics.SyncTransforms();
    }

    /// <summary>든 물건 item이 떨어져 누울 자리. 안전한 자리가 없으면 false.</summary>
    public bool Find(Transform item, out Landing landing)
    {
        var bounds = Measure(item, out var ore);
        landing = new Landing { bounds = bounds };
        var feet = player.transform.position;
        var facing = Quaternion.Euler(0f, view.eulerAngles.y, 0f);
        float heading = (Quaternion.FromToRotation(item.up, Vector3.up) * item.rotation).eulerAngles.y;   // 들고 있던 방향에서 눕히기만
        var held = Quaternion.Inverse(facing) * (item.position + item.rotation * bounds.center - feet);
        float across = Mathf.Clamp(held.x, -0.4f, 0.4f);   // 왼손 것은 왼쪽, 오른손 것은 오른쪽에
        for (float far = Mathf.Clamp(held.z, handRange.x, handRange.y) + push; ; far = Mathf.Max(nearest, far - step))
        {
            foreach (float side in Sides)
            {
                var at = feet + facing * new Vector3(across + side, 0f, far);
                if (!Walkable(feet, at)) continue;
                for (int k = 0; k < 4; k++)   // 좁으면 돌려서
                {
                    var pose = Lay(ore, bounds, at, heading + k * 45f);
                    var body = Footprint.At(landing.Size, pose);
                    if (Taken(body) || !Free(pose, bounds) || Blocked(item, pose, bounds.center)) continue;
                    landing.pose = pose;
                    _taken.Add(body);
                    return true;
                }
            }
            if (far <= nearest) return false;
        }
    }

    /// <summary>발에서 at 둘레까지 벽·설비에 막히지 않고 걸어가 집을 수 있음.</summary>
    static bool Walkable(Vector3 feet, Vector3 at) =>
        NavMesh.SamplePosition(at, out var near, WalkSlack, NavMesh.AllAreas) && !NavMesh.Raycast(feet, near.position, out _, NavMesh.AllAreas);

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

    /// <summary>손에서 pose까지 떨어지는 길(PoseTween.Fall과 같은 곡선)을 벽이나 설비가 막음.</summary>
    bool Blocked(Transform item, Pose pose, Vector3 center)
    {
        Vector3 from = item.position + item.rotation * center, to = pose.position + pose.rotation * center, last = from;
        for (int k = 1; k <= FlightChecks; k++)
        {
            var next = PoseTween.FallPoint(from, to, (float)k / FlightChecks);
            var way = next - last;
            int n = Physics.RaycastNonAlloc(last, way.normalized, Hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Loose(Hits[i].collider)) return true;
            last = next;
        }
        return false;
    }

    /// <summary>설비가 아니라 옮길 수 있는 것(광석·집게·망치·장작).</summary>
    bool Loose(Collider c)
    {
        if (c == work.TongsTouch || c == work.HammerTouch || work.FindLog(c)) return true;
        for (int i = 0; i < ores.Count; i++) if (c.transform.IsChildOf(ores[i].transform)) return true;
        return false;
    }

    /// <summary>지금 들고 있는 재료·도구(든 장작에는 콜라이더가 없음).</summary>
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
