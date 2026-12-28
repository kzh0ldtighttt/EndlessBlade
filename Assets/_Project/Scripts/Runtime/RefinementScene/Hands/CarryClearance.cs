using System;
using UnityEngine;

/// <summary>자유 이동 중 든 도구의 운반 자세가 벽·설비에 닿지 않도록 몸 쪽으로 당길 거리를 정한다(도구마다 하나, 자세 적용은 HammerRig·TongsRig).
/// 도구는 캡슐로, 문 재료는 상자로 보고, 원래 자세부터 조금씩 당겨 처음 비는 자리를 쓴다(벽을 등졌을 때 뒤쪽 벽 때문에 당기지 않음). 시점이 돌면 이전 시점과 지금 사이도 나눠 검사한다.
/// 당길 때는 바로, 공간이 생기면 부드럽게 돌아간다. 작업 모드에서는 당기지 않는다.</summary>
public class CarryClearance : MonoBehaviour
{
    /// <summary>도구 로컬(스케일 전) 캡슐.</summary>
    [Serializable]
    public struct Capsule
    {
        public Vector3 a, b;
        [Min(0.001f)] public float radius;
    }

    /// <summary>도구가 문 재료: 도구 기준 자세(m)와 재료 로컬 경계 상자.</summary>
    public struct Load
    {
        public Pose pose;
        public Bounds bounds;
    }

    const int MaxSteps = 8, Samples = 10;
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly Collider[] Overlaps = new Collider[32];

    [Tooltip("손·도구 기준 시점(HandFrame)")]
    [SerializeField] Transform viewer;
    [Tooltip("작업 모드인지 확인(작업 중엔 당기지 않음)")]
    [SerializeField] WorkMode work;
    [Tooltip("도구 모양(도구 로컬, 끝부분까지). radius는 월드 m")]
    [SerializeField] Capsule[] shape;
    [Tooltip("끝까지 당겼을 때 옮겨지는 양(몸의 수평 방향 기준 m, 위아래 시선과 상관없음). 옆 벽에도 닿지 않게 몸 안쪽(오른손 -x, 왼손 +x)·아래·뒤로")]
    [SerializeField] Vector3 tuck = new Vector3(-0.18f, -0.3f, -0.7f);
    [Tooltip("긴 재료를 물었을 때 뒤로 더 당기는 거리(0.3m를 넘는 재료 길이에 곱하는 비율)")]
    [SerializeField, Min(0f)] float longBack = 0.7f;
    [Tooltip("장애물과 띄울 간격(m)")]
    [SerializeField, Min(0f)] float margin = 0.04f;
    [Tooltip("공간이 생긴 뒤 원래 자세로 돌아가는 빠르기(초, 클수록 느림)")]
    [SerializeField, Min(0.01f)] float releaseSeconds = 0.15f;
    [Tooltip("작업 모드에 들어가고 나올 때 당김을 없애고 되살리는 시간(초)")]
    [SerializeField, Min(0.01f)] float fadeSeconds = 0.25f;
    [Tooltip("시점이 이 각도(도)를 넘게 돌면 그 사이를 나눠 검사")]
    [SerializeField, Min(1f)] float stepDegrees = 6f;
    [Tooltip("장애물로 보지 않는 것(자식 포함): 플레이어·도구·재료, 조준용 상자")]
    [SerializeField] Transform[] ignore;

    Pose _viewer;      // 지난 검사 때 시점
    float _pull, _free;
    int _frame = -2;   // 지난 검사 프레임(이어지지 않으면 처음부터)

    /// <summary>운반 자세 carry(월드)에 더할 이동(월드). 운반 중 매 프레임 한 번 부른다. load = 문 재료(없으면 null).</summary>
    public Vector3 Offset(Pose carry, Load? load)
    {
        var now = new Pose(viewer.position, viewer.rotation);
        bool working = work && work.Working, resumed = Time.frameCount - _frame > 1;
        _frame = Time.frameCount;
        if (resumed) _viewer = now;
        float need = Need(_viewer, now, carry, load);
        _viewer = now;
        _pull = resumed || need > _pull ? need : Mathf.Lerp(need, _pull, Mathf.Exp(-Time.deltaTime / releaseSeconds));
        _free = resumed ? (working ? 0f : 1f) : Mathf.MoveTowards(_free, working ? 0f : 1f, Time.deltaTime / fadeSeconds);
        return Back(now.rotation, load) * (_pull * Mathf.SmoothStep(0f, 1f, _free));
    }

