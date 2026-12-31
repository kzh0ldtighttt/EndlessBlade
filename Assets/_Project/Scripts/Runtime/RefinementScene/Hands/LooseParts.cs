using System.Collections.Generic;
using UnityEngine;

/// <summary>트레이 밖으로 나온 파츠 하나(손·바닥·조수). Body는 누운 모습의 한가운데에 있고 위 = +y, 긴 쪽 = +z.</summary>
public sealed class LoosePart
{
    public PartDefinition Part { get; private set; }
    public Transform Body { get; private set; }
    /// <summary>바닥에 있을 때의 조준·겹침 판정(들고 있으면 꺼 둠).</summary>
    public BoxCollider Touch { get; private set; }
    /// <summary>누운 크기(m).</summary>
    public Vector3 Size { get; private set; }
    /// <summary>손바닥에 쌓일 때 몸 방향에서 도는 각도(도).</summary>
    public float Yaw { get; set; }
    Transform _model;

    /// <summary>트레이에 누워 있는 model과 같은 자리·모습의 파츠를 만든다(트레이 것은 그대로).</summary>
    public static LoosePart Copy(PartDefinition part, Transform model)
    {
        var copy = Object.Instantiate(model.gameObject, model.position, model.rotation).transform;
        copy.localScale = model.lossyScale;
        copy.gameObject.SetActive(true);
        foreach (var c in copy.GetComponentsInChildren<Collider>()) { c.enabled = false; Object.Destroy(c); }
        PartVisuals.ApplyGloss(copy.gameObject, part);   // 렌더러별 재질 값은 복제되지 않음
        var frame = Quaternion.Euler(0f, model.parent ? model.parent.eulerAngles.y : 0f, 0f);
        var bounds = Measure(copy, frame);
        if (bounds.size.x > bounds.size.z)
        {
            frame *= Quaternion.Euler(0f, 90f, 0f);
            bounds = Measure(copy, frame);
        }
        var body = new GameObject("Part_" + part.name).transform;
        body.SetPositionAndRotation(frame * bounds.center, frame);
        copy.SetParent(body, true);
        var touch = body.gameObject.AddComponent<BoxCollider>();
        touch.size = Vector3.Max(bounds.size, new Vector3(0.08f, 0.04f, 0.08f));   // 작은 보석도 조준되게
        touch.enabled = false;
        return new LoosePart { Part = part, Body = body, Touch = touch, Size = bounds.size, _model = copy };
    }

    /// <summary>model(트레이 자리)과 겹치게 놓였을 때의 Body 자세.</summary>
    public Pose Over(Transform model)
    {
        var rotation = model.rotation * Quaternion.Inverse(_model.localRotation);
        return new Pose(model.position - rotation * _model.localPosition, rotation);
    }

    public void Destroy() => Object.Destroy(Body.gameObject);

    static Bounds Measure(Transform model, Quaternion frame)
    {
        var toFrame = Matrix4x4.Rotate(Quaternion.Inverse(frame));
        var result = default(Bounds);
        bool any = false;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            var b = r.localBounds;
            var m = toFrame * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (any) result.Encapsulate(p); else result = new Bounds(p, Vector3.zero);
                any = true;
            }
        }
        return result;
    }
}

/// <summary>바닥에 놓인 파츠들(플레이어와 조수가 함께 씀). 먼저 Claim한 쪽만 가져가므로 같은 파츠가 둘로 늘거나 사라지지 않는다.</summary>
public sealed class LooseParts
{
    readonly List<LoosePart> _parts = new List<LoosePart>();

    public int Count => _parts.Count;
    public LoosePart this[int i] => _parts[i];

    public void Add(LoosePart part)
    {
        if (_parts.Contains(part)) return;
        part.Touch.enabled = true;
        _parts.Add(part);
    }

    public bool Has(LoosePart part) => _parts.Contains(part);

    /// <summary>판정 상자의 파츠(없으면 null).</summary>
    public LoosePart Find(Collider touch)
    {
        foreach (var p in _parts) if (p.Touch == touch) return p;
        return null;
    }

    /// <summary>바닥에서 가져간다. 이미 다른 쪽이 가져갔으면 false.</summary>
    public bool Claim(LoosePart part)
    {
        if (!_parts.Remove(part)) return false;
        part.Touch.enabled = false;
        return true;
    }

    public bool Overlap(in Footprint body)
    {
        foreach (var p in _parts) if (Footprint.OnFloor(p.Touch.bounds.min.y) && body.Overlaps(Footprint.Of(p.Touch))) return true;
        return false;
    }
}
