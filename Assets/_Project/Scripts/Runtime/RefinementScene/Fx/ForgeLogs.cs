using UnityEngine;

/// <summary>화구 안 장작 모습: 던져 넣은 장작이 멎을 무작위 자리(LogHeap), 장작마다 탄 정도(BurningLogs)에 맞는 단계의 모델(BurnStages), 아래 것이 낮아지거나 다 타면 나머지가 그 자리에서 내려앉는 움직임.</summary>
public class ForgeLogs : MonoBehaviour
{
    [SerializeField] ForgeFuel fuel;
    [SerializeField] ForgeFire fire;
    [Tooltip("장작 모델(가득 찬 수만큼, 길이 = z, 원점 = 가운데). 같은 부모(화구 기준점) 아래에 둘 것. 모델·재질은 stages가 바꿔 끼움")]
    [SerializeField] Transform[] logs;
    [Tooltip("탄 정도에 따른 다섯 모델")]
    [SerializeField] BurnStages stages;
    [Tooltip("장작이 놓이는 받침 범위(화구 기준점의 x, z, m). 앞쪽은 입구 턱보다 안쪽")]
    [SerializeField] Rect bed = new Rect(-0.42f, -0.28f, 0.82f, 0.7f);
    [Tooltip("화구 안쪽 치수. 장작 받침 높이도 여기서 정함")]
    [SerializeField] HearthShape shape;
    [Tooltip("장작 길이·반지름(m)")]
    [SerializeField, Min(0.01f)] float length = 0.36f, radius = 0.045f;
    [Tooltip("던질 때 무작위로 골라 보는 자리 수. 클수록 낮고 넓게 쌓임")]
    [SerializeField, Range(1, 20)] int tries = 8;
    [Tooltip("턱·벽에 걸리지 않고 날아들 자리를 찾아 보는 수")]
    [SerializeField, Range(1, 20)] int aims = 10;
    [Tooltip("시작할 때 들어 있는 장작이 한 차례마다 더 타 있는 정도(장작 1개 타는 시간 기준)")]
    [SerializeField, Range(0f, 1f)] float startSpread = 0.35f;
    [Tooltip("아래 장작이 다 탄 뒤 나머지가 내려앉는 빠르기(m/초)")]
    [SerializeField, Min(0.01f)] float settleSpeed = 0.15f;
    [Tooltip("내려앉으며 기우는 빠르기(도/초)")]
    [SerializeField, Min(1f)] float settleTurn = 40f;

    static readonly int Fire = Shader.PropertyToID("_Fire");
    readonly System.Random _rng = new System.Random();
    BurningLogs _burning;
    LogHeap _heap;   // _burning과 같은 순서
    Renderer[] _renderers;
    int[] _stage;    // 모델 번호마다 지금 끼운 단계
    MaterialPropertyBlock _look;
    Transform Hearth => logs[0].parent;

