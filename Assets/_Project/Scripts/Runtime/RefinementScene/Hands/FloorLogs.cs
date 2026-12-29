using System.Collections.Generic;
using UnityEngine;

/// <summary>바닥에 떨어뜨린 장작들. 손에 드는 장작은 하나를 켜고 꺼서 쓰므로, 떨어뜨릴 때 그 모습의 장작을 바닥용으로 만들고 다시 집으면 없앤다(수는 늘지도 줄지도 않음).</summary>
public class FloorLogs
{
    readonly List<BoxCollider> _logs = new List<BoxCollider>();

    public int Count => _logs.Count;
    public BoxCollider this[int i] => _logs[i];

    /// <summary>held와 같은 자리·모습의 장작을 만든다(조준·겹침 판정 상자 포함).</summary>
    public Transform Add(Transform held) => Add(held, new Pose(held.position, held.rotation));

    /// <summary>held와 같은 모습의 장작을 at에 만든다.</summary>
    public Transform Add(Transform held, Pose at)
    {
        var log = Object.Instantiate(held.gameObject, at.position, at.rotation, held.parent);
        log.name = "FloorLog";
        log.SetActive(true);
        var mesh = log.GetComponentInChildren<MeshRenderer>();
        var box = log.AddComponent<BoxCollider>();
        box.center = log.transform.InverseTransformPoint(mesh.transform.TransformPoint(mesh.localBounds.center));
        var size = log.transform.InverseTransformVector(mesh.transform.TransformVector(mesh.localBounds.size));
        box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        _logs.Add(box);
        return log.transform;
    }

    /// <summary>판정 상자의 장작(없으면 null).</summary>
    public Transform Find(Collider touch)
    {
        foreach (var l in _logs) if (l == touch) return l.transform;
        return null;
    }

    public bool Has(Transform log)
    {
        foreach (var l in _logs) if (l.transform == log) return true;
        return false;
    }

    public void Remove(Transform log)
    {
        _logs.RemoveAll(l => l.transform == log);
        log.gameObject.SetActive(false);
        Object.Destroy(log.gameObject);
    }

    public bool Overlap(in Footprint body)
    {
        foreach (var l in _logs) if (Footprint.OnFloor(l.transform.position.y) && body.Overlaps(Footprint.Of(l))) return true;
        return false;
    }
}
