using System;
using UnityEngine;

/// <summary>든 재료를 보관 자리 없이 내려놓을 곳을 찾는다: 조준한 진열대·작업대 상판, 그 밖에는 조준한 쪽 가까운 바닥.
/// 벽·설비·놓인 물건과 겹치지 않고, 손이 닿아 다시 집을 수 있는 자리만 준다. 입력이 들어왔을 때만 부른다.</summary>
public class SetDownSpot : MonoBehaviour
{
    [Serializable]
    public struct Top
    {
        public WorkStation station;
        [Tooltip("상판 높이와 긴 재료의 방향을 정하는 점(칼날 자리·받침)")]
        public Transform spot;
        [Tooltip("켜면 이 점에만 하나 놓음(조립대·염색대 받침). 끄면 상판 어디든")]
        public bool cradle;
    }

    [SerializeField] OreSet ores;
    [SerializeField] ArmReach reach;
    [SerializeField] WorkMode work;
    [SerializeField] ForgingMotions motions;
    [SerializeField] PlayerRig player;
    [SerializeField] Top[] tops;
    [Tooltip("조준해서 놓을 수 있는 거리(m, 조준 광선 길이와 같게)")]
    [SerializeField, Min(0.1f)] float aimDistance = 2f;
    [Tooltip("바닥에 놓을 때 발에서 재료 가운데까지 최소·최대 거리(m)")]
    [SerializeField] Vector2 floorRange = new Vector2(0.4f, 0.7f);
    [Tooltip("다른 광석의 처음 자리에서 비워 둘 거리(m)")]
    [SerializeField, Min(0f)] float homeRadius = 0.13f;

