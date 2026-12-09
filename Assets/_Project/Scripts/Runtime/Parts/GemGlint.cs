using UnityEngine;

/// <summary>보석 반짝임: 은은한 빛이 일렁이다가 몇 초에 한 번 번쩍한다 (발광 색만 바꾼다).</summary>
public class GemGlint : MonoBehaviour
{
    Renderer[] _renderers;
    PartDefinition _def;
    MaterialPropertyBlock _block;   // 필드 초기화 시점에는 만들 수 없어 Init에서 생성
    float _phase;

    public void Init(PartDefinition def) { _block = new MaterialPropertyBlock(); _def = def; _renderers = GetComponentsInChildren<Renderer>(true); _phase = Random.value * 10f; }

    void Update()
    {
        if (_def == null) return;
        float t = Time.time + _phase;
        float breathe = 0.25f + 0.1f * Mathf.Sin(t * 1.3f);                                    // 잔잔한 일렁임
        float glint = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(t * 1.1f) * Mathf.Sin(t * 0.37f + 1f)), 6f);   // 몇 초에 한 번 번쩍
        var c = _def.sparkleColor * (breathe + glint * 1.6f);
        foreach (var r in _renderers)
        {
            r.GetPropertyBlock(_block);
            _block.SetColor(PartVisuals.Emissive, c);
            r.SetPropertyBlock(_block);
        }
    }
}
