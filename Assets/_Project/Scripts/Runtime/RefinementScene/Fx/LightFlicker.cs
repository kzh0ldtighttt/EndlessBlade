using UnityEngine;

/// <summary>같은 오브젝트의 Light 밝기를 불빛처럼 불규칙하게 흔든다(펄린 노이즈). 플레이 중에만 동작.</summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("가장 어두울 때 밝기 배율 (인스펙터 Intensity 기준)")]
    [SerializeField, Range(0f, 1f)] float minScale = 0.6f;
    [Tooltip("흔들리는 빠르기")]
    [SerializeField, Min(0.1f)] float speed = 6f;

    Light _light;
    float _base, _seed;

    void Awake() { _light = GetComponent<Light>(); _base = _light.intensity; _seed = Random.value * 100f; }
    void OnDisable() { if (_light) _light.intensity = _base; }

    void Update() => _light.intensity = _base * Mathf.Lerp(minScale, 1f, Mathf.PerlinNoise(_seed, Time.time * speed));
}
