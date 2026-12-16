using UnityEngine;

/// <summary>성형 위치 표시: 다음 타격이 원석을 펴는 지점(칼끝 → 몸통으로 이동)에 표시를 띄우고, 뜬 뒤 bonusSeconds 안에 그 근처를 누르면 보너스로 판정한다.
/// 표시는 원석의 자식이라 진동을 따라가며, 형태가 바뀌는 동안은 숨긴다.</summary>
public class StrikeGuide : MonoBehaviour
{
    [SerializeField] OreView ore;
    [Tooltip("표시 오브젝트(원석의 자식, 콜라이더 없음)")]
    [SerializeField] Transform marker;
    [Tooltip("표시에서 이 거리(m) 안을 눌러야 보너스")]
    [SerializeField, Min(0.01f)] float acceptRadius = 0.07f;
    [Tooltip("표시가 새로 뜬 뒤 보너스를 받는 시간(초)")]
    [SerializeField, Min(0f)] float bonusSeconds = 1f;
    [SerializeField, Min(0f)] float pulseSpeed = 5f;
    [SerializeField, Range(0f, 0.6f)] float pulseAmount = 0.25f;

    Vector3 _baseScale;
    float _progress = -1f;
    Vector3 _local;   // 표시한 점(원석 로컬, 윗면)
    BonusWindow _bonus;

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
        _local = ore.transform.InverseTransformPoint(ore.SurfacePoint(ore.FrontLocal(progress)));
        marker.localPosition = _local + Vector3.up * 0.002f;
        marker.gameObject.SetActive(true);
        _bonus.Open(Time.time);
    }

    public void Hide() => marker.gameObject.SetActive(false);

    /// <summary>지금 누른 점이 표시 근처이고 제한 시간 안이면 true(표시마다 한 번).</summary>
    public bool ClaimBonus(Vector3 worldPoint) =>
        marker.gameObject.activeSelf && (worldPoint - ore.transform.TransformPoint(_local)).sqrMagnitude <= acceptRadius * acceptRadius
        && _bonus.Claim(Time.time, bonusSeconds);

    void Update()
    {
        if (!marker.gameObject.activeSelf) return;
        marker.localScale = _baseScale * (1f + pulseAmount * Mathf.Sin(Time.time * pulseSpeed));
    }
}
