using UnityEngine;
using UnityEngine.Rendering;

/// <summary>들고 있는 물체의 감상용 겉모습 복제(렌더러만, 콜라이더·로직 없음). 메시와 재질은 원본 것을 그대로 쓰고, 색·발광·염색은 매번 원본에서 읽는다.
/// 나타나고 사라지는 투명도는 여기서 다루지 않는다(InspectView가 그려진 그림 전체에 적용).</summary>
public sealed class InspectCopy
{
    readonly Renderer[] _sources, _copies;
    readonly int[] _slots;   // 렌더러마다 재질 수
    readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

    /// <summary>복제본의 이동 피벗(원본과 같은 원점·크기, 처음 회전 0).</summary>
    public Transform Root { get; }

    public InspectCopy(Transform item, int layer)
    {
        Root = new GameObject("InspectCopy").transform;
        _sources = System.Array.FindAll(item.GetComponentsInChildren<MeshRenderer>(), r => r.enabled);
        _copies = new Renderer[_sources.Length];
        _slots = new int[_sources.Length];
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
            var materials = _sources[i].sharedMaterials;
            copy.sharedMaterials = materials;
            _slots[i] = materials.Length;
        }
    }

    /// <summary>원본의 지금 색·발광·염색을 옮긴다.</summary>
    public void Sync()
    {
        for (int i = 0; i < _copies.Length; i++)
        {
            _sources[i].GetPropertyBlock(_block);
            _copies[i].SetPropertyBlock(_block);
            for (int m = 0; m < _slots[i]; m++)   // 슬롯마다 따로 칠한 값(염색)
            {
                _sources[i].GetPropertyBlock(_block, m);
                if (!_block.isEmpty) _copies[i].SetPropertyBlock(_block, m);
            }
        }
    }

    public void Dispose()
    {
        if (!Root) return;
        Root.gameObject.SetActive(false);
        Object.Destroy(Root.gameObject);
    }
}
