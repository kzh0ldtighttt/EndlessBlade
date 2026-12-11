using UnityEngine;

/// <summary>부착 위치 미리보기(반투명 모델)를 서서히 나타내고 사라지게 한다. 사라지는 동안엔 마지막 자리에 머문다.</summary>
public class GhostFade : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Renderer[] _renderers;
    Color _tint;
    float _time, _alpha = -1f;   // -1: 아직 한 번도 적용 안 함

    public bool Visible { get; set; }
    public bool IsShown => _alpha > 0f;   // 화면에 조금이라도 보이는 중

    public void Init(Color tint, float fadeTime)
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        _tint = tint; _time = fadeTime;
        Apply(0f);
    }

    void Update()
    {
        float target = Visible ? 1f : 0f;
        if (_alpha == target) return;
        Apply(_time > 0f ? Mathf.MoveTowards(_alpha, target, Time.deltaTime / _time) : target);
    }

    void Apply(float a)
    {
        _alpha = a;
        var c = _tint; c.a *= a;
        foreach (var r in _renderers)
        {
            r.enabled = a > 0f;
            foreach (var m in r.sharedMaterials) if (m) m.SetColor(BaseColor, c);   // MakeGhost가 만든 이 오브젝트 전용 재질
        }
    }
}
