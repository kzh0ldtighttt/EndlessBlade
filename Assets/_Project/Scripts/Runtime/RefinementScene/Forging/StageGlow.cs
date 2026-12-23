using UnityEngine;

/// <summary>단조 단계 완료 연출. 1차 단조 완료(Shaped) = 칼날 전체가 한 번 밝아졌다가 열색으로 돌아옴(HeatGlow에 더함),
/// 담금질 준비 완료(QuenchPrepared) = 좁은 은백색 빛이 칼날 뿌리에서 칼끝으로 한 번 지나감(완성 칼날 메시에 덧그림).
/// 시작한 순간의 광석을 기억하고 매 프레임 그 자리에 그리므로 집게로 들고 나가도 따라간다. 판정·회수·재질은 건드리지 않는다.</summary>
[DefaultExecutionOrder(300)]   // 집게(100)·손(200)이 칼날을 옮긴 뒤 같은 프레임 자리에 그림
public class StageGlow : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] OreSet ores;
    [Header("1차 단조 완료: 전체 맥동")]
    [Tooltip("가장 밝을 때 열색 발광에 더하는 빛")]
    [SerializeField, ColorUsage(false, true)] Color pulseColor = new Color(1.1f, 0.8f, 0.45f);
    [Tooltip("마지막 변형이 끝나 칼날이 된 뒤 시작까지(초)")]
    [SerializeField, Min(0f)] float pulseDelay = 0.02f;
    [SerializeField, Min(0.05f)] float pulseSeconds = 0.35f;
    [Tooltip("전체 시간 중 가장 밝아지는 때(0~1)")]
    [SerializeField, Range(0.05f, 0.95f)] float pulsePeak = 0.3f;
    [Header("담금질 준비 완료: 지나가는 반짝임")]
    [Tooltip("EndlessBlade/BladeShimmer 재질(색·폭)")]
    [SerializeField] Material shimmer;
    [SerializeField, Min(0f)] float shimmerDelay = 0.05f;
    [SerializeField, Min(0.05f)] float shimmerSeconds = 0.45f;

    static readonly int Head = Shader.PropertyToID("_Head");
    static readonly int Width = Shader.PropertyToID("_Width");

    OreView _pulsing, _shining;
    float _pulseTime, _shineTime;
    MaterialPropertyBlock _block;

    void Awake() => _block = new MaterialPropertyBlock();
    void OnEnable() { forging.Shaped += Pulse; forging.QuenchPrepared += Shine; }

    void OnDisable()
    {
        forging.Shaped -= Pulse;
        forging.QuenchPrepared -= Shine;
        EndPulse();
        _shining = null;
    }

    void Pulse()
    {
        EndPulse();
        _pulsing = ores.Current;
        _pulseTime = -pulseDelay;
    }

    void Shine()
    {
        _shining = ores.Current;
        _shineTime = -shimmerDelay;
    }

    void EndPulse()
    {
        if (_pulsing) _pulsing.Glow.SetPulse(Color.black);
        _pulsing = null;
    }

    void LateUpdate()
    {
        if (_pulsing && _pulsing.IsFinished) StepPulse();
        if (_shining) StepShine();
    }

    void StepPulse()
    {
        _pulseTime += Time.deltaTime;
        float t = _pulseTime / pulseSeconds;
        if (t >= 1f) { EndPulse(); return; }
        if (t <= 0f) return;
        float level = t < pulsePeak ? t / pulsePeak : (1f - t) / (1f - pulsePeak);
        _pulsing.Glow.SetPulse(pulseColor * Mathf.SmoothStep(0f, 1f, level));
    }

    void StepShine()
    {
        _shineTime += Time.deltaTime;
        float t = _shineTime / shimmerSeconds;
        if (t >= 1f) { _shining = null; return; }
        if (t <= 0f) return;
        var blade = _shining.FinishedBlade;
        var mesh = blade.GetComponent<MeshFilter>().sharedMesh;
        var b = mesh.bounds;   // 칼날 메시 +y = 칼끝
        float margin = shimmer.GetFloat(Width) * 2.5f;   // 양 끝에서 띠가 완전히 들어오고 나가게
        _block.SetFloat(Head, Mathf.Lerp(b.min.y - margin, b.max.y + margin, t));
        var renderer = blade.GetComponent<Renderer>();
        var draw = new RenderParams(shimmer) { layer = blade.gameObject.layer, matProps = _block, worldBounds = renderer.bounds };
        for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(draw, mesh, i, blade.localToWorldMatrix);
    }
}