    /// <summary>끝까지 당기는 이동(월드). 시선의 수평 방향만 따른다(내려다볼 때 뒤로 당기는 것이 위로 솟지 않게). 검사와 적용이 함께 쓴다.</summary>
    Vector3 Back(Quaternion view, Load? load) =>
        Quaternion.Euler(0f, view.eulerAngles.y, 0f) * (tuck + Vector3.back * (load is Load l ? Mathf.Max(0f, l.bounds.size.z - 0.3f) * longBack : 0f));

    /// <summary>시점이 from → to로 움직이는 동안 닿지 않으려면 당겨야 하는 비율(0 = 그대로, 1 = 끝까지). carry = 시점이 to일 때 도구 자세.</summary>
    public float Need(Pose from, Pose to, Pose carry, Load? load)
    {
        var inverse = Quaternion.Inverse(to.rotation);
        var local = new Pose(inverse * (carry.position - to.position), inverse * carry.rotation);
        int steps = Mathf.Clamp(Mathf.CeilToInt(Quaternion.Angle(from.rotation, to.rotation) / stepDegrees), 1, MaxSteps);
        float need = 0f;
        for (int i = 1; i <= steps && need < 1f; i++)
        {
            float t = (float)i / steps;
            var rotation = Quaternion.Slerp(from.rotation, to.rotation, t);
            var tool = new Pose(Vector3.Lerp(from.position, to.position, t) + rotation * local.position, rotation * local.rotation);
            need = Mathf.Max(need, NeedAt(tool, Back(rotation, load), load));
        }
        return need;
    }

    float NeedAt(Pose tool, Vector3 back, Load? load)
    {
        int k = 0;
        while (k < Samples && Touching(tool, back * ((float)k / Samples), load)) k++;
        if (k == 0 || k == Samples) return (float)k / Samples;   // 그대로 비어 있음 / 끝까지 당김
        // 빈 자리에서 원래 자세 쪽으로 밀어 보아 닿기 직전까지만 당김(표본 간격만큼 튀지 않게)
        var clear = back * ((float)k / Samples);
        float length = clear.magnitude, free = length;
        foreach (var c in shape)
        {
            Ends(c, tool, clear, out var a, out var b);
            int n = Physics.CapsuleCastNonAlloc(a, b, c.radius + margin, -clear / length, Hits, free, ~0, QueryTriggerInteraction.Ignore);
            free = Nearest(n, free);
        }
        if (load is Load l)
        {
            Box(l, tool, clear, out var center, out var half, out var rotation);
            free = Nearest(Physics.BoxCastNonAlloc(center, half, -clear / length, Hits, rotation, free, ~0, QueryTriggerInteraction.Ignore), free);
        }
        return (1f - free / length) * k / Samples;
    }

    bool Touching(Pose tool, Vector3 offset, Load? load)
    {
        foreach (var c in shape)
        {
            Ends(c, tool, offset, out var a, out var b);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, c.radius + margin, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (AnyObstacle(n)) return true;
        }
        if (!(load is Load l)) return false;
        Box(l, tool, offset, out var center, out var half, out var rotation);
        return AnyObstacle(Physics.OverlapBoxNonAlloc(center, half, Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore));
    }

    bool AnyObstacle(int count)
    {
        for (int i = 0; i < count; i++) if (!Ignored(Overlaps[i].transform)) return true;
        return false;
    }

    float Nearest(int count, float free)
    {
        for (int i = 0; i < count; i++) if (Hits[i].distance < free && !Ignored(Hits[i].transform)) free = Hits[i].distance;
        return free;
    }

    void Box(Load load, Pose tool, Vector3 offset, out Vector3 center, out Vector3 half, out Quaternion rotation)
    {
        rotation = tool.rotation * load.pose.rotation;
        center = tool.position + offset + tool.rotation * load.pose.position + rotation * load.bounds.center;
        half = load.bounds.extents + Vector3.one * margin;
    }

    void Ends(Capsule c, Pose tool, Vector3 offset, out Vector3 a, out Vector3 b)
    {
        a = tool.position + offset + tool.rotation * Vector3.Scale(c.a, transform.lossyScale);
        b = tool.position + offset + tool.rotation * Vector3.Scale(c.b, transform.lossyScale);
    }

    bool Ignored(Transform t)
    {
        foreach (var root in ignore) if (t.IsChildOf(root)) return true;
        return false;
    }

    void OnDrawGizmosSelected()
    {
        if (shape == null) return;
        Gizmos.color = Color.cyan;
        foreach (var c in shape)
        {
            Vector3 a = transform.TransformPoint(c.a), b = transform.TransformPoint(c.b);
            Gizmos.DrawWireSphere(a, c.radius);
            Gizmos.DrawWireSphere(b, c.radius);
            Gizmos.DrawLine(a, b);
        }
    }
}
