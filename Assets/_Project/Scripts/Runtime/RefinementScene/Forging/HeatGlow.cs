using UnityEngine;

/// <summary>열량(0~1)만큼 렌더러를 새빨갛게 물들이고 빛나게 한다(MaterialPropertyBlock, 머티리얼 원본은 그대로).
/// 셰이더마다 속성 이름이 달라 렌더러별로 지정한다(URP Lit = _BaseColor/_EmissionColor, glTF = baseColorFactor/emissiveFactor).
/// 원래 색은 처음 칠할 때 렌더러의 PropertyBlock(파츠 색 톤 등) → 없으면 머티리얼 색에서 읽는다.
/// 열색·발광(열량), 담금질 강철색(냉각 진행도)을 여기 한 곳에서 합쳐 같은 블록에 쓴다(서로 덮어쓰지 않음). 공유 재질 에셋은 바꾸지 않는다.
/// 연마 광택은 위치마다 달라 GrindGloss가 같은 블록의 metallicRoughness 텍스처로 칠하고, 그동안(GlossMapped) 완성 칼날의 금속성 계수는 연마 끝 값으로 둔다.</summary>
public class HeatGlow : MonoBehaviour
{
    [System.Serializable]
    public struct Target
    {
        public Renderer renderer;
        public string colorProperty;
        public string emissionProperty;
    }

    [SerializeField] Target[] targets;
    [Tooltip("열량(0~1)별 가열색. 강철 가열색 차트(Wikipedia 'Red heat') 기준: 어두운 빨강 → 체리 레드 → 주황 → 최고 가열에서 노랑")]
    [SerializeField] Gradient heatColor = DefaultHeatColor();
    [Tooltip("표면 색이 가열색으로 덮이는 최대 비율(열량 1일 때). 낮을수록 원래 표면 디테일이 남는다")]
    [SerializeField, Range(0f, 1f)] float tintStrength = 0.45f;
    [Tooltip("가장 뜨거울 때 발광 세기(가열색 × 열량에 곱함, 어두워지는 건 가열색 키가 맡음). 너무 크면 하얗게 날아가 표면 디테일이 묻힘(모바일 LDR)")]
    [SerializeField, Min(0f)] float emissionIntensity = 0.85f;
    [Tooltip("원석의 색. 타격 진행도에 따라 칼날 재질의 원래 색으로 정돈된다")]
    [SerializeField, ColorUsage(false, true)] Color oreTint = new Color(0.43f, 0.36f, 0.30f);   // 1 넘으면 원석 텍스처를 밝힘
    [Tooltip("원석일 때 거칠기(1 = 무광). 낮추면 작업대·도구 위에서 광택으로 구분됨")]
    [SerializeField, Range(0f, 1f)] float oreRoughness = 1f;
    [Tooltip("원석 모델의 금속성·거칠기 텍스처(광맥)를 원석일 때 쓸지. 은·금처럼 광맥이 금속으로 빛나는 광석만 켠다")]
    [SerializeField] bool oreMetalMap;
    [Tooltip("이 광석으로 만든 칼날의 색조(흰색 = 원래 강철색). 타격 진행도만큼 입혀지고, 담금질 뒤 색은 quenchColor가 이어 받음")]
    [SerializeField] Color bladeTint = Color.white;
    [Header("담금질·연마")]
    [Tooltip("담금질 1회를 마친 표면색(재료별: 구리 = 붉은 구릿빛, 은 = 은빛, 금 = 금빛). 첫 담금질 동안 칼날 색에서 옮겨 감")]
    [SerializeField] Color quenchColor = new Color(0.52f, 0.53f, 0.55f);
    [Tooltip("담금질을 끝까지(마지막 회차) 마친 표면색. 회차마다 quenchColor에서 이 색으로 옮겨 가 밝고 선명해짐")]
    [SerializeField, ColorUsage(false, true)] Color temperColor = new Color(0.8f, 0.82f, 0.86f);
    [Tooltip("담금질 뒤 거칠기(1 = 무광). 은은한 반사")]
    [SerializeField, Range(0f, 1f)] float quenchRoughness = 0.55f;
    [SerializeField, Range(0f, 1f)] float quenchMetallic = 0.7f;
    [Tooltip("담금질 횟수(1회부터)별 quenchColor → temperColor 비율. 색만 바꾸고 거칠기·금속성(연마 광택)은 건드리지 않음")]
    [SerializeField] float[] temperSteps = { 0f, 0.5f, 1f };
    [Tooltip("연마 목표 거칠기. 연마율 100%에서 담금질 값과의 차이에 polishStrength를 곱한 만큼만 다가감. 낮을수록 조명 반사가 선명")]
    [SerializeField, Range(0f, 1f)] float polishRoughness = 0.12f;
    [SerializeField, Range(0f, 1f)] float polishMetallic = 0.9f;
    [Tooltip("연마로 바뀌는 거칠기·금속성 변화량의 비율(0 = 담금질 직후 그대로, 1 = 위 목표 값까지)")]
    [SerializeField, Range(0f, 1f)] float polishStrength = 0.5f;

