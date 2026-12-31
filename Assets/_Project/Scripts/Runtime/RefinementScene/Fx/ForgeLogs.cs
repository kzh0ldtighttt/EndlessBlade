using UnityEngine;

/// <summary>화구 안 장작 모습: 던져 넣은 장작이 멎을 무작위 자리(LogHeap), 장작마다 탄 정도(BurningLogs)에 따라 이어지는 모습(BurnStages), 아래 것이 낮아지거나 다 타면 나머지가 그 자리에서 내려앉는 움직임.</summary>
public class ForgeLogs : MonoBehaviour
{
    [SerializeField] ForgeFuel fuel;
    [SerializeField] ForgeFire fire;
    [Tooltip("장작 모델(가득 찬 수만큼, 길이 = z, 원점 = 가운데). 같은 부모(화구 기준점) 아래에 둘 것. 자식에 블렌드 셰이프 모델(BurningLogMorph)의 SkinnedMeshRenderer")]
    [SerializeField] Transform[] logs;
    [Tooltip("탄 정도에 따른 다섯 단계")]
    [SerializeField] BurnStages stages;
    [Tooltip("장작이 놓이는 받침 범위(화구 기준점의 x, z, m). 앞쪽은 입구 턱보다 안쪽")]
    [SerializeField] Rect bed = new Rect(-0.42f, -0.28f, 0.82f, 0.7f);
    [Tooltip("화구 안쪽 치수. 장작 받침 높이도 여기서 정함")]
    [SerializeField] HearthShape shape;
    [Tooltip("장작 길이·반지름(m)")]
    [SerializeField, Min(0.01f)] float length = 0.306f, radius = 0.03825f;
    [Tooltip("던질 때 무작위로 골라 보는 자리 수. 클수록 낮고 넓게 쌓임")]
    [SerializeField, Range(1, 20)] int tries = 8;
    [Tooltip("턱·벽에 걸리지 않고 날아들 자리를 찾아 보는 수")]
    [SerializeField, Range(1, 20)] int aims = 10;
    [Tooltip("시작할 때 들어 있는 장작이 한 차례마다 더 타 있는 정도(장작 1개 타는 시간 기준)")]
    [SerializeField, Range(0f, 1f)] float startSpread = 0.35f;
    [Tooltip("아래 장작이 타며 낮아질 때 따라 내려앉는 빠르기(1초에 남은 거리의 몇 배)")]
    [SerializeField, Min(0.1f)] float settleRate = 3f;

    static readonly int Fire = Shader.PropertyToID("_Fire"), Burn = Shader.PropertyToID("_Burn");
    const float ShapeStep = 0.004f, ThinStep = 0.01f;   // 형태·더미 높이는 이만큼 달라졌을 때만 다시 셈(눈에 띄지 않는 차이)
    readonly System.Random _rng = new System.Random();
    BurningLogs _burning;
    LogHeap _heap;   // _burning과 같은 순서
    SkinnedMeshRenderer[] _renderers;
    float[] _shape;  // 모델 번호마다 지금 형태의 단계 자리
    float[] _down;   // 모델 번호마다 아랫면이 아래로 돌 각도(BurnStages.Pose)
    float[] _fall;   // 모델 번호마다 떨어지는 빠르기(m/초, 0 = 받쳐져 있음)
    MaterialPropertyBlock _look;
    Transform Hearth => logs[0].parent;

