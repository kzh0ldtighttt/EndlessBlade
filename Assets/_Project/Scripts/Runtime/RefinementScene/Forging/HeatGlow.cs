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

    MaterialPropertyBlock _block;
    Color[] _base;
    int[] _colorId, _emissionId;
    float _heat = -1f;

    void Init()
    {
        _block = new MaterialPropertyBlock();
        _base = new Color[targets.Length];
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
        }
    }

    public void SetHeat(float heat)
    {
        if (heat == _heat || (heat > 0f && Mathf.Abs(heat - _heat) < 0.002f)) return;   // 거의 안 바뀌면 건너뜀(다 식은 0은 꼭 칠함)
        if (_block == null) Init();   // 모든 Awake(파츠 색 톤 적용) 뒤에 원래 색을 읽도록 처음 칠할 때
        _heat = heat;
        for (int i = 0; i < targets.Length; i++)
        {
            var r = targets[i].renderer;
            r.GetPropertyBlock(_block);
            _block.SetColor(_colorId[i], Color.Lerp(_base[i], hotColor, heat));
            _block.SetColor(_emissionId[i], hotEmission * (heat * heat));
            r.SetPropertyBlock(_block);
        }
    }
}