    static readonly int Roughness = Shader.PropertyToID("roughnessFactor");
    static readonly int Metallic = Shader.PropertyToID("metallicFactor");
    static readonly int NormalScale = Shader.PropertyToID("normalTexture_scale");
    static readonly int MetalRoughTexture = Shader.PropertyToID("metallicRoughnessTexture");

    MaterialPropertyBlock _block;
    Color[] _base;
    Vector3[] _finish;
    int[] _colorId, _emissionId;
    float _heat = -1f, _progress = -1f, _oreAlpha = 1f, _level, _drawnLevel = -1f;
    int _finishedIndex = -1, _oreIndex = -1;
    Renderer _oreRenderer;
    Texture _oreOrm;
    bool _glossMapped, _drawnGloss;
    Color _pulse, _drawnPulse;

    /// <summary>연마 0%(담금질 직후)·100% 때 거칠기와 금속성(위치별 광택 텍스처의 기준).</summary>
    public float QuenchRoughness => quenchRoughness;
    public float PolishRoughness => Mathf.Lerp(quenchRoughness, polishRoughness, polishStrength);
    public float QuenchMetallic => quenchMetallic;
    public float PolishMetallic => Mathf.Lerp(quenchMetallic, polishMetallic, polishStrength);
    /// <summary>원석 모델의 광맥 금속성·거칠기 맵을 쓰는 광석(은·금).</summary>
    public bool UsesOreMetal => oreMetalMap;
    public Renderer FinishedRenderer => _finishedIndex >= 0 ? targets[_finishedIndex].renderer : null;

    /// <summary>완성 칼날 광택을 위치별 텍스처가 맡음: 금속성 계수 = 연마 끝 값(텍스처가 덜 갈린 곳을 낮춤), 거칠기 계수 = 담금질 값(텍스처가 갈린 곳을 낮춤).</summary>
    public void SetGlossMapped(bool mapped) => _glossMapped = mapped;

