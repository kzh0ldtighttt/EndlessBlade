using System;
using System.Collections.Generic;
using UnityEngine;

public struct SocketHit
{
    public PartSlot host;
    public int index;
    public Pose pose;      // 소켓의 월드 포즈
    public float distance;
}

/// <summary>검에 붙은 파츠를 슬롯별로 관리한다. 위치는 소켓/플러그 데이터로 계산한다.</summary>
public class SwordAssembly : MonoBehaviour
{
    class Entry { public PartDefinition def; public GameObject go; public PartSlot? host; }
    readonly Dictionary<PartSlot, Entry> _entries = new Dictionary<PartSlot, Entry>();
    public event Action Changed;

    public bool IsAttached(PartSlot slot) => _entries.ContainsKey(slot);

    /// <summary>부착된 파츠(정의, 실제 오브젝트)를 목록에 채운다 (그림자 실루엣 등에 사용).</summary>
    public void CollectParts(List<(PartDefinition def, Transform tr)> into)
    {
        into.Clear();
        foreach (var e in _entries.Values) if (e.go) into.Add((e.def, e.go.transform));
    }

    /// <summary>루트 파츠(칼날)를 원점에 붙인다.</summary>
    public List<PartDefinition> AttachRoot(PartDefinition def)
    {
        var removed = Detach(def.slot);
        Spawn(def, new Pose(transform.position, transform.rotation), null);
        return removed;
    }

    /// <summary>월드 좌표 근처에서 def를 받을 수 있는 가장 가까운 소켓을 찾는다. flattenAxis(카메라 방향)를 주면 그 축 방향 거리는 무시한다.</summary>
    public bool TryFind(PartDefinition def, Vector3 world, Vector3 flattenAxis, out SocketHit best)
    {
        best = default;
        bool found = false;
        foreach (var kv in _entries)
        {
            var sockets = kv.Value.def.sockets;
            if (sockets == null) continue;
            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i].accepts != def.slot) continue;
                var pose = SocketPose(kv.Value, i);
                var delta = pose.position - world;
                delta -= flattenAxis * Vector3.Dot(delta, flattenAxis);
                float d = delta.magnitude;
                if (d > sockets[i].radius || (found && d >= best.distance)) continue;
                best = new SocketHit { host = kv.Key, index = i, pose = pose, distance = d };
                found = true;
            }
        }
        return found;
    }

    /// <summary>소켓에 붙인다. 같은 슬롯에 있던 파츠와 그에 딸린 파츠는 떼어서 반환한다.</summary>
    public List<PartDefinition> Attach(PartDefinition def, SocketHit hit)
    {
        var removed = Detach(def.slot);
        Spawn(def, AttachMath.Place(hit.pose, def.plug, def.scale), hit.host);
        return removed;
    }

    /// <summary>처음 조립용: 받을 수 있는 첫 소켓에 붙인다.</summary>
    public bool AutoAttach(PartDefinition def)
    {
        foreach (var kv in _entries)
        {
            var sockets = kv.Value.def.sockets;
            if (sockets == null) continue;
            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i].accepts != def.slot) continue;
                Attach(def, new SocketHit { host = kv.Key, index = i, pose = SocketPose(kv.Value, i) });
                return true;
            }
        }
        return false;
    }

    /// <summary>파츠와 그 위에 붙은 파츠를 모두 떼어낸다 (뗀 순서 그대로 반환).</summary>
    public List<PartDefinition> Detach(PartSlot slot)
    {
        var removed = new List<PartDefinition>();
        if (!_entries.TryGetValue(slot, out var e)) return removed;
        foreach (var kv in new List<KeyValuePair<PartSlot, Entry>>(_entries))
            if (kv.Value.host == slot) removed.AddRange(Detach(kv.Key));
        e.go.SetActive(false);   // Renderer 검색에서 즉시 빠지도록
        Destroy(e.go);
        _entries.Remove(slot);
        removed.Insert(0, e.def);
        Changed?.Invoke();
        return removed;
    }

    Pose SocketPose(Entry e, int i)
    {
        var s = e.def.sockets[i];
        return new Pose(e.go.transform.TransformPoint(s.position), e.go.transform.rotation * Quaternion.Euler(s.euler));
    }

    void Spawn(PartDefinition def, Pose pose, PartSlot? host)
    {
        var go = Instantiate(def.prefab, transform);
        go.name = def.partId;
        go.transform.SetPositionAndRotation(pose.position, pose.rotation);
        go.transform.localScale = def.scale;
        PartVisuals.SetLayer(go, gameObject.layer);
        PartVisuals.ApplyGloss(go, def);
        if (def.sparkle) go.AddComponent<GemGlint>().Init(def);
        _entries[def.slot] = new Entry { def = def, go = go, host = host };
        Changed?.Invoke();
    }
}
