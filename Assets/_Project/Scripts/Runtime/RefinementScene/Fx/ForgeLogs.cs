using UnityEngine;

/// <summary>화구 안 장작 모습: 던져 넣은 장작이 멎을 무작위 자리(LogHeap), 장작마다 탄 정도(BurningLogs → 재질의 _Burn), 아래 것이 다 타면 나머지가 그 자리에서 내려앉는 움직임.</summary>
public class ForgeLogs : MonoBehaviour
{
    [SerializeField] ForgeFuel fuel;
    [SerializeField] ForgeFire fire;
    [Tooltip("장작 모델(가득 찬 수만큼, 길이 = z, 원점 = 가운데). 같은 부모(화구 기준점) 아래에 둘 것. 재질은 BurningLog 셰이더")]
    [SerializeField] Transform[] logs;
    [Tooltip("장작이 놓이는 화구 바닥 범위(화구 기준점의 x, z, m)")]
    [SerializeField] Rect bed = new Rect(-0.42f, -0.1f, 0.82f, 0.58f);
    [Tooltip("화구 바닥 높이(화구 기준점의 y, m)")]
    [SerializeField] float floor = 0.8f;
    [Tooltip("장작 길이·반지름(m)")]
    [SerializeField, Min(0.01f)] float length = 0.36f, radius = 0.045f;
    [Tooltip("던질 때 무작위로 골라 보는 자리 수. 클수록 낮고 넓게 쌓임")]
    [SerializeField, Range(1, 20)] int tries = 8;
    [Tooltip("시작할 때 들어 있는 장작이 한 차례마다 더 타 있는 정도(장작 1개 타는 시간 기준)")]
    [SerializeField, Range(0f, 1f)] float startSpread = 0.35f;
    [Tooltip("아래 장작이 다 탄 뒤 나머지가 내려앉는 빠르기(m/초)")]
    [SerializeField, Min(0.01f)] float settleSpeed = 0.15f;
    [Tooltip("내려앉으며 기우는 빠르기(도/초)")]
    [SerializeField, Min(1f)] float settleTurn = 40f;

    static readonly int Burn = Shader.PropertyToID("_Burn"), Fire = Shader.PropertyToID("_Fire");
    readonly System.Random _rng = new System.Random();
    BurningLogs _burning;
    LogHeap _heap;   // _burning과 같은 순서
    Renderer[] _renderers;
    MaterialPropertyBlock _look;
    Transform Hearth => logs[0].parent;

    void Start()   // 연료를 채운(Awake) 뒤
    {
        _look = new MaterialPropertyBlock();
        _renderers = new Renderer[logs.Length];
        for (int i = 0; i < logs.Length; i++)
        {
            _renderers[i] = logs[i].GetComponentInChildren<Renderer>(true);
            logs[i].gameObject.SetActive(false);
        }
        _heap = new LogHeap(bed, floor, length, radius);
        _burning = new BurningLogs(fuel.State.Logs, startSpread);
        for (int i = 0; i < _burning.Count; i++)
        {
            _heap.Add(_heap.Throw(_rng, tries));
            Show(_burning.Id(i), _heap[i].at, Quaternion.LookRotation(_heap[i].Axis) * Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f));
        }
    }

    /// <summary>지금 던지는 장작이 멎을 자리(월드, 길이 = z). 부를 때마다 달라진다.</summary>
    public Pose Aim(out LogHeap.Lying spot)
    {
        spot = _heap.Throw(_rng, tries);
        return new Pose(Hearth.TransformPoint(spot.at), Hearth.rotation * Quaternion.LookRotation(spot.Axis));
    }

    /// <summary>방금 연료로 더한 장작이 Aim이 준 spot에 at 자세로 떨어져 있음: 그 자세 그대로 타기 시작한다.</summary>
    public void Receive(LogHeap.Lying spot, Pose at)
    {
        _burning.Set(fuel.State.Logs);
        while (_heap.Count >= _burning.Count) _heap.RemoveOldest();
        _heap.Add(spot);
        Show(_burning.Id(_burning.Count - 1), Hearth.InverseTransformPoint(at.position), Quaternion.Inverse(Hearth.rotation) * at.rotation);
    }

    void Show(int id, Vector3 position, Quaternion rotation)
    {
        logs[id].localPosition = position;
        logs[id].localRotation = rotation;
        logs[id].gameObject.SetActive(true);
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
            _look.SetFloat(Burn, _burning.Burnt(at));
            _look.SetFloat(Fire, fire.Level);
            _renderers[id].SetPropertyBlock(_look);
            Settle(logs[id], _heap[at]);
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