    void Start()   // 연료를 채운(Awake) 뒤
    {
        _look = new MaterialPropertyBlock();
        _renderers = new Renderer[logs.Length];
        _stage = new int[logs.Length];
        for (int i = 0; i < logs.Length; i++)
        {
            _renderers[i] = logs[i].GetComponentInChildren<Renderer>(true);
            stages.Swap(_renderers[i], 0);
            logs[i].gameObject.SetActive(false);
        }
        _heap = new LogHeap(bed, shape.floor, length, radius);
        _burning = new BurningLogs(fuel.State.Logs, startSpread);
        for (int i = 0; i < _burning.Count; i++)
        {
            _heap.Add(_heap.Throw(_rng, tries));
            Show(_burning.Id(i), _heap[i].at, Quaternion.LookRotation(_heap[i].Axis) * Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f));
        }
    }

    const float MaxSpin = 1000f;   // 날아가며 이보다 빨리 돌아야 하는 자리(도/초)는 피함

    /// <summary>gate(월드)에서 손을 떠난 장작이 날아가는 길과 멎을 자리 spot(화구 기준점). 부를 때마다 달라진다. 장작 전체가 턱·벽을 지나가는 자리를 고르고, 없으면 가장 덜 걸리는 자리.</summary>
    public LogToss Aim(Pose gate, float speed, float gravity, float straight, out LogHeap.Lying spot)
    {
        gate = ToHearth(gate);
        var reach = shape.Reach(gate, straight);
        LogToss best = default;
        spot = default;
        float least = float.MaxValue;
        for (int i = 0; i < aims && least > 0f; i++)
        {
            var lying = _heap.Throw(_rng, 3, reach);
            var toss = new LogToss(gate, lying.at, lying.Axis, speed, gravity, straight);
            float bad = toss.Overlap(shape, length, radius) + Mathf.Max(0f, toss.Spin - MaxSpin) * 1e-5f;
            if (bad >= least) continue;
            (least, best, spot) = (bad, toss, lying);
        }
        return best;
    }

    public Pose ToHearth(Pose world) => new Pose(Hearth.InverseTransformPoint(world.position), Quaternion.Inverse(Hearth.rotation) * world.rotation);
    public Pose ToWorld(Pose hearth) => new Pose(Hearth.TransformPoint(hearth.position), Hearth.rotation * hearth.rotation);
    public Vector3 ToWorld(Vector3 velocity) => Hearth.rotation * velocity;
    public float LogLength => length;

    /// <summary>방금 연료로 더한 장작이 Aim이 준 spot에 at 자세(화구 기준점)로 떨어져 있음: 그 자세 그대로 타기 시작한다.</summary>
    public void Receive(LogHeap.Lying spot, Pose at)
    {
        _burning.Set(fuel.State.Logs);
        while (_heap.Count >= _burning.Count) _heap.RemoveOldest();
        _heap.Add(spot);
        at.position.y = Mathf.Max(at.position.y, _heap[_heap.Count - 1].at.y);   // 날아오는 사이 다른 장작이 먼저 놓였으면 그 위에
        Show(_burning.Id(_burning.Count - 1), at.position, at.rotation);
    }

    void Show(int id, Vector3 position, Quaternion rotation)
    {
        logs[id].localPosition = position;
        logs[id].localRotation = rotation;
        logs[id].gameObject.SetActive(true);
        if (_stage[id] != 0) stages.Swap(_renderers[id], _stage[id] = 0);   // 다 탄 장작이 쓰던 모델: 새 장작 모습으로
        stages.Pose(logs[id], _renderers[id].transform, 0, 0f, radius);
    }

    void Update()
    {
        _burning.Set(fuel.State.Logs);
        while (_heap.Count > _burning.Count) _heap.RemoveOldest();
        for (int id = 0; id < logs.Length; id++)
        {
            int at = -1;
            for (int i = 0; i < _burning.Count; i++) if (_burning.Id(i) == id) at = i;
            if (at < 0) { if (logs[id].gameObject.activeSelf) logs[id].gameObject.SetActive(false); continue; }
            float burnt = _burning.Burnt(at);
            int stage = stages.Of(burnt);
            if (stage != _stage[id]) stages.Swap(_renderers[id], _stage[id] = stage);
            _heap.Thin(at, stages.Thickness(stage));
            _look.SetFloat(Fire, fire.Level);
            _renderers[id].SetPropertyBlock(_look);
            Settle(logs[id], _heap[at]);
            stages.Pose(logs[id], _renderers[id].transform, stage, burnt, radius);
        }
    }

    /// <summary>놓인 자세로 서서히 내려앉는다. 둥근 장작이라 굴림과 앞뒤는 지금 그대로 둔다.</summary>
    void Settle(Transform log, LogHeap.Lying to)
    {
        log.localPosition = Vector3.MoveTowards(log.localPosition, to.at, settleSpeed * Time.deltaTime);
        var forward = log.localRotation * Vector3.forward;
        var axis = Vector3.Dot(forward, to.Axis) < 0f ? -to.Axis : to.Axis;
        log.localRotation = Quaternion.RotateTowards(log.localRotation, Quaternion.FromToRotation(forward, axis) * log.localRotation, settleTurn * Time.deltaTime);
    }
}
