using UnityEngine;

/// <summary>성형 위치 표시: 다음 타격이 원석을 펴는 지점(칼끝 → 몸통으로 이동)에 표시를 띄우고, 뜬 뒤 bonusSeconds 안에 그 근처를 누르면 보너스로 판정한다.
/// 표시는 지금 형태의 표면 경사에 맞춰 기울이고 둘레 돌기 위로 띄우지만, 보너스 판정은 띄우기 전의 실제 표면 점으로 한다.
/// 표시는 solidSeconds 동안 그대로 보이다가 bonusSeconds까지 서서히 사라진다(사라지는 동안에도 보너스 유효). 원석의 자식이라 진동을 따라가며, 형태가 바뀌는 동안은 숨긴다.</summary>
public class StrikeGuide : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Tooltip("작업대의 광석들(표시는 지금 광석에 붙임)")]
    [SerializeField] OreSet ores;
    [Tooltip("표시 오브젝트(원석의 자식, 콜라이더 없음, 반투명 재질)")]
    [SerializeField] Transform marker;
    [Tooltip("표시에서 이 거리(m) 안을 눌러야 보너스(원석일 때)")]
    [SerializeField, Min(0.01f)] float acceptRadius = 0.05f;
    [Tooltip("재료가 최종 길이까지 펴지는 동안 서서히 커지는 배율: 보이는 원, 판정 거리")]
    [SerializeField, Min(1f)] float markerGrowth = 1.3f, acceptGrowth = 1.5f;
    [Tooltip("표시가 새로 뜬 뒤 보너스를 받는 시간(초). 이때 표시가 완전히 사라진다")]
    [SerializeField, Min(0f)] float bonusSeconds = 1f;
    [Tooltip("표시가 완전히 보이는 시간(초). 그 뒤 bonusSeconds까지 서서히 사라짐")]
    [SerializeField, Min(0f)] float solidSeconds = 0.7f;
    [Tooltip("표시를 둘레의 가장 높은 돌기보다 띄울 높이(m)")]
    [SerializeField, Min(0f)] float margin = 0.003f;
    [Tooltip("표시가 표면 경사를 따라 기우는 최대 각도(도)")]
    [SerializeField, Range(0f, 60f)] float maxTilt = 35f;
    [SerializeField, Min(0f)] float pulseSpeed = 5f;
    [SerializeField, Range(0f, 0.6f)] float pulseAmount = 0.25f;

    Vector3 _baseScale, _size;
    float _progress = -1f, _shownAt, _accept;
    OreView _on;   // 표시를 붙인 광석
    Vector3 _local;   // 표시한 점(원석 로컬, 윗면)
    BonusWindow _bonus;
    Renderer _renderer;
    MaterialPropertyBlock _block;
    Color _color;
    OreView ore => ores.Current;

    void Awake()
    {
        _baseScale = marker.localScale;
        _renderer = marker.GetComponentInChildren<Renderer>(true);
        _block = new MaterialPropertyBlock();
        _color = _renderer ? _renderer.sharedMaterial.GetColor(BaseColorId) : Color.white;
        marker.gameObject.SetActive(false);
    }

    /// <summary>progress(다음 타격의 진행도) 지점에 표시. 같은 값이면 다시 띄우지 않는다(시간이 지나 사라진 뒤에도).</summary>
    public void Show(float progress)
    {
        if (ore.IsMorphing) { Hide(); return; }
        if (progress == _progress && _on == ore) return;
        _progress = progress;
        _on = ore;
        if (marker.parent != ore.transform) marker.SetParent(ore.transform, false);   // 광석을 바꾸면 표시도 옮겨 붙임
        _local = ore.transform.InverseTransformPoint(ore.SurfacePoint(ore.FrontLocal(progress)));
        float spread = Mathf.Clamp01(progress), size = Mathf.Lerp(1f, markerGrowth, spread);   // 1 = 최종 길이
        _accept = acceptRadius * Mathf.Lerp(1f, acceptGrowth, spread);
        _size = Vector3.Scale(_baseScale, new Vector3(size, 1f, size));
        var pose = ore.PatchOver(_local, Mathf.Max(_size.x, _size.z) * 0.5f * (1f + pulseAmount), maxTilt, margin);   // 가장 커졌을 때 반지름 기준
        marker.localPosition = pose.position;
        marker.localRotation = pose.rotation;
        marker.gameObject.SetActive(true);
        _shownAt = Time.time;
        SetAlpha(1f);
        _bonus.Open(_shownAt);
    }

    public void Hide()
    {
        _progress = -1f;
        marker.gameObject.SetActive(false);
    }

    /// <summary>지금 누른 점이 표시 근처이고 제한 시간 안이면 true(표시마다 한 번).</summary>
    public bool ClaimBonus(Vector3 worldPoint) =>
        _progress >= 0f && (worldPoint - ore.transform.TransformPoint(_local)).sqrMagnitude <= _accept * _accept
        && _bonus.Claim(Time.time, bonusSeconds);

    void Update()
    {
        if (!marker.gameObject.activeSelf) return;
        float age = Time.time - _shownAt;
        if (age >= bonusSeconds) { marker.gameObject.SetActive(false); return; }   // 시간이 지나면 사라짐(같은 진행도로는 다시 안 뜸)
        SetAlpha(age <= solidSeconds ? 1f : 1f - (age - solidSeconds) / Mathf.Max(0.01f, bonusSeconds - solidSeconds));
        marker.localScale = _size * (1f + pulseAmount * Mathf.Sin(Time.time * pulseSpeed));
    }

    void SetAlpha(float alpha)
    {
        if (!_renderer) return;
        var c = _color;
        c.a *= alpha;
        _block.SetColor(BaseColorId, c);
        _renderer.SetPropertyBlock(_block);
    }
}
