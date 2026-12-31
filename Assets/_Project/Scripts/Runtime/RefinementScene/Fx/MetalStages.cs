using System;
using UnityEngine;

/// <summary>금속 소품 하나(이 오브젝트와 자식)의 재질 단계: 구리(처음) → 철 → 금 → 구리. 묶인 부품이 함께 바뀌고 다른 소품은 그대로다.
/// 철은 모델에 든 재질 그대로, 구리·금은 색 텍스처만 렌더러마다 덮어써 공용 재질·광택·노멀은 세 단계가 같다. 텍스처 = SourceArt/MetalPass/README.md.</summary>
public class MetalStages : MonoBehaviour
{
    enum Stage { Copper, Iron, Gold }

    [Serializable]
    struct Part
    {
        [Tooltip("쇠 부위가 첫 번째 재질에 있는 렌더러")]
        public MeshRenderer renderer;
        public Texture2D copper, gold;
    }

    static readonly int BaseColor = Shader.PropertyToID("baseColorTexture");

    [SerializeField] Part[] parts;

    Stage _stage;

    void Awake() => Show();

    public void Next()
    {
        _stage = _stage == Stage.Gold ? Stage.Copper : _stage + 1;
        Show();
    }

    /// <summary>ray가 distance 안에서 보이는 범위에 닿음(콜라이더가 없는 소품용).</summary>
    public bool Hit(Ray ray, float distance)
    {
        foreach (var p in parts) if (p.renderer.bounds.IntersectRay(ray, out float d) && d < distance) return true;
        return false;
    }

    void Show()
    {
        var block = new MaterialPropertyBlock();
        foreach (var p in parts)
        {
            if (_stage != Stage.Iron) block.SetTexture(BaseColor, _stage == Stage.Copper ? p.copper : p.gold);
            p.renderer.SetPropertyBlock(_stage == Stage.Iron ? null : block, 0);
        }
    }
}
