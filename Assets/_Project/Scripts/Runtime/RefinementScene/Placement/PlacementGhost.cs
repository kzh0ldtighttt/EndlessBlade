using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>옮길 설비와 같은 모양의 반투명 미리보기. 놓을 수 있으면 원래 재질 색(파랑), 없으면 blocked 색.</summary>
public sealed class PlacementGhost
{
    readonly Material _free, _blocked;
    readonly List<MeshRenderer> _parts = new List<MeshRenderer>();
    GameObject _root;
    bool _ok;

    public PlacementGhost(Material free, Color blocked)
    {
        _free = free;
        _blocked = new Material(free);
        _blocked.SetColor("_BaseColor", blocked);
    }

    public void Show(PlaceableProp prop)
    {
        Hide();
        _root = new GameObject("PlacementGhost");
        _root.transform.SetPositionAndRotation(prop.Pose.position, prop.Pose.rotation);
        foreach (var r in prop.Renderers)
        {
            if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            var go = new GameObject(r.name);
            go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            go.transform.localScale = r.transform.lossyScale;
            go.transform.SetParent(_root.transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            var copy = go.AddComponent<MeshRenderer>();
            copy.shadowCastingMode = ShadowCastingMode.Off;
            _parts.Add(copy);
        }
        Paint(_ok = true);
    }

    public void Set(Pose pose, bool ok)
    {
        _root.transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (ok != _ok) Paint(_ok = ok);
    }

    public void Hide()
    {
        if (_root) Object.Destroy(_root);
        _root = null;
        _parts.Clear();
    }

    public void Dispose()
    {
        Hide();
        Object.Destroy(_blocked);
    }

    void Paint(bool ok)
    {
        foreach (var p in _parts)
        {
            var list = new Material[p.GetComponent<MeshFilter>().sharedMesh.subMeshCount];
            for (int i = 0; i < list.Length; i++) list[i] = ok ? _free : _blocked;
            p.sharedMaterials = list;
        }
    }
}
