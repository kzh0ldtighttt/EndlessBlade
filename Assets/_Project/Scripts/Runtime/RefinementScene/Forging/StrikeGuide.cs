using UnityEngine;

/// <summary>성형 위치 표시: 다음 타격이 원석을 펴는 지점(칼끝 → 몸통으로 이동)에 표시를 띄우고, 탭한 점이 그 근처인지 판정한다.
/// 표시는 원석의 자식이라 진동을 따라가며, 형태가 바뀌는 동안은 숨긴다.</summary>
public class StrikeGuide : MonoBehaviour
{
    [SerializeField] OreView ore;
    [Tooltip("표시 오브젝트(원석의 자식, 콜라이더 없음)")]
    [SerializeField] Transform marker;
    [Tooltip("표시에서 이 거리(m) 안을 탭해야 타격")]
    [SerializeField, Min(0.01f)] float acceptRadius = 0.07f;
    [SerializeField, Min(0f)] float pulseSpeed = 5f;
    [SerializeField, Range(0f, 0.6f)] float pulseAmount = 0.25f;

    Vector3 _baseScale;
    float _progress = -1f;

    /// <summary>타격할 점(원석 로컬, 윗면).</summary>
    public Vector3 StrikeLocal { get; private set; }

    void Awake()
    {
        _baseScale = marker.localScale;
        marker.gameObject.SetActive(false);
    }

    /// <summary>progress(다음 타격의 진행도) 지점에 표시. 같은 값이면 다시 계산하지 않는다.</summary>
    public void Show(float progress)
    {
        if (ore.IsMorphing) { Hide(); return; }
        if (marker.gameObject.activeSelf && progress == _progress) return;
        _progress = progress;
        StrikeLocal = ore.transform.InverseTransformPoint(ore.SurfacePoint(ore.FrontLocal(progress)));
        marker.localPosition = StrikeLocal + Vector3.up * 0.002f;
        marker.gameObject.SetActive(true);
    }

    public void Hide() => marker.gameObject.SetActive(false);

    public bool Accepts(Vector3 worldPoint) =>
        marker.gameObject.activeSelf && (worldPoint - ore.transform.TransformPoint(StrikeLocal)).sqrMagnitude <= acceptRadius * acceptRadius;

    void Update()
    {
        if (!marker.gameObject.activeSelf) return;
        marker.localScale = _baseScale * (1f + pulseAmount * Mathf.Sin(Time.time * pulseSpeed));
    }
}