    static readonly Collider[] Overlaps = new Collider[32];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly float[] FloorTurns = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 120f, -120f, 180f };

    Bounds _bounds;   // 지금 재료의 보이는 전체(가드·손잡이 포함, 재료 로컬)

    /// <summary>ray로 조준한 곳에 지금 재료를 놓을 자세. station = 올려놓을 작업대(바닥이면 null), size = 바닥에서 차지하는 크기(재료 로컬 x, z). 없으면 false.</summary>
    public bool Find(Ray ray, out WorkStation station, out Pose pose, out Rect size)
    {
        var ore = ores.Current;
        Physics.SyncTransforms();
        _bounds = Measure(ore);
        size = Rect.MinMaxRect(_bounds.min.x, _bounds.min.z, _bounds.max.x, _bounds.max.z);
        station = null;
        if (Aimed(ray, out var top) && OnTop(ore, top, ray, out pose)) { station = top.station; return true; }
        return OnFloor(ore, ray, out pose);
    }

    /// <summary>조준 광선이 가장 먼저 닿은 설비의 상판(놓인 재료·도구는 그 아래 설비로 봄).</summary>
    bool Aimed(Ray ray, out Top top)
    {
        top = default;
        Collider first = null;
        float nearest = float.MaxValue;
        int n = Physics.RaycastNonAlloc(ray, Hits, aimDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (Hits[i].distance < nearest && !Loose(Hits[i].collider)) { nearest = Hits[i].distance; first = Hits[i].collider; }
        if (!first) return false;
        foreach (var t in tops) if (first.transform.IsChildOf(t.station.Touch.transform.parent)) { top = t; return true; }
        return false;
    }

    bool OnTop(OreView ore, Top top, Ray ray, out Pose pose)
    {
        if (top.cradle)
        {
            pose = motions.TipRight(top.spot);
            return !ores.AnyOn(top.station) && reach.ToPoint(top.spot.position);   // 작업대에 들어갈 때와 같은 거리
        }
        pose = default;
        var box = (BoxCollider)top.station.Touch;
        float y = top.spot.position.y;
        // 상판 높이와 만나는 점. 옆면을 조준했으면 상판 가장자리로 당겨짐
        var aim = ray.direction.y < -0.01f ? ray.GetPoint((y - ray.origin.y) / ray.direction.y) : box.ClosestPoint(ray.GetPoint(aimDistance));
        for (int ring = 0; ring <= 5; ring++)
            for (int k = 0; k < (ring == 0 ? 1 : 8); k++)
                for (int turn = 0; turn < 2; turn++)
                {
                    var yaw = Yaw(ore, top.spot.eulerAngles.y + turn * 90f);
                    var at = Inside(box, aim + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (ring * 0.12f), yaw);
                    pose = Lay(ore, new Vector3(at.x, y, at.z), yaw);
                    if (Homes(pose) && Free(pose, box) && reach.ToRest(pose)) return true;
                }
        return ores.FreeSlot(top.station, out pose) && reach.ToRest(motions.Rested(pose));   // 조준한 둘레가 좁으면 비어 있는 보관 자리에
    }

    bool OnFloor(OreView ore, Ray ray, out Pose pose)
    {
        var feet = player.transform.position;
        var flat = Vector3.ProjectOnPlane(ray.direction, Vector3.up);
        if (flat.sqrMagnitude < 1e-4f) flat = player.transform.forward;
        float far = ray.direction.y < -0.01f ? flat.magnitude * (feet.y - ray.origin.y) / ray.direction.y : floorRange.y;
        far = Mathf.Clamp(far, floorRange.x, floorRange.y);
        foreach (float turn in FloorTurns)
            for (int step = 0; step < 3; step++)
            {
                var way = Quaternion.Euler(0f, turn, 0f) * flat.normalized;
                var at = feet + way * Mathf.Lerp(far, floorRange.x, step * 0.5f);
                if (Walled(feet, at)) continue;
                float side = Quaternion.LookRotation(way).eulerAngles.y + 90f;   // 긴 재료는 몸 앞에 가로로, 좁으면 비스듬히·세로로
                for (int k = 0; k < 4; k++)
                {
                    pose = Lay(ore, at, Yaw(ore, side + k * 45f));
                    if (Free(pose, null) && reach.ToFloor(pose)) return true;
                }
            }
        pose = default;
        return false;
    }

    /// <summary>긴 재료만 돌려 놓고, 덩어리는 손안에서 돌지 않게 지금 향한 쪽 그대로(ForgingMotions.Rested와 같음).</summary>
    float Yaw(OreView ore, float yaw) => ore.IsLong ? yaw : motions.Rested(default).rotation.eulerAngles.y;

    /// <summary>재료 가운데가 at(면 위 점)에 오게 눕힌 자세. 가드가 칼날보다 아래로 나오면 가드와 칼끝이 함께 닿게 기울인다.</summary>
    Pose Lay(OreView ore, Vector3 at, float yaw)
    {
        var shape = ore.ShapeBounds;
        float drop = ore.IsLong ? Mathf.Max(0f, shape.min.y - _bounds.min.y) : 0f;
        var rotation = Quaternion.Euler(Mathf.Atan2(drop, shape.size.z) * Mathf.Rad2Deg, yaw, 0f);
        var center = rotation * _bounds.center;
        float low = (rotation * new Vector3(0f, _bounds.min.y, drop > 0f ? shape.min.z : 0f)).y;
        return new Pose(new Vector3(at.x - center.x, at.y - low, at.z - center.z), rotation);
    }

    /// <summary>at을 상판 안쪽으로 당겨 재료가 밖으로 나가지 않게(상판보다 길면 가운데).</summary>
    Vector3 Inside(BoxCollider box, Vector3 at, float yaw)
    {
        var t = box.transform;
        var turn = Quaternion.Inverse(Quaternion.Euler(0f, t.eulerAngles.y, 0f)) * Quaternion.Euler(0f, yaw, 0f);
        Vector3 x = turn * Vector3.right * _bounds.extents.x, z = turn * Vector3.forward * _bounds.extents.z;
        var half = Vector3.Scale(box.size, t.lossyScale) * 0.5f;
        var middle = t.TransformPoint(box.center);
        var flat = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
        var local = Quaternion.Inverse(flat) * (at - middle);
        float roomX = Mathf.Max(0f, Mathf.Abs(half.x) - Mathf.Abs(x.x) - Mathf.Abs(z.x)), roomZ = Mathf.Max(0f, Mathf.Abs(half.z) - Mathf.Abs(x.z) - Mathf.Abs(z.z));
        return middle + flat * new Vector3(Mathf.Clamp(local.x, -roomX, roomX), 0f, Mathf.Clamp(local.z, -roomZ, roomZ));
    }

    /// <summary>다른 광석이 새로 들어올 처음 자리를 가리지 않음.</summary>
    bool Homes(Pose pose)
    {
        var body = Footprint.At(Rect.MinMaxRect(_bounds.min.x, _bounds.min.z, _bounds.max.x, _bounds.max.z), pose);
        for (int i = 0; i < ores.Count; i++)
            if (ores[i] != ores.Current && !ores.IsLoan(i) && body.Near(BodyBlock.Flat(ores[i].Home.position), homeRadius)) return false;
        return true;
    }

    /// <summary>pose에 놓은 재료 상자가 table(받치는 상판) 말고는 아무것과도 겹치지 않음.</summary>
    bool Free(Pose pose, Collider table)
    {
        int n = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * _bounds.center, _bounds.extents, Overlaps, pose.rotation, ~0, QueryTriggerInteraction.Ignore);   // 벽 충돌 상자(CarryBlocker)는 조준 광선이 무시하는 레이어라 모든 레이어를 봄
        for (int i = 0; i < n; i++) if (Overlaps[i] != table && !Held(Overlaps[i])) return false;
        return true;
    }

    /// <summary>발과 놓을 자리 사이에 벽이나 설비가 있음(그 너머로 넘기지 않음).</summary>
    bool Walled(Vector3 feet, Vector3 at)
    {
        var from = feet + Vector3.up * 0.2f;
        var way = at - feet;
        int n = Physics.RaycastNonAlloc(from, way.normalized, Hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Loose(Hits[i].collider)) return true;
        return false;
    }

    /// <summary>설비가 아니라 옮길 수 있는 것(광석·집게·망치).</summary>
    bool Loose(Collider c)
    {
        if (c == work.TongsTouch || c == work.HammerTouch) return true;
        for (int i = 0; i < ores.Count; i++) if (c.transform.IsChildOf(ores[i].transform)) return true;
        return false;
    }

    /// <summary>지금 들고 있는 재료·도구.</summary>
    bool Held(Collider c) =>
        c.transform.IsChildOf(ores.Current.transform) || (c == work.TongsTouch && motions.Tongs.InHand) || (c == work.HammerTouch && motions.Hammer.InHand);

    static Bounds Measure(OreView ore)
    {
        var result = ore.ShapeBounds;
        var toOre = ore.transform.worldToLocalMatrix;
        foreach (var r in ore.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled) continue;
            var b = r.localBounds;
            var m = toOre * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
                result.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
        }
        return result;
    }
}
