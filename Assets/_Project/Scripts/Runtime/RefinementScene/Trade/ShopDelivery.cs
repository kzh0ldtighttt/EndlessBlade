using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>상점에서 산 물건을 창구 매대에 실물로 내놓는다. 종류별 자리(Bay)의 기둥에 쌓이고, 살짝 떨어지며 닿는 소리를 낸다. 아래 것을 집어 가면 위의 것이 내려앉는다.
/// 나온 물건은 던져 놓은 물건과 똑같이 집는다(기록은 OreSet·LogCarry·PartCarry). 여기서는 쌓인 순서와 높이만 안다.</summary>
public class ShopDelivery : MonoBehaviour
{
    [Serializable]
    public class Bay
    {
        [Tooltip("첫 기둥의 매대 위 자리(물건의 긴 쪽 = 이 자리의 앞뒤 z, 다음 기둥 = 오른쪽 x)")]
        public Transform first;
        [Min(1)] public int columns = 1;
        [Tooltip("기둥 사이(m)")]
        [Min(0.01f)] public float pitch = 0.1f;

        [NonSerialized] public List<Stacked>[] stacks;
        [NonSerialized] public float[] heights;
    }

    /// <summary>쌓여 있는 물건 하나.</summary>
    public sealed class Stacked
    {
        public Transform item;
        public Func<bool> there;   // 아직 매대에 놓여 있음
        public DropKind kind;
        public float height, low, lift, speed, wait;   // low = 원점에서 바닥면까지, lift = 놓일 높이 위로 떠 있는 정도
    }

    [SerializeField] OreSet ores;
    [SerializeField] LogCarry logs;
    [SerializeField] PartCarry parts;
    [SerializeField] AssemblyBench bench;
    [SerializeField] DropImpact drops;
    [SerializeField] Bay logBay, oreBay, partBay;
    [Tooltip("쌓을 수 있는 높이(m)")]
    [SerializeField, Min(0.05f)] float limit = 0.4f;
    [Tooltip("나올 때 떨어지는 높이(m)")]
    [SerializeField, Min(0f)] float fall = 0.12f;
    [Tooltip("아래 것을 집은 뒤 위의 것이 내려앉기까지(초, 손이 빠져나갈 시간)")]
    [SerializeField, Min(0f)] float settleDelay = 0.35f;

    const float Gravity = 9.81f;

    Bay[] _bays;

    void Awake()
    {
        _bays = new[] { logBay, oreBay, partBay };
        foreach (var b in _bays)
        {
            b.stacks = new List<Stacked>[b.columns];
            for (int i = 0; i < b.columns; i++) b.stacks[i] = new List<Stacked>();
            b.heights = new float[b.columns];
        }
    }

    /// <summary>매대에 있는 장작 가운데 위에 얹힌 것 하나(없으면 null).</summary>
    public Transform TopLog
    {
        get
        {
            foreach (var stack in logBay.stacks)
                for (int i = stack.Count - 1; i >= 0; i--) if (stack[i].there()) return stack[i].item;
            return null;
        }
    }

    /// <summary>장작이 놓이는 자리(조수가 살 때 손을 뻗는 곳).</summary>
    public Vector3 LogPoint => logBay.first.position;

    /// <summary>장작 하나를 내놓는다. 자리가 없으면 false.</summary>
    public bool Log()
    {
        var log = logs.Deliver(new Pose(logBay.first.position, logBay.first.rotation));
        if (Stack(logBay, log, DropKind.Log, () => log && logs.Floor.Has(log), out _)) return true;
        logs.Floor.Remove(log);
        return false;
    }

    /// <summary>새로 들여온 i번 광석을 내놓는다(원석 복구는 부르는 쪽이 먼저). 자리가 없으면 false.</summary>
    public bool Ore(int i)
    {
        var ore = ores[i];
        if (!Stack(oreBay, ore.transform, ore.IsLong ? DropKind.Blade : DropKind.Ore, () => ores.OnFloor(ore), out var size)) return false;
        ores.Deliver(i, size);
        return true;
    }

    /// <summary>파츠 하나를 내놓는다(재고 기록은 부르는 쪽). 자리가 없으면 false.</summary>
    public bool Part(PartDefinition part)
    {
        var loose = LoosePart.Copy(part, bench.PickOf(part).touch.transform);
        if (!Stack(partBay, loose.Body, DropKind.Part, () => parts.Floor.Has(loose), out _)) { loose.Destroy(); return false; }
        parts.Floor.Add(loose);
        return true;
    }

    bool Stack(Bay bay, Transform item, DropKind kind, Func<bool> there, out Rect size)
    {
        var lying = SetDownSpot.Lie(item, Vector3.zero, bay.first.eulerAngles.y, out size, out float height);
        for (int i = 0; i < bay.columns; i++)
        {
            bay.heights[i] = 0f;
            foreach (var s in bay.stacks[i]) bay.heights[i] += s.height;
        }
        int column = StackRoom.Pick(bay.heights, height, limit);
        if (column < 0) return false;
        var at = bay.first.position + bay.first.right * (bay.pitch * column);
        item.SetPositionAndRotation(new Vector3(at.x + lying.position.x, at.y + bay.heights[column] + lying.position.y + fall, at.z + lying.position.z), lying.rotation);
        bay.stacks[column].Add(new Stacked { item = item, there = there, kind = kind, height = height, low = lying.position.y, lift = fall });
        return true;
    }

    void Update()
    {
        foreach (var bay in _bays)
            foreach (var stack in bay.stacks)
            {
                float y = bay.first.position.y;
                for (int i = 0; i < stack.Count; i++)
                {
                    var s = stack[i];
                    if (!s.there())   // 집어 감: 위의 것들이 잠시 뒤 내려앉음
                    {
                        stack.RemoveAt(i--);
                        for (int k = i + 1; k < stack.Count; k++) { stack[k].lift += s.height; stack[k].wait = settleDelay; stack[k].speed = 0f; }
                        continue;
                    }
                    if (s.lift > 0f) Sink(s, y + s.low);
                    y += s.height;
                }
            }
    }

    void Sink(Stacked s, float rest)
    {
        if ((s.wait -= Time.deltaTime) > 0f) return;
        s.speed += Gravity * Time.deltaTime;
        s.lift = Mathf.Max(0f, s.lift - s.speed * Time.deltaTime);
        var p = s.item.position;
        p.y = rest + s.lift;
        s.item.position = p;
        if (s.lift > 0f) return;
        s.speed = 0f;
        drops.Knock(s.kind, p);
    }
}
