using UnityEngine;

/// <summary>열량(0~1)만큼 렌더러를 새빨갛게 물들이고 빛나게 한다(MaterialPropertyBlock, 머티리얼 원본은 그대로).
/// 셰이더마다 속성 이름이 달라 렌더러별로 지정한다(URP Lit = _BaseColor/_EmissionColor, glTF = baseColorFactor/emissiveFactor).
/// 원래 색은 처음 칠할 때 렌더러의 PropertyBlock(파츠 색 톤 등) → 없으면 머티리얼 색에서 읽는다.</summary>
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
    [Tooltip("가장 뜨거울 때 색(원래 색에서 이 색으로 섞임)")]
    [SerializeField] Color hotColor = new Color(1f, 0.12f, 0.02f);
    [Tooltip("가장 뜨거울 때 발광(HDR). 열량의 제곱으로 줄어 식을수록 빛이 먼저 사라진다")]
    [SerializeField, ColorUsage(false, true)] Color hotEmission = new Color(2.4f, 0.25f, 0.02f);
    [Tooltip("원석의 색. 타격 진행도에 따라 칼날 재질의 원래 색으로 정돈된다")]
    [SerializeField] Color oreTint = new Color(0.43f, 0.36f, 0.30f);

    static readonly int Roughness = Shader.PropertyToID("roughnessFactor");
    static readonly int Metallic = Shader.PropertyToID("metallicFactor");
    static readonly int NormalScale = Shader.PropertyToID("normalTexture_scale");

    MaterialPropertyBlock _block;
    Color[] _base;
    Vector3[] _finish;
    int[] _colorId, _emissionId;
    float _heat = -1f, _progress = -1f;

    public void AddFinishedRenderer(Renderer renderer)
    {
        var target = targets[0];
        target.renderer = renderer;
        System.Array.Resize(ref targets, targets.Length + 1);
        targets[targets.Length - 1] = target;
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
        }
    }

    float ReadFloat(Material mat, int id, float fallback)
        => _block.HasFloat(id) ? _block.GetFloat(id) : mat.HasProperty(id) ? mat.GetFloat(id) : fallback;

    public void SetSurface(float heat, float progress)
    {
        if (progress == _progress && (heat == _heat || (heat > 0f && Mathf.Abs(heat - _heat) < 0.002f))) return;
        if (_block == null) Init();   // 모든 Awake(파츠 색 톤 적용) 뒤에 원래 색을 읽도록 처음 칠할 때
        _heat = heat;
        _progress = progress;
        for (int i = 0; i < targets.Length; i++)
        {
            var r = targets[i].renderer;
            r.GetPropertyBlock(_block);
            var surface = Color.Lerp(oreTint, _base[i], progress);
            _block.SetColor(_colorId[i], Color.Lerp(surface, hotColor, heat));
            _block.SetColor(_emissionId[i], hotEmission * (heat * heat));
            _block.SetFloat(Roughness, Mathf.Lerp(1f, _finish[i].x, progress));
            _block.SetFloat(Metallic, Mathf.Lerp(0f, _finish[i].y, progress));
            _block.SetFloat(NormalScale, Mathf.Lerp(_finish[i].z * 0.15f, _finish[i].z, progress));
            r.SetPropertyBlock(_block);
        }
    }
}
