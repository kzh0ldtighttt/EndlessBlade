using UnityEngine;

/// <summary>같은 오브젝트의 Light 밝기를 인스펙터 Intensity(최대)에서 minScale 배까지 느리게 오르내린다. 플레이 중에만 동작.</summary>
[RequireComponent(typeof(Light))]
public class LightPulse : MonoBehaviour
{
    [Tooltip("가장 어두울 때 밝기 배율 (인스펙터 Intensity 기준)")]
    [SerializeField, Range(0f, 1f)] float minScale = 0.55f;
    [Tooltip("어두워졌다 다시 밝아지는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.1f)] float period = 3f;
    [Tooltip("0~1. 여러 조명이 같이 깜빡이지 않게 시작 위치를 어긋나게 한다")]
    [SerializeField, Range(0f, 1f)] float phase;

    Light _light;
    float _base;

    void Awake() { _light = GetComponent<Light>(); _base = _light.intensity; }
    void OnDisable() { if (_light) _light.intensity = _base; }

    void Update()
    {
        float wave = 0.5f + 0.5f * Mathf.Cos((Time.time / period + phase) * 2f * Mathf.PI);
        _light.intensity = _base * Mathf.Lerp(minScale, 1f, wave);
    }
}
