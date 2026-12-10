using UnityEngine;

/// <summary>
/// 파츠 부착 이펙트: 장착 미리보기 중인 소켓에 은은한 빛(루프), 장착 확정 순간 섬광+불티(1회).
/// 색·밝기·개수·지속 시간은 프리팹의 Particle System에서 조절한다. 코드는 부착 상태/이벤트를 재생에 연결만 한다.
/// </summary>
[DefaultExecutionOrder(1000)]   // SwordPreviewView가 검을 돌린 뒤 소켓 위치를 읽는다
public class AttachFx : MonoBehaviour
{
    [SerializeField] PartPlacementController placement;
    [SerializeField] SwordAssembly assembly;
    [SerializeField] ParticleSystem socketGlowPrefab;   // 부착 가능 표시(루프)
    [SerializeField] ParticleSystem metalBurstPrefab;   // 가드·손잡이: 금빛 섬광+불티
    [SerializeField] ParticleSystem gemBurstPrefab;     // 보석: 흰색 기반, 보석 색을 곱한다
    [Tooltip("보석 효과 색에 PartDefinition.sparkleColor를 곱한다")]
    [SerializeField] bool tintGemBySparkleColor = true;

    ParticleSystem _glow, _metal, _gem;
    ParticleSystem[] _gemParts;
    Color[] _gemBase;       // 프리팹 원래 색(매번 곱해 누적되지 않게)

    void Awake()
    {
        _glow = Spawn(socketGlowPrefab);
        _metal = Spawn(metalBurstPrefab);
        _gem = Spawn(gemBurstPrefab);
        if (_glow) _glow.gameObject.SetActive(false);
        if (_gem)
        {
            _gemParts = _gem.GetComponentsInChildren<ParticleSystem>(true);
            _gemBase = new Color[_gemParts.Length];
            for (int i = 0; i < _gemParts.Length; i++) _gemBase[i] = _gemParts[i].main.startColor.color;
        }
    }

    void OnEnable() { placement.Placed += OnPlaced; }
    void OnDisable() { placement.Placed -= OnPlaced; if (_glow) _glow.gameObject.SetActive(false); }

    // 검 회전과 무관한 리그 루트 아래에 두고, 위치만 매 프레임 실제 소켓에 맞춘다.
    ParticleSystem Spawn(ParticleSystem prefab)
    {
        if (prefab == null) return null;
        var ps = Instantiate(prefab, assembly.transform.parent.parent);
        PartVisuals.SetLayer(ps.gameObject, assembly.gameObject.layer);
        return ps;
    }

    void LateUpdate()
    {
        if (_glow == null) return;
        var hit = placement.PreviewHit;
        Pose pose = default;
        bool show = placement.IsPreviewingSocket && assembly.TryGetSocketPose(hit.host, hit.index, out pose);
        if (show) _glow.transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (_glow.gameObject.activeSelf != show) _glow.gameObject.SetActive(show);
    }

    void OnPlaced(PartDefinition part)
    {
        var hit = placement.LastPlacedHit;
        if (part == null || !assembly.TryGetSocketPose(hit.host, hit.index, out var pose)) return;
        var fx = part.sparkle ? _gem : _metal;
        if (fx == null) return;
        if (fx == _gem)
            for (int i = 0; i < _gemParts.Length; i++)
            {
                var c = tintGemBySparkleColor ? _gemBase[i] * part.sparkleColor : _gemBase[i];
                c.a = _gemBase[i].a;
                var main = _gemParts[i].main; main.startColor = c;
            }
        fx.transform.SetPositionAndRotation(pose.position, pose.rotation);
        fx.Clear(true);
        fx.Play(true);
    }
}
