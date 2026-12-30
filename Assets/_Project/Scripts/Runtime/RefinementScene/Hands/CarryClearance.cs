using System;
using UnityEngine;

/// <summary>자유 이동 중 든 도구의 운반 자세가 벽·설비·조수에 닿지 않도록 몸 쪽으로 당길 거리를 정한다(도구마다 하나, 자세 적용은 HammerRig·TongsRig).
/// 도구는 캡슐로, 문 재료는 상자로 보고, 원래 자세부터 조금씩 당겨 처음 비는 자리를 쓴다(벽을 등졌을 때 뒤쪽 벽 때문에 당기지 않음). 시점이 돌면 이전 시점과 지금 사이도 나눠 검사한다.
/// 걷거나 도는 쪽의 잠시 뒤 자세도 미리 보아 닿기 전부터 조금씩 당긴다(면을 스치면 조금만 닿아도 멀리 물러나야 비므로). 지금 닿으면 바로 당기고, 공간이 생기면 부드럽게 돌아간다. 작업 모드에서는 당기지 않는다.</summary>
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

    const int MaxSteps = 8, Samples = 40, Looks = 6;
    static readonly Collider[] Overlaps = new Collider[64];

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
    [Tooltip("이만큼 뒤(초)에 닿을 것을 미리 보아 당기기 시작. 멈춰 있으면 당기지 않음. 0 = 닿을 때만")]
    [SerializeField, Min(0f)] float lookAhead = 0.3f;
    [Tooltip("미리 당기는 자세를 따라가고 움직임을 고르게 읽는 빠르기(초)")]
    [SerializeField, Min(0.01f)] float easeSeconds = 0.05f;
    [Tooltip("작업 모드에 들어가고 나올 때 당김을 없애고 되살리는 시간(초)")]
    [SerializeField, Min(0.01f)] float fadeSeconds = 0.25f;
    [Tooltip("시점이 이 각도(도)를 넘게 돌면 그 사이를 나눠 검사")]
    [SerializeField, Min(1f)] float stepDegrees = 6f;
    [Tooltip("장애물로 보지 않는 것(자식 포함): 플레이어·도구·재료, 조준용 상자")]
    [SerializeField] Transform[] ignore;

    [Tooltip("장애물로 볼 몸체 트리거(조수 몸통). 다른 트리거는 무시하므로 조준용 상자와 따로 둠")]
    [SerializeField] Collider[] bodies = new Collider[0];

    Pose _viewer;      // 지난 검사 때 시점
    Vector3 _velocity; // 시점 이동(m/s)
    float _turn;       // 시점 좌우 회전(도/s)
    float _pull, _free;
    int _frame = -2;   // 지난 검사 프레임(이어지지 않으면 처음부터)

    /// <summary>운반 자세 carry(월드)에 더할 이동(월드). 운반 중 매 프레임 한 번 부른다. load = 문 재료(없으면 null).</summary>
    public Vector3 Offset(Pose carry, Load? load)
    {
        var now = new Pose(viewer.position, viewer.rotation);
        bool working = work && work.Working, resumed = Time.frameCount - _frame > 1;
        _frame = Time.frameCount;
        Follow(now, carry, load, Time.deltaTime, resumed, working);
        _free = resumed ? (working ? 0f : 1f) : Mathf.MoveTowards(_free, working ? 0f : 1f, Time.deltaTime / fadeSeconds);
        return Back(now.rotation, load) * (_pull * Mathf.SmoothStep(0f, 1f, _free));
    }

    /// <summary>지금 당길 비율을 정한다. 닿으면 바로, 미리 보고 당기는 몫은 부드럽게.</summary>
    void Follow(Pose now, Pose carry, Load? load, float dt, bool resumed, bool working)
    {
        if (resumed)
        {
            _viewer = now;
            _velocity = Vector3.zero;
            _turn = 0f;
        }
        else if (dt > 0f)
        {
            float ease = 1f - Mathf.Exp(-dt / easeSeconds);
            _velocity = Vector3.Lerp(_velocity, (now.position - _viewer.position) / dt, ease);
            _turn = Mathf.Lerp(_turn, Mathf.DeltaAngle(_viewer.rotation.eulerAngles.y, now.rotation.eulerAngles.y) / dt, ease);
        }
        float need = Need(_viewer, now, carry, load);
        _viewer = now;
        float goal = resumed || working ? need : Mathf.Max(need, Ahead(now, carry, load, _velocity, _turn));
        _pull = resumed ? need : Mathf.Max(need, Mathf.Lerp(goal, _pull, Mathf.Exp(-dt / (goal > _pull ? easeSeconds : releaseSeconds))));
        if (_pull <= need) return;
        var back = Back(now.rotation, load);   // 미리 당긴 자리가 다른 것에 닿으면 더 당겨 비는 자리로, 없으면 필요한 만큼만
        _pull = Clear(carry, back, load, _pull);
        if (_pull >= 1f && Touching(carry, back, load)) _pull = need;
    }

    /// <summary>velocity(m/s)·좌우 회전 turn(도/s)으로 계속 움직이면 lookAhead초 안에 닿을 것에 대비해 지금 당겨 둘 비율. 가까운 때일수록 많이.
    /// 위아래 회전은 미리 보지 않는다(긴 재료는 위아래 시점을 따라가지 않아 어긋남).</summary>
    public float Ahead(Pose now, Pose carry, Load? load, Vector3 velocity, float turn)
    {
        if (velocity.sqrMagnitude < 0.0004f && Mathf.Abs(turn) < 2f) return 0f;
        var inverse = Quaternion.Inverse(now.rotation);
        var local = new Pose(inverse * (carry.position - now.position), inverse * carry.rotation);
        float pull = 0f;
        for (int i = 1; i < Looks; i++)
        {
            float t = (float)i / Looks;
            if (1f - t <= pull) break;
            var rotation = Quaternion.Euler(0f, turn * lookAhead * t, 0f) * now.rotation;
            var tool = new Pose(now.position + velocity * (lookAhead * t) + rotation * local.position, rotation * local.rotation);
            pull = Mathf.Max(pull, Clear(tool, Back(rotation, load), load, 0f) * (1f - t));
        }
        return pull;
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
            need = Clear(tool, Back(rotation, load), load, need);
        }
        return need;
    }

    /// <summary>tool을 from 비율부터 더 당겨 처음 비는 비율(없으면 1).</summary>
    float Clear(Pose tool, Vector3 back, Load? load, float from)
    {
        if (!Touching(tool, back * from, load)) return from;
        int k = Mathf.FloorToInt(from * Samples) + 1;
        while (k <= Samples && Touching(tool, back * ((float)k / Samples), load)) k++;
        if (k > Samples) return 1f;
        float touching = Mathf.Max(from, (k - 1f) / Samples), clear = (float)k / Samples;
        for (int i = 0; i < 4; i++)   // 표본 간격만큼 튀지 않게 닿기 직전까지 좁힘
        {
            float middle = (touching + clear) * 0.5f;
            if (Touching(tool, back * middle, load)) touching = middle;
            else clear = middle;
        }
        return clear;
    }

    bool Touching(Pose tool, Vector3 offset, Load? load)
    {
        foreach (var c in shape)
        {
            Ends(c, tool, offset, out var a, out var b);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, c.radius + margin, Overlaps, ~0, QueryTriggerInteraction.Collide);
            if (AnyObstacle(n)) return true;
        }
        if (!(load is Load l)) return false;
        Box(l, tool, offset, out var center, out var half, out var rotation);
        return AnyObstacle(Physics.OverlapBoxNonAlloc(center, half, Overlaps, rotation, ~0, QueryTriggerInteraction.Collide));
    }

    bool AnyObstacle(int count)
    {
        for (int i = 0; i < count; i++) if (Overlaps[i].isTrigger ? Array.IndexOf(bodies, Overlaps[i]) >= 0 : !Ignored(Overlaps[i].transform)) return true;
        return false;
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
