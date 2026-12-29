using UnityEngine;

/// <summary>같은 오브젝트의 Light 밝기를 불빛처럼 불규칙하게 흔든다(펄린 노이즈). 플레이 중에만 동작, 값은 플레이 중에도 바로 반영.</summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("가장 밝을 때 밝기 (플레이 중엔 Light Intensity 대신 이 값이 쓰인다)")]
    [SerializeField, Min(0f)] float intensity = 1f;
    [Tooltip("가장 어두울 때 밝기 배율 (위 밝기 기준)")]
    [SerializeField, Range(0f, 1f)] float minScale = 0.6f;
    [Tooltip("밝기가 한 번 출렁이는 평균 시간(초). 클수록 느리다")]
    [SerializeField, Min(0.05f)] float period = 0.67f;

    /// <summary>불 세기에 따른 밝기 배율(1 = 그대로, 0 = 꺼짐).</summary>
    public float Scale { get; set; } = 1f;
    /// <summary>불빛 색.</summary>
    public Color Tint { set => _light.color = value; }

    Light _light;
    float _seed, _t;

    void Awake() { _light = GetComponent<Light>(); _seed = Random.value * 100f; }
    void OnDisable() { if (_light) _light.intensity = intensity; }

    void Update()
    {
        _t += Time.deltaTime / period; // 누적이라 플레이 중 주기를 바꿔도 밝기가 튀지 않음
        _light.intensity = intensity * Scale * Mathf.Lerp(minScale, 1f, Mathf.PerlinNoise(_seed, _t));
    }
}
