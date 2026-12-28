using UnityEngine;
using UnityEngine.Rendering;

/// <summary>들고 있는 물체의 감상용 겉모습 복제(렌더러만, 콜라이더·로직 없음). 메시와 재질은 원본 것을 함께 쓰고, 색·발광은 매번 원본에서 읽어 원본이 식으면 같이 식는다.
/// 불투명도를 낮추는 동안만 투명 재질로 그린다.</summary>
public sealed class InspectCopy
{
    static readonly int ColorId = Shader.PropertyToID("baseColorFactor");

    readonly Renderer[] _sources, _copies;
    readonly Material[][] _solid, _faded;
    readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    bool _opaque = true;

    /// <summary>복제본의 이동 피벗(원본과 같은 원점·크기, 처음 회전 0).</summary>
    public Transform Root { get; }

    public InspectCopy(Transform item, int layer, Material fade)
    {
        Root = new GameObject("InspectCopy").transform;
        _sources = System.Array.FindAll(item.GetComponentsInChildren<MeshRenderer>(), r => r.enabled);
        _copies = new Renderer[_sources.Length];
        _solid = new Material[_sources.Length][];
        _faded = fade ? new Material[_sources.Length][] : null;
        var level = Quaternion.Inverse(item.rotation);
        for (int i = 0; i < _sources.Length; i++)
        {
            var from = _sources[i].transform;
            var go = new GameObject(from.name) { layer = layer };
            go.transform.SetParent(Root, false);
            go.transform.SetPositionAndRotation(level * (from.position - item.position), level * from.rotation);
            go.transform.localScale = from.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = from.GetComponent<MeshFilter>().sharedMesh;
            var copy = _copies[i] = go.AddComponent<MeshRenderer>();
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.sharedMaterials = _solid[i] = _sources[i].sharedMaterials;
            if (_faded != null) _faded[i] = System.Array.ConvertAll(_solid[i], _ => fade);
        }
    }

    public void Show(float alpha)
    {
        bool opaque = _faded == null || alpha >= 1f;
        for (int i = 0; i < _copies.Length; i++)
        {
            if (opaque != _opaque) _copies[i].sharedMaterials = opaque ? _solid[i] : _faded[i];
            _sources[i].GetPropertyBlock(_block);
            if (!opaque) Fade(alpha);
            _copies[i].SetPropertyBlock(_block);
            for (int m = 0; m < _solid[i].Length; m++)   // 슬롯마다 따로 칠한 값(염색)
            {
                _sources[i].GetPropertyBlock(_block, m);
                if (_block.isEmpty) continue;
                if (!opaque) Fade(alpha);
                _copies[i].SetPropertyBlock(_block, m);
            }
        }
        _opaque = opaque;
    }

    void Fade(float alpha)
    {
        var color = _block.GetColor(ColorId);
        color.a *= alpha;
        _block.SetColor(ColorId, color);
    }

    public void Dispose()
    {
        if (!Root) return;
        Root.gameObject.SetActive(false);
        Object.Destroy(Root.gameObject);
    }
}
