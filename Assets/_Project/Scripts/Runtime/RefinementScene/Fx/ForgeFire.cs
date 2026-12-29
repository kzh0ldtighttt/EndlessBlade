using System;
using UnityEngine;

/// <summary>남은 연료(ForgeFuel)를 불로 보인다: 불꽃 입자의 양·크기·색, 불빛의 밝기·색, 불 소리. 연료가 바닥나면 작은 불똥까지 모두 꺼지고 다시 넣으면 살아난다. 화구 안 장작은 ForgeLogs.</summary>
public class ForgeFire : MonoBehaviour
{
    [Serializable]
    public struct Look
    {
        [Tooltip("불꽃 색")]
        public Color flame;
        [Tooltip("불꽃 밝기. 크면 가운데부터 하얗게 날아감")]
        [Min(0f)] public float brightness;
        [Tooltip("주변을 비추는 불빛 색")]
        public Color light;

        public static Look Lerp(in Look a, in Look b, float t) =>
            new Look { flame = Color.Lerp(a.flame, b.flame, t), brightness = Mathf.Lerp(a.brightness, b.brightness, t), light = Color.Lerp(a.light, b.light, t) };
    }

    [SerializeField] ForgeFuel fuel;
    [Tooltip("불꽃 입자 묶음(자식까지)")]
    [SerializeField] ParticleSystem flames;
    [Tooltip("불이 가장 약할 때의 불꽃 크기 배율(가장 셀 때 = 1)")]
    [SerializeField, Range(0.1f, 1f)] float weakSize = 0.45f;
    [SerializeField] LightFlicker glow;
    [Tooltip("장작이 거의 없을 때(어두운 적색)")]
    [SerializeField] Look ember = new Look { flame = new Color(0.75f, 0.1f, 0.03f), brightness = 2f, light = new Color(1f, 0.2f, 0.05f) };
    [Tooltip("절반일 때(주황색)")]
    [SerializeField] Look blaze = new Look { flame = new Color(1f, 0.5f, 0.1f), brightness = 4f, light = new Color(1f, 0.5f, 0.18f) };
    [Tooltip("가득일 때(황백색)")]
    [SerializeField] Look white = new Look { flame = new Color(1f, 0.85f, 0.38f), brightness = 5f, light = new Color(1f, 0.78f, 0.48f) };
    [Tooltip("불 소리")]
    [SerializeField] AudioSource sound;
    [Tooltip("불이 가장 셀 때 소리 크기")]
    [SerializeField, Range(0f, 1f)] float soundVolume = 1f;
    [Tooltip("소리가 속한 효과음 묶음(환경설정 볼륨)")]
    [SerializeField] SfxVolume sfx;
    [Tooltip("장작을 넣거나 다 탔을 때 불꽃의 세기와 색이 바뀌는 빠르기(1초에 바뀌는 양)")]
    [SerializeField, Min(0.1f)] float fade = 0.8f;

    static readonly int Tint = Shader.PropertyToID("_Color"), Emission = Shader.PropertyToID("_EmissionIntensity");
    ParticleSystem[] _systems;
    ParticleSystemRenderer[] _renderers;   // 색을 바꿀 불꽃(그 재질이 아니면 null)
    float[] _rates, _sizes, _gains;        // _gains: 불꽃마다 밝기 비율(첫 불꽃 = 1)
    bool[] _emits;     // 원래 뿜는 입자
    bool[] _lights;    // 주변을 비추는 입자(보이는 재질은 없고 조명만 냄)
    MaterialPropertyBlock _look;
    float _heat, _shownHeat = -1f, _shown = -1f;

    /// <summary>지금 보이는 불 세기(0 = 꺼짐, 1 = 가장 셈).</summary>
    public float Level { get; private set; }

    void Awake()
    {
        _systems = flames.GetComponentsInChildren<ParticleSystem>(true);
        _renderers = new ParticleSystemRenderer[_systems.Length];
        _rates = new float[_systems.Length];
        _sizes = new float[_systems.Length];
        _gains = new float[_systems.Length];
        _emits = new bool[_systems.Length];
        _lights = new bool[_systems.Length];
        _look = new MaterialPropertyBlock();
        float first = 0f;
        for (int i = 0; i < _systems.Length; i++)
        {
            _emits[i] = _systems[i].emission.enabled;
            _rates[i] = _systems[i].emission.rateOverTimeMultiplier;
            _sizes[i] = _systems[i].main.startSizeMultiplier;
            _lights[i] = _systems[i].lights.enabled;
            if (_lights[i]) FireColors.Neutralize(_systems[i]);
            var r = _systems[i].GetComponent<ParticleSystemRenderer>();
            var material = r.sharedMaterial;
            if (_lights[i] || !material || !material.HasProperty(Emission) || !_systems[i].colorOverLifetime.enabled) continue;
            _renderers[i] = r;
            _gains[i] = material.GetFloat(Emission);
            if (first == 0f) first = _gains[i];
            _gains[i] /= first;
            FireColors.Neutralize(_systems[i]);
        }
    }

    void Start()   // 연료를 채운(Awake) 뒤
    {
        Level = fuel.State.Flame;
        _heat = fuel.State.Fill01;
    }

    void Update()
    {
        Level = Mathf.MoveTowards(Level, fuel.State.Flame, fade * Time.deltaTime);
        _heat = Mathf.MoveTowards(_heat, fuel.State.Fill01, fade * Time.deltaTime);
        sound.volume = soundVolume * sfx.Volume * Level;   // SfxVolume이 정한 값을 불 세기에 맞춰 다시 정함
        glow.Scale = Level;
        if (Mathf.Abs(_heat - _shownHeat) >= 0.002f) Paint(_shownHeat = _heat);
        if (Mathf.Abs(Level - _shown) < 0.005f && (Level > 0f) == (_shown > 0f)) return;
        _shown = Level;
        float size = Mathf.Lerp(weakSize, 1f, Level);
        for (int i = 0; i < _systems.Length; i++)
        {
            var emission = _systems[i].emission;
            emission.enabled = _emits[i] && Level > 0f;   // 한꺼번에 뿜는 불똥(burst)은 양을 0으로 해도 계속 나옴
            emission.rateOverTimeMultiplier = _rates[i] * Level;
            var main = _systems[i].main;
            main.startSizeMultiplier = _sizes[i] * size;
        }
        if (Level <= 0f) flames.Clear(true);   // 떠 있던 불똥도 남기지 않음
    }

    /// <summary>남은 연료 비율에 맞는 색을 불꽃과 불빛에 함께 준다.</summary>
    void Paint(float heat)
    {
        var look = heat < 0.5f ? Look.Lerp(ember, blaze, heat * 2f) : Look.Lerp(blaze, white, heat * 2f - 1f);
        glow.Tint = look.light;
        for (int i = 0; i < _systems.Length; i++)
        {
            if (_lights[i])
            {
                var main = _systems[i].main;
                var light = look.light;
                light.a = main.startColor.color.a;
                main.startColor = light;
            }
            if (!_renderers[i]) continue;
            _look.SetColor(Tint, look.flame);
            _look.SetFloat(Emission, look.brightness * _gains[i]);
            _renderers[i].SetPropertyBlock(_look);
        }
    }
}
