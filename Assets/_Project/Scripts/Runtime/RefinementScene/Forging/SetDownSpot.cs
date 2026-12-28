using UnityEngine;

/// <summary>든 재료를 떨어뜨릴 플레이어 바로 앞 바닥 자리를 찾는다. 들고 있던 곳 바로 아래부터 보고, 벽·설비·놓인 물건과 겹치지 않으며
/// 손이 닿아 다시 집을 수 있는 자리만 준다. 입력이 들어왔을 때만 부른다.</summary>
public class SetDownSpot : MonoBehaviour
{
    [SerializeField] OreSet ores;
    [SerializeField] ArmReach reach;
    [SerializeField] WorkMode work;
    [SerializeField] ForgingMotions motions;
    [SerializeField] PlayerRig player;
    [Tooltip("발에서 떨어진 재료 가운데까지 최소·최대 거리(m)")]
    [SerializeField] Vector2 floorRange = new Vector2(0.3f, 0.7f);

    static readonly Collider[] Overlaps = new Collider[32];
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly float[] FloorTurns = { 0f, 25f, -25f, 50f, -50f };   // 앞쪽만

    Bounds _bounds;   // 지금 재료의 보이는 전체(가드·손잡이 포함, 재료 로컬)

    /// <summary>지금 재료가 떨어져 누울 자세. size = 바닥에서 차지하는 크기(재료 로컬 x, z). 앞에 안전한 자리가 없으면 false.</summary>
    public bool Find(out Pose pose, out Rect size)
    {
        var ore = ores.Current;
        Physics.SyncTransforms();
        _bounds = Measure(ore);
        size = Rect.MinMaxRect(_bounds.min.x, _bounds.min.z, _bounds.max.x, _bounds.max.z);
        var feet = player.transform.position;
        var held = Vector3.ProjectOnPlane(ore.transform.position + ore.transform.rotation * _bounds.center - feet, Vector3.up);
        if (held.sqrMagnitude < 1e-4f) held = player.transform.forward;
        float far = Mathf.Clamp(held.magnitude, floorRange.x, floorRange.y);
        float heading = ore.IsLong ? Quaternion.LookRotation(Vector3.ProjectOnPlane(ore.transform.forward, Vector3.up)).eulerAngles.y : motions.Rested(default).rotation.eulerAngles.y;   // 들고 있던 방향 그대로
        foreach (float turn in FloorTurns)
            for (int step = 0; step < 3; step++)
            {
                var at = feet + Quaternion.Euler(0f, turn, 0f) * held.normalized * Mathf.Lerp(far, floorRange.x, step * 0.5f);
                if (Walled(feet, at)) continue;
                for (int k = 0; k < (ore.IsLong ? 4 : 1); k++)   // 긴 재료는 좁으면 돌려서
                {
                    pose = Lay(ore, at, heading + k * 45f);
                    if (Free(pose) && reach.ToFloor(pose)) return true;
                }
            }
        pose = default;
        return false;
    }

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

    /// <summary>pose에 놓은 재료 상자가 아무것과도 겹치지 않음.</summary>
    bool Free(Pose pose)
    {
        int n = Physics.OverlapBoxNonAlloc(pose.position + pose.rotation * _bounds.center, _bounds.extents, Overlaps, pose.rotation, ~0, QueryTriggerInteraction.Ignore);   // 벽 충돌 상자(CarryBlocker)는 조준 광선이 무시하는 레이어라 모든 레이어를 봄
        for (int i = 0; i < n; i++) if (!Held(Overlaps[i])) return false;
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
