using System;
using UnityEngine;

/// <summary>업그레이드 대상 하나(이 오브젝트와 자식)의 재질 단계: 구리(처음) → 철 → 금 → 구리. 부품은 본체와 함께 바뀐다. 이 컴포넌트가 곧 대상 판정이라 성능·용량 수치가 있는 핵심 설비(모루, 화로, 연마대, 상점, 망치)에만 붙인다.
/// 철은 모델에 든 재질 그대로, 구리·금은 색 텍스처만 렌더러마다 덮어써 공용 재질·광택·노멀은 세 단계가 같다. 텍스처 = SourceArt/MetalPass/README.md.</summary>
[ExecuteAlways]   // 에디터의 씬도 게임의 처음 모습(구리)으로 보이게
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

    [SerializeField] Part[] parts = new Part[0];

    Stage _stage;

    void OnEnable() => Show();

    public void Next()
    {
        _stage = _stage == Stage.Gold ? Stage.Copper : _stage + 1;
        Show();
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
