using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>두 손에 든 것(재료·집게·망치·장작·파츠)을 한꺼번에 놓는다. 부르는 순간 손에서 모두 풀리고, 날아가 정착하는 동안은 Active일 뿐이라 이동·시점은 이어진다.
/// 물건은 바닥에 자리 잡은 뒤에야 다시 집을 수 있게 기록한다. 길과 자리는 SetDownSpot, 소리와 반동은 DropImpact.</summary>
public class HandDrop : MonoBehaviour
{
    [SerializeField] SetDownSpot setDown;
    [SerializeField] DropImpact drops;
    [SerializeField] ForgingMotions motions;
    [SerializeField] OreSet ores;
    [SerializeField] HandCarry hand;
    [SerializeField] LogCarry logs;
    [SerializeField] PartCarry parts;
    [Tooltip("파츠를 여러 개 던질 때 하나마다 좌우로 벌리는 각도(도)")]
    [SerializeField, Range(0f, 30f)] float partFan = 9f;

    /// <summary>놓은 물건이 날아가거나 손이 돌아오는 중.</summary>
    public bool Active { get; private set; }

    /// <summary>든 것을 모두 보는 쪽으로 던진다. 하나라도 떨어질 자리가 없으면 모두 든 채 false.</summary>
    public bool Begin()
    {
        if (Active) return false;
        var ore = motions.Tongs.Holding || hand.Holding ? ores.Current : null;
        SetDownSpot.Landing item = default, tongs = default, hammer = default, log = default;
        var spots = new SetDownSpot.Landing[parts.Count];
        setDown.Begin();
        if ((ore && !setDown.Toss(ore.transform, 0f, out item)) || (motions.Tongs.InHand && !setDown.Toss(motions.Tongs.transform, 0f, out tongs))
            || (motions.Hammer.InHand && !setDown.Toss(motions.Hammer.transform, 0f, out hammer)) || (logs.Holding && !setDown.Toss(logs.Held, 0f, out log))) return false;
        for (int i = 0; i < spots.Length; i++)
            if (!setDown.Toss(parts[i].Body, (i - (spots.Length - 1) * 0.5f) * partFan, out spots[i])) return false;
        StartCoroutine(Run(ore, item, tongs, hammer, log, spots));
        return true;
    }

    IEnumerator Run(OreView ore, SetDownSpot.Landing item, SetDownSpot.Landing tongs, SetDownSpot.Landing hammer, SetDownSpot.Landing log, SetDownSpot.Landing[] spots)
    {
        Active = true;
        var steps = new List<Coroutine>();
        if (hand.Holding) steps.Add(StartCoroutine(hand.Drop()));
        if (motions.Tongs.InHand)
        {
            steps.Add(StartCoroutine(motions.DropTongs()));
            steps.Add(StartCoroutine(drops.Drop(motions.Tongs.transform, tongs, DropKind.Tongs)));
        }
        if (motions.Hammer.InHand)
        {
            steps.Add(StartCoroutine(motions.DropHammer()));
            steps.Add(StartCoroutine(drops.Drop(motions.Hammer.transform, hammer, DropKind.Hammer)));
        }
        if (logs.Holding)
        {
            steps.Add(StartCoroutine(logs.Drop(out var fallen)));
            steps.Add(StartCoroutine(drops.Drop(fallen, log, DropKind.Log)));
        }
        if (spots.Length > 0)
        {
            steps.Add(StartCoroutine(parts.Drop(out var loose)));
            for (int i = 0; i < loose.Length; i++) steps.Add(StartCoroutine(Land(loose[i], spots[i])));
        }
        if (ore) steps.Add(StartCoroutine(drops.Drop(ore.transform, item, ore.IsLong ? DropKind.Blade : DropKind.Ore)));
        foreach (var step in steps) yield return step;
        if (ore) ores.SetDown(item.Size);
        Physics.SyncTransforms();   // 바로 이어지는 조준이 정착한 자리로 판정하게
        Active = false;
    }

    IEnumerator Land(LoosePart part, SetDownSpot.Landing spot)
    {
        yield return drops.Drop(part.Body, spot, DropKind.Part);
        parts.Floor.Add(part);
    }
}