    void Start()   // 연료를 채운(Awake) 뒤
    {
        _look = new MaterialPropertyBlock();
        _renderers = new SkinnedMeshRenderer[logs.Length];
        _shape = new float[logs.Length];
        _down = new float[logs.Length];
        _fall = new float[logs.Length];
        for (int i = 0; i < logs.Length; i++)
        {
            _renderers[i] = logs[i].GetComponentInChildren<SkinnedMeshRenderer>(true);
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

    /// <summary>gate(월드)에서 손을 떠난 장작이 날아가는 길과 멎을 자리 spot(화구 기준점). 부를 때마다 달라진다. 장작 전체가 턱·벽을 지나가고 놓는 곳보다 낮은 자리를 고르고, 없으면 가장 덜 걸리는 자리.</summary>
    public LogToss Aim(Pose gate, float gravity, float straight, out LogHeap.Lying spot)
    {
        gate = ToHearth(gate);
        var reach = shape.Reach(gate, straight);
        LogToss best = default;
        spot = default;
        float least = float.MaxValue;
        for (int i = 0; i < aims && least > 0f; i++)
        {
            var lying = _heap.Throw(_rng, 3, reach);
            var toss = new LogToss(gate, lying.at, lying.Axis, gravity, straight);
            float bad = toss.Overlap(shape, length, radius) + Mathf.Max(0f, lying.at.y - gate.position.y) + Mathf.Max(0f, toss.Spin - MaxSpin) * 1e-5f;
            if (bad >= least) continue;
            (least, best, spot) = (bad, toss, lying);
        }
        return best;
    }

    public Pose ToHearth(Pose world) => new Pose(Hearth.InverseTransformPoint(world.position), Quaternion.Inverse(Hearth.rotation) * world.rotation);
    public Pose ToWorld(Pose hearth) => new Pose(Hearth.TransformPoint(hearth.position), Hearth.rotation * hearth.rotation);
    public Vector3 ToWorld(Vector3 velocity) => Hearth.rotation * velocity;
    public float LogLength => length;
    public float LogRadius => radius;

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
        _fall[id] = 0f;
        Look(id, 0f);   // 다 탄 장작이 쓰던 모델: 새 장작 모습으로
    }

    /// <summary>모델 id를 탄 정도에 맞는 모습으로.</summary>
    void Look(int id, float burnt)
    {
        float stage = stages.At(burnt);
        if (Mathf.Abs(stage - _shape[id]) >= ShapeStep || stage == 0f) stages.Shape(_renderers[id], _shape[id] = stage);
        _look.SetFloat(Fire, fire.Level);
        _look.SetFloat(Burn, stage);
        _renderers[id].SetPropertyBlock(_look);
        stages.Pose(logs[id], _renderers[id].transform, burnt, radius, ref _down[id]);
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
            _heap.Thin(at, Mathf.Round(stages.Thickness(burnt) / ThinStep) * ThinStep);
            Settle(logs[id], _heap[at], ref _fall[id]);
            Look(id, burnt);
        }
    }

    const float Loose = 0.005f, Gravity = 9.81f;   // 받침과 이만큼(m) 넘게 벌어지면 떨어짐

    /// <summary>놓인 자세로 내려앉는다. 받치던 것이 없어져 벌어졌으면 중력으로 떨어지고, 타며 조금씩 낮아지는 것은 부드럽게 따라간다. 둥근 장작이라 굴림과 앞뒤는 지금 그대로 둔다.</summary>
    void Settle(Transform log, LogHeap.Lying to, ref float fall)
    {
        var forward = log.localRotation * Vector3.forward;
        var rest = Quaternion.FromToRotation(forward, Vector3.Dot(forward, to.Axis) < 0f ? -to.Axis : to.Axis) * log.localRotation;
        float gap = Mathf.Max(Vector3.Distance(log.localPosition, to.at), Quaternion.Angle(log.localRotation, rest) * Mathf.Deg2Rad * length * 0.5f);   // 가운데와 끝 중 더 벌어진 쪽
        float share = 1f - Mathf.Exp(-settleRate * Time.deltaTime);
        if (fall > 0f || gap > Loose)
        {
            fall += Gravity * Time.deltaTime;
            share = fall * Time.deltaTime >= gap ? 1f : fall * Time.deltaTime / gap;
            if (share >= 1f) fall = 0f;
        }
        log.localPosition = Vector3.Lerp(log.localPosition, to.at, share);
        log.localRotation = Quaternion.Slerp(log.localRotation, rest, share);
    }
}
