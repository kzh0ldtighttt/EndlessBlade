using UnityEngine;

/// <summary>
/// 파츠 부착 이펙트: 장착 확정 순간 결합점에서 섬광+불티(1회).
/// 색·밝기·개수·지속 시간은 프리팹의 Particle System에서 조절한다. 코드는 부착 상태/이벤트를 재생에 연결만 한다.
/// 조립 씬은 PartPlacementController.Placed로 재생하고, 재련 씬은 placement·assembly·view를 비우고 조립대가 Play를 부른다(크기 = 이 오브젝트 스케일).
/// </summary>
public class AttachFx : MonoBehaviour
{
    [SerializeField] PartPlacementController placement;
    [SerializeField] SwordAssembly assembly;
    [SerializeField] SwordPreviewView view;
    [Tooltip("장착 효과를 결합점에서 카메라 쪽으로 띄우는 거리(파츠 메쉬에 묻히지 않게)")]
    [SerializeField] float burstLift = 0.25f;
    [SerializeField] ParticleSystem metalBurstPrefab;   // 가드·손잡이: 금빛 섬광+불티
    [SerializeField] ParticleSystem gemBurstPrefab;     // 보석: 흰색 기반, 보석 색을 곱한다
    [Tooltip("보석 효과의 자식 파티클(반짝임)에만 PartDefinition.sparkleColor를 곱한다. 루트 중심 섬광은 프리팹 색 그대로(파티클이 하나뿐이면 그것에 곱함)")]
    [SerializeField] bool tintGemBySparkleColor = true;

    ParticleSystem _metal, _gem;
    ParticleSystem[] _gemParts;
    Color[] _gemBase;
    int _gemFirst;       // 프리팹 원래 색(매번 곱해 누적되지 않게)

    void Awake()
    {
        _metal = Spawn(metalBurstPrefab);
        _gem = Spawn(gemBurstPrefab);
        if (_gem)
        {
            var marked = _gem.GetComponent<GemTintTargets>();   // 있으면 지정한 파티클만, 없으면 루트를 뺀 자식 전부
            _gemParts = marked ? marked.targets : _gem.GetComponentsInChildren<ParticleSystem>(true);
            _gemFirst = marked || _gemParts.Length == 1 ? 0 : 1;
            _gemBase = new Color[_gemParts.Length];
            for (int i = 0; i < _gemParts.Length; i++) _gemBase[i] = _gemParts[i].main.startColor.color;
        }
    }

    void OnEnable() { if (placement) placement.Placed += OnPlaced; }
    void OnDisable() { if (placement) placement.Placed -= OnPlaced; }

    // 검 회전과 무관한 리그 루트 아래에 두고, 장착할 때 결합점으로 옮긴다.
    ParticleSystem Spawn(ParticleSystem prefab)
    {
        if (prefab == null) return null;
        var ps = Instantiate(prefab, assembly ? assembly.transform.parent.parent : transform);
        PartVisuals.SetLayer(ps.gameObject, assembly ? assembly.gameObject.layer : gameObject.layer);
        return ps;
    }

    // 카메라를 향한 시선을 따라 당긴다: 화면상 위치는 같고, 깊이만 앞으로.
    static Vector3 Lift(Vector3 p, Vector3 eye, float d) => p + (eye - p).normalized * d;

    void OnPlaced(PartDefinition part)
    {
        var hit = placement.LastPlacedHit;
        if (part == null || !assembly.TryGetSocketPose(hit.host, hit.index, out var pose)) return;
        Play(part, pose, view.PreviewCamera.transform.position);
    }

    /// <summary>부착이 확정된 소켓(월드 포즈)에서 한 번 재생한다. eye = 보는 카메라 위치.</summary>
    public void Play(PartDefinition part, Pose pose, Vector3 eye)
    {
        var fx = part.sparkle ? _gem : _metal;
        if (fx == null) return;
        if (fx == _gem)
            for (int i = _gemFirst; i < _gemParts.Length; i++)
            {
                var c = tintGemBySparkleColor ? _gemBase[i] * part.sparkleColor : _gemBase[i];
                c.a = _gemBase[i].a;
                var main = _gemParts[i].main; main.startColor = c;
            }
        fx.transform.SetPositionAndRotation(Lift(pose.position, eye, burstLift), pose.rotation);
        fx.Clear(true);
        fx.Play(true);
    }
}