    // 출처: Wikipedia "Red heat"의 Chapman 표(Workshop Technology, 1972) — 어두운 빨강 705~814°C, 체리 815~870, 밝은 체리 871~981, 주황 982~1092, 노랑 1093~1258.
    // 열량 0 ≈ 600°C, 0.25 ≈ 800, 0.5 ≈ 900, 0.75 ≈ 1000, 1 ≈ 1100°C(노랑, 흰빛 직전)로 잡았다.
    static Gradient DefaultHeatColor()
    {
        var g = new Gradient();
        g.SetKeys(new[]
        {
            new GradientColorKey(new Color(0.30f, 0.02f, 0.01f), 0f),     // 어두운 빨강(~600°C)
            new GradientColorKey(new Color(0.62f, 0.05f, 0.02f), 0.25f),  // 어두운 체리 레드(~800°C)
            new GradientColorKey(new Color(0.90f, 0.15f, 0.03f), 0.5f),   // 체리 레드(~900°C)
            new GradientColorKey(new Color(1.00f, 0.45f, 0.05f), 0.75f),  // 주황(~1000°C)
            new GradientColorKey(new Color(0.95f, 0.95f, 0.08f), 1f),     // 노랑(~1100°C, 화면에서 hue 약 50)
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    public void AddFinishedRenderer(Renderer renderer)
    {
        var target = targets[0];
        target.renderer = renderer;
        System.Array.Resize(ref targets, targets.Length + 1);
        targets[targets.Length - 1] = target;
        _finishedIndex = targets.Length - 1;
    }

    void Init()
    {
        _block = new MaterialPropertyBlock();
        _base = new Color[targets.Length];
        _finish = new Vector3[targets.Length];
        _colorId = new int[targets.Length];
        _emissionId = new int[targets.Length];
        for (int i = 0; i < targets.Length; i++)
        {
            _colorId[i] = Shader.PropertyToID(targets[i].colorProperty);
            _emissionId[i] = Shader.PropertyToID(targets[i].emissionProperty);
            var r = targets[i].renderer;
            r.GetPropertyBlock(_block);
            var mat = r.sharedMaterial;
            _base[i] = _block.HasColor(_colorId[i]) ? _block.GetColor(_colorId[i]) : mat.HasProperty(_colorId[i]) ? mat.GetColor(_colorId[i]) : Color.white;
            _finish[i] = new Vector3(ReadFloat(mat, Roughness, 1f), ReadFloat(mat, Metallic, 0f), ReadFloat(mat, NormalScale, 1f));
            if (r == _oreRenderer) _oreIndex = i;
        }
    }

    /// <summary>도안을 바꾼 뒤(OreView.Bind → ApplyGloss) 새 칼날의 색·거칠기·금속성을 다시 읽고 바로 다시 칠한다. 노멀 강도는 블록에 줄어든 값이 들어 있어 유지.</summary>
    public void Rebind()
    {
        float progress = _progress;
        _progress = -1f;
        if (_block == null) return;
        for (int i = 0; i < targets.Length; i++)
        {
            var r = targets[i].renderer;
            r.GetPropertyBlock(_block);
            var mat = r.sharedMaterial;
            _base[i] = _block.HasColor(_colorId[i]) ? _block.GetColor(_colorId[i]) : mat.HasProperty(_colorId[i]) ? mat.GetColor(_colorId[i]) : Color.white;
            _finish[i] = new Vector3(ReadFloat(mat, Roughness, 1f), ReadFloat(mat, Metallic, 0f), _finish[i].z);
        }
        if (progress >= 0f) SetSurface(_heat, progress, _oreAlpha);   // 같은 프레임에 다시 칠해 칼날 색이 한 프레임 비치지 않게
    }

    float ReadFloat(Material mat, int id, float fallback)
        => _block.HasFloat(id) ? _block.GetFloat(id) : mat.HasProperty(id) ? mat.GetFloat(id) : fallback;

    /// <summary>담금질 단계(ForgingSession.TemperLevel: 마친 횟수 + 지금 기름 속 냉각 진행도). 다음 SetSurface에서 반영.</summary>
    public void SetFinish(float level) => _level = Mathf.Max(0f, level);

    /// <summary>원석 렌더러와 그 모델의 금속성·거칠기 텍스처(oreMetalMap이 켜진 광석만 쓴다).</summary>
    public void SetOreMetal(Renderer rock, Texture orm)
    {
        _oreRenderer = rock;
        _oreOrm = oreMetalMap ? orm : null;
    }

    /// <summary>담금질한 표면색: 1회 = quenchColor, 이후 회차 사이는 temperSteps를 이어 보간(기름 속에서 점차 다음 회차 색으로).</summary>
    Color Cooled
    {
        get
        {
            if (temperSteps.Length == 0 || _level <= 1f) return quenchColor;
            float x = Mathf.Min(_level - 1f, temperSteps.Length - 1);
            int i = (int)x;
            float t = Mathf.Lerp(temperSteps[i], temperSteps[Mathf.Min(i + 1, temperSteps.Length - 1)], x - i);
            return Color.Lerp(quenchColor, temperColor, t);
        }
    }

    /// <summary>열색 발광 위에 잠깐 더하는 빛(검정 = 없음). 다음 SetSurface에서 반영되고, 검정으로 돌리면 원래 열색만 남는다.</summary>
    public void SetPulse(Color light) => _pulse = light;

    /// <summary>oreAlpha = 원석(완성 칼날이 아닌 대상)의 불투명도. 형태가 완성되면 원석이 사라지고 칼날이 드러난다.</summary>
    public void SetSurface(float heat, float progress, float oreAlpha = 1f)
    {
        if (progress == _progress && oreAlpha == _oreAlpha && _level == _drawnLevel && _glossMapped == _drawnGloss && _pulse == _drawnPulse
            && (heat == _heat || (heat > 0f && Mathf.Abs(heat - _heat) < 0.002f))) return;
        _drawnLevel = _level;
        _drawnGloss = _glossMapped;
        _drawnPulse = _pulse;
        float quench = Mathf.Clamp01(_level);   // 첫 담금질 냉각 진행도(질감: 거칠기·금속성)
        var cooled = Cooled;
        if (_block == null) Init();   // 모든 Awake(파츠 색 톤 적용) 뒤에 원래 색을 읽도록 처음 칠할 때
        _heat = heat;
        _progress = progress;
        _oreAlpha = oreAlpha;
        var glowColor = heatColor.Evaluate(heat);
        for (int i = 0; i < targets.Length; i++)
        {
            var r = targets[i].renderer;
            r.GetPropertyBlock(_block);
            // 원석 텍스처 색(oreTint) → 재료 색조를 입힌 칼날 색(진행도) → 기름에 식은 재료별 표면색(냉각 진행도, 담금질할수록 밝게)
            var surface = Color.Lerp(Color.Lerp(oreTint, _base[i] * bladeTint, progress), cooled, quench);
            surface.a = 1f;
            var c = Color.Lerp(surface, glowColor, heat * tintStrength);
            c.a = i == _finishedIndex ? 1f : oreAlpha;
            _block.SetColor(_colorId[i], c);
            _block.SetColor(_emissionId[i], glowColor * (emissionIntensity * heat) + _pulse);
            bool oreMap = i == _oreIndex && _oreOrm;   // 광맥: 텍스처가 금속성·거칠기를 정하고(계수 1) 진행도만큼 칼날 값으로
            float rough = Mathf.Lerp(Mathf.Lerp(oreMap ? 1f : oreRoughness, _finish[i].x, progress), quenchRoughness, quench);
            float metal = Mathf.Lerp(Mathf.Lerp(oreMap ? 1f : 0f, _finish[i].y, progress), quenchMetallic, quench);
            if (oreMap) _block.SetTexture(MetalRoughTexture, _oreOrm);
            _block.SetFloat(Roughness, rough);
            _block.SetFloat(Metallic, _glossMapped && i == _finishedIndex ? PolishMetallic : metal);
            _block.SetFloat(NormalScale, Mathf.Lerp(_finish[i].z * 0.15f, _finish[i].z, progress));
            r.SetPropertyBlock(_block);
        }
    }
}
