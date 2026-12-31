using System.Collections.Generic;
using UnityEngine;

/// <summary>던져 놓은 물건(재료·집게·망치·장작·파츠)을 한데 모아 본다. 기록은 각자(OreSet, 도구 리그, LogCarry, PartCarry)가 갖고, 여기서는 바닥인지 어느 설비 윗면인지만 자리로 가린다.
/// 설비 위에 놓은 것은 임시라 그 설비에서 작업을 시작할 때 치워진다(StationClear).</summary>
public class LooseItems : MonoBehaviour
{
    public readonly struct Item
    {
        public readonly Transform Body;
        public readonly Collider Touch;
        public readonly DropKind Kind;
        public readonly LoosePart Part;   // 파츠일 때만

        public Item(Transform body, Collider touch, DropKind kind, LoosePart part = null)
        {
            Body = body;
            Touch = touch;
            Kind = kind;
            Part = part;
        }
    }

    [SerializeField] OreSet ores;
    [SerializeField] ForgingMotions motions;
    [SerializeField] LogCarry logs;
    [SerializeField] PartCarry parts;
    [Tooltip("물건을 받칠 수 있는 설비 윗면들")]
    [SerializeField] RestTop[] tops;
    [Tooltip("집을 수는 없지만 던진 물건이 부딪히는 소품(조수용 집게·망치). 꺼져 있으면 없는 것으로 봄")]
    [SerializeField] Transform[] props;

    readonly List<Item> _all = new List<Item>();

    public RestTop[] Tops => tops;

    /// <summary>놓여 있는 물건 전부(다음에 부를 때까지만 유효).</summary>
    public List<Item> All()
    {
        _all.Clear();
        for (int i = 0; i < ores.Count; i++)
            if (ores.OnFloor(ores[i])) _all.Add(new Item(ores[i].transform, ores[i].Touch, ores[i].IsLong ? DropKind.Blade : DropKind.Ore));
        if (motions.Tongs.Dropped) _all.Add(new Item(motions.Tongs.transform, motions.Tongs.Touch, DropKind.Tongs));
        if (motions.Hammer.Dropped) _all.Add(new Item(motions.Hammer.transform, motions.Hammer.Touch, DropKind.Hammer));
        for (int i = 0; i < logs.Floor.Count; i++) _all.Add(new Item(logs.Floor[i].transform, logs.Floor[i], DropKind.Log));
        for (int i = 0; i < parts.Floor.Count; i++) _all.Add(new Item(parts.Floor[i].Body, parts.Floor[i].Touch, DropKind.Part, parts.Floor[i]));
        return _all;
    }

    /// <summary>손에 들리지 않고 놓여 있는 물건 전부(진열대·거치대·작업대의 제자리에 있는 것 포함). 집게나 맨손에 든 재료는 가리지 않으니 부르는 쪽이 뺄 것.</summary>
    public void Solids(List<Transform> into)
    {
        into.Clear();
        for (int i = 0; i < ores.Count; i++) if (ores[i].isActiveAndEnabled) into.Add(ores[i].transform);
        if (!motions.Tongs.InHand && motions.Tongs.isActiveAndEnabled) into.Add(motions.Tongs.transform);
        if (!motions.Hammer.InHand && motions.Hammer.isActiveAndEnabled) into.Add(motions.Hammer.transform);
        for (int i = 0; i < logs.Floor.Count; i++) into.Add(logs.Floor[i].transform);
        for (int i = 0; i < parts.Floor.Count; i++) into.Add(parts.Floor[i].Body);
        foreach (var p in props) if (p.gameObject.activeInHierarchy) into.Add(p);
    }

    /// <summary>가운데가 at인 물건을 받치고 있는 윗면(없으면 null).</summary>
    public RestTop TopAt(Vector3 at)
    {
        foreach (var t in tops) if (t.Holds(at)) return t;
        return null;
    }

    /// <summary>판정 상자의 물건이 던져 놓은 것이고 작업 설비 위에 있으면 그 설비(아니면 null).</summary>
    public WorkStation StationUnder(Collider touch)
    {
        if (!touch) return null;
        var ore = ores.Find(touch);
        bool loose = ore ? ores.OnFloor(ore) : touch == motions.Tongs.Touch ? motions.Tongs.Dropped : touch == motions.Hammer.Touch ? motions.Hammer.Dropped : logs.Find(touch) || parts.Floor.Find(touch) != null;
        if (!loose) return null;
        var top = TopAt(touch.bounds.center);
        return top ? top.Station : null;
    }
}
