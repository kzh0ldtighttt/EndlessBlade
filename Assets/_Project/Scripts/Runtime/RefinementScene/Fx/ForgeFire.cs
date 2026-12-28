using UnityEngine;

/// <summary>남은 연료(ForgeFuel)를 화로 안 모습으로 보인다: 불꽃 입자의 양·크기, 불빛, 불 소리, 화구 안 장작 수. 연료가 바닥나면 모두 꺼지고 다시 넣으면 살아난다.</summary>
public class ForgeFire : MonoBehaviour
{
    [SerializeField] ForgeFuel fuel;
    [Tooltip("불꽃 입자 묶음(자식까지)")]
    [SerializeField] ParticleSystem flames;
    [Tooltip("불이 가장 약할 때의 불꽃 크기 배율(가장 셀 때 = 1)")]
    [SerializeField, Range(0.1f, 1f)] float weakSize = 0.45f;
    [SerializeField] LightFlicker glow;
    [Tooltip("불 소리")]
    [SerializeField] AudioSource sound;
    [Tooltip("불이 가장 셀 때 소리 크기")]
    [SerializeField, Range(0f, 1f)] float soundVolume = 1f;
    [Tooltip("소리가 속한 효과음 묶음(환경설정 볼륨)")]
    [SerializeField] SfxVolume sfx;
    [Tooltip("화구 안 장작(넣은 순서대로, 아래부터)")]
    [SerializeField] Transform[] logs;
    [Tooltip("다 타기 직전 장작의 크기 배율")]
    [SerializeField, Range(0.1f, 1f)] float burntSize = 0.5f;
    [Tooltip("장작을 넣거나 불이 꺼질 때 불꽃이 바뀌는 빠르기(1초에 바뀌는 세기)")]
    [SerializeField, Min(0.1f)] float fade = 0.8f;

    ParticleSystem[] _systems;
    float[] _rates, _sizes;
    Vector3[] _logSizes;
    float _level, _shown = -1f;

    void Awake()
    {
        _systems = flames.GetComponentsInChildren<ParticleSystem>(true);
        _rates = new float[_systems.Length];
        _sizes = new float[_systems.Length];
        for (int i = 0; i < _systems.Length; i++)
        {
            _rates[i] = _systems[i].emission.rateOverTimeMultiplier;
            _sizes[i] = _systems[i].main.startSizeMultiplier;
        }
        _logSizes = new Vector3[logs.Length];
        for (int i = 0; i < logs.Length; i++) _logSizes[i] = logs[i].localScale;
    }

    void Start() => _level = fuel.State.Flame;   // 연료를 채운(Awake) 뒤

    void Update()
    {
        _level = Mathf.MoveTowards(_level, fuel.State.Flame, fade * Time.deltaTime);
        sound.volume = soundVolume * sfx.Volume * _level;   // SfxVolume이 정한 값을 불 세기에 맞춰 다시 정함
        glow.Scale = _level;
        ShowLogs(fuel.State.Logs);
        if (Mathf.Abs(_level - _shown) < 0.005f && (_level > 0f) == (_shown > 0f)) return;
        _shown = _level;
        float size = Mathf.Lerp(weakSize, 1f, _level);
        for (int i = 0; i < _systems.Length; i++)
        {
            var emission = _systems[i].emission;
            emission.rateOverTimeMultiplier = _rates[i] * _level;
            var main = _systems[i].main;
            main.startSizeMultiplier = _sizes[i] * size;
        }
    }

    void ShowLogs(float left)
    {
        for (int i = 0; i < logs.Length; i++)
        {
            float part = Mathf.Clamp01(left - i);
            bool on = part > 0f;
            if (logs[i].gameObject.activeSelf != on) logs[i].gameObject.SetActive(on);
            if (on) logs[i].localScale = _logSizes[i] * Mathf.Lerp(burntSize, 1f, part);
        }
    }
}
