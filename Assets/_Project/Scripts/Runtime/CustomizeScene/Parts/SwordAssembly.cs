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
    class Entry { public PartDefinition def; public GameObject go; public PartSlot? host; public int socket; public Color? dye; }

    /// <summary>붙은 파츠 하나와 그 파츠가 끼워진 소켓 (블레이드 에디터 저장용).</summary>
    public struct Attachment { public PartDefinition def, hostDef; public Transform tr, hostTr; public int socket; public Color? dye; }

    BladeFit _fit;   // 루트 칼날의 부착 위치(없으면 공용 소켓)
    // 칼날별 값은 칼날 자신의 소켓(가드·핸들 자리)만. 보석 자리는 항상 가드 정의 값(칼날 공용).
    AttachPoint[] SocketsOf(PartDefinition def) => _fit && def.slot == PartSlot.Blade ? _fit.SocketsOf(def) : def.sockets;
    // 키: 보석은 (슬롯, 붙은 파츠, 소켓 번호)로 소켓마다 따로, 나머지는 (슬롯, 슬롯, 0)으로 슬롯당 하나.
    readonly Dictionary<(PartSlot slot, PartSlot host, int socket), Entry> _entries = new Dictionary<(PartSlot, PartSlot, int), Entry>();

    static (PartSlot, PartSlot, int) KeyOf(PartDefinition def, PartSlot host, int socket) =>
        def.slot == PartSlot.Ornament ? (def.slot, host, socket) : (def.slot, def.slot, 0);
    public event Action Changed;
    /// <summary>플러그 오프셋에 이 묶음의 크기를 곱함(재련 씬 Fittings처럼 부모를 줄인 경우). 조립 씬·LoadoutSword는 기존대로 false.</summary>
    public bool ScalePlug { get; set; }
    public Vector3 PlugScale(PartDefinition def) => ScalePlug ? def.scale * transform.lossyScale.x : def.scale;

    /// <summary>슬롯에 하나만 붙는 파츠(칼날·가드·핸들)의 정의와 오브젝트. 없으면 false.</summary>
    public bool TryGetPart(PartSlot slot, out PartDefinition def, out Transform part)
    {
        bool found = _entries.TryGetValue((slot, slot, 0), out var e) && e.go;
        def = found ? e.def : null;
        part = found ? e.go.transform : null;
        return found;
    }

    /// <summary>이 검의 칼날이 def를 받음(특수 검은 지정된 가드·손잡이만).</summary>
    public bool Takes(PartDefinition def) => !TryGetPart(PartSlot.Blade, out var blade, out _) || blade.Takes(def);

    /// <summary>이 검의 가드·손잡이가 염색할 수 있는 파츠임.</summary>
    public bool CanDye(PartSlot slot) => TryGetPart(slot, out var def, out _) && def.dyeSlot >= 0;

    /// <summary>염색한 색(null = 파츠 기본 색). 파츠를 바꿔 끼우면 새 파츠는 기본 색부터.</summary>
    public Color? DyeOf(PartSlot slot) => _entries.TryGetValue((slot, slot, 0), out var e) ? e.dye : null;

    public void SetDye(PartSlot slot, Color? dye)
    {
        if (!CanDye(slot)) return;
        var e = _entries[(slot, slot, 0)];
        e.dye = dye;
        PartVisuals.ApplyDye(e.go, e.def, dye);
    }

    public bool IsAttached(PartSlot slot)
    {
        foreach (var key in _entries.Keys)
            if (key.slot == slot) return true;
        return false;
    }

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
        _fit = def.fit;
        Spawn(def, new Pose(transform.position, transform.rotation), null, KeyOf(def, def.slot, 0), 0);
        return removed;
    }

    /// <summary>이미 있는 칼날 오브젝트(재련 씬의 단조 칼날)를 루트로 삼는다. 새로 만들지 않고, 떼어 내지도 않는다.</summary>
    public void AdoptRoot(PartDefinition def, GameObject blade)
    {
        _fit = def.fit;
        _entries[KeyOf(def, def.slot, 0)] = new Entry { def = def, go = blade };
    }

    /// <summary>월드 좌표 근처에서 def를 받을 수 있는 가장 가까운 소켓을 찾는다. flattenAxis(카메라 방향)를 주면 그 축 방향 거리는 무시한다.</summary>
    public bool TryFind(PartDefinition def, Vector3 world, Vector3 flattenAxis, out SocketHit best)
    {
        best = default;
        bool found = false;
        if (!Takes(def)) return false;
        foreach (var kv in _entries)
        {
            var sockets = SocketsOf(kv.Value.def);
            if (sockets == null) continue;
            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i].accepts != def.slot) continue;
                var pose = SocketPose(kv.Value, i);
                if (def.slot == PartSlot.Ornament && Vector3.Dot(pose.rotation * Vector3.forward, flattenAxis) <= 0f)
                    continue;
                var delta = pose.position - world;
                delta -= flattenAxis * Vector3.Dot(delta, flattenAxis);
                float d = delta.magnitude;
                if (d > sockets[i].radius || (found && d >= best.distance)) continue;
                best = new SocketHit { host = kv.Key.slot, index = i, pose = pose, distance = d };
                found = true;
            }
        }
        return found;
    }

    /// <summary>보석은 같은 소켓의 보석만 교체한다. 다른 파츠는 슬롯 단위로 교체한다.</summary>
    public List<PartDefinition> Attach(PartDefinition def, SocketHit hit)
    {
        var key = KeyOf(def, hit.host, hit.index);
        var removed = new List<PartDefinition>();
        DetachEntry(key, removed);
        Spawn(def, AttachMath.Place(hit.pose, def.plug, PlugScale(def)), hit.host, key, hit.index);
        return removed;
    }

    /// <summary>처음 조립용: 받을 수 있는 첫 소켓에 붙인다.</summary>
    public bool AutoAttach(PartDefinition def)
    {
        if (!Takes(def)) return false;
        foreach (var kv in _entries)
        {
            var sockets = SocketsOf(kv.Value.def);
            if (sockets == null) continue;
            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i].accepts != def.slot) continue;
                if (def.slot == PartSlot.Ornament && _entries.ContainsKey(KeyOf(def, kv.Key.slot, i))) continue;
                Attach(def, new SocketHit { host = kv.Key.slot, index = i, pose = SocketPose(kv.Value, i) });
                return true;
            }
        }
        return false;
    }

    /// <summary>파츠와 그 위에 붙은 파츠를 모두 떼어낸다 (뗀 순서 그대로 반환).</summary>
    public List<PartDefinition> Detach(PartSlot slot)
    {
        var removed = new List<PartDefinition>();
        foreach (var key in new List<(PartSlot slot, PartSlot host, int socket)>(_entries.Keys))
            if (key.slot == slot) DetachEntry(key, removed);
        return removed;
    }

    void DetachEntry((PartSlot slot, PartSlot host, int socket) key, List<PartDefinition> removed)
    {
        if (!_entries.TryGetValue(key, out var e)) return;
        removed.Add(e.def);
        foreach (var kv in new List<KeyValuePair<(PartSlot slot, PartSlot host, int socket), Entry>>(_entries))
            if (kv.Value.host == key.slot) DetachEntry(kv.Key, removed);
        e.go.SetActive(false);   // Renderer 검색에서 즉시 빠지도록
        Destroy(e.go);
        _entries.Remove(key);
        Changed?.Invoke();
    }

    /// <summary>붙어 있는 파츠(host)의 index번 소켓의 현재 월드 포즈. 이펙트가 검 회전을 따라가는 데 쓴다.</summary>
    public bool TryGetSocketPose(PartSlot host, int index, out Pose pose)
    {
        pose = default;
        if (!_entries.TryGetValue((host, host, 0), out var e)) return false;
        var sockets = SocketsOf(e.def);
        if (sockets == null || index < 0 || index >= sockets.Length) return false;
        pose = SocketPose(e, index);
        return true;
    }

    Pose SocketPose(Entry e, int i)
    {
        var s = SocketsOf(e.def)[i];
        return new Pose(e.go.transform.TransformPoint(s.position), e.go.transform.rotation * Quaternion.Euler(s.euler));
    }

    /// <summary>칼날을 제외한 붙은 파츠를 (파츠, 받는 파츠, 소켓 번호)로 채운다.</summary>
    public void CollectAttachments(List<Attachment> into)
    {
        into.Clear();
        foreach (var e in _entries.Values)
        {
            if (e.host == null || !e.go || !_entries.TryGetValue((e.host.Value, e.host.Value, 0), out var h) || !h.go) continue;
            into.Add(new Attachment { def = e.def, tr = e.go.transform, hostDef = h.def, hostTr = h.go.transform, socket = e.socket, dye = e.dye });
        }
    }

    void Spawn(PartDefinition def, Pose pose, PartSlot? host, (PartSlot, PartSlot, int) key, int socket)
    {
        var go = Instantiate(def.prefab, transform);
        go.name = def.partId;
        go.transform.SetPositionAndRotation(pose.position, pose.rotation);
        go.transform.localScale = def.scale;
        PartVisuals.SetLayer(go, gameObject.layer);
        PartVisuals.ApplyGloss(go, def);
        if (def.sparkle) go.AddComponent<GemGlint>().Init(def);
        _entries[key] = new Entry { def = def, go = go, host = host, socket = socket };
        Changed?.Invoke();
    }
}
