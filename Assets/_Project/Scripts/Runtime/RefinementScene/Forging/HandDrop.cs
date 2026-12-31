using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>두 손에 든 것(맨손 재료·집게·망치·장작·파츠)을 한꺼번에 놓는다. 집게가 재료를 물고 있으면 그 재료만 놓고 나머지는 그대로 들어, 도구는 다음 번에 놓는다. 쌓아 든 장작은 맨 위부터 하나씩 놓는다. 부르는 순간 손에서 풀리고, 날아가 정착하는 동안은 Active일 뿐이라 이동·시점은 이어진다.
/// 함께 날면 서로 부딪힐 것만 손에 남겼다가 앞의 것이 닿은 뒤 그때의 손 자리에서 놓는다. 착지점이나 자세는 바꾸지 않는다.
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

    /// <summary>놓을 물건 하나.</summary>
    sealed class Load
    {
        public Transform body;
        public DropKind kind;
        public float fan;
        public LoosePart part;               // 파츠일 때만
        public Func<IEnumerator> release;    // 부르는 순간 손에서 풀리고, 손이 돌아오는 움직임을 돌려줌(없으면 null)
        public SetDownSpot.Landing at;
    }

    readonly List<Load> _waiting = new List<Load>(), _wave = new List<Load>();
    readonly List<Coroutine> _steps = new List<Coroutine>();

    /// <summary>놓은 물건이 날아가거나 손이 돌아오는 중.</summary>
    public bool Active { get; private set; }

    /// <summary>집게가 문 재료만, 없으면 든 것을 모두 보는 쪽으로 던진다. 하나라도 떨어질 자리가 없으면 모두 든 채 false. landed = 재료가 자리 잡은 뒤.</summary>
    public bool Begin(Action<OreView> landed)
    {
        if (Active) return false;
        _waiting.Clear();
        var ore = motions.Tongs.Holding || (hand.Holding && !logs.OnPalm) ? ores.Current : null;
        Load item = null;
        if (ore) item = Add(ore.transform, ore.IsLong ? DropKind.Blade : DropKind.Ore, motions.Tongs.Holding ? motions.DropLoad : hand.Drop);
        if (!motions.Tongs.Holding)
        {
            if (!logs.OnPalm)
            {
                if (motions.Tongs.InHand) Add(motions.Tongs.transform, DropKind.Tongs, motions.DropTongs);
                if (motions.Hammer.InHand) Add(motions.Hammer.transform, DropKind.Hammer, motions.DropHammer);
            }
            if (logs.Holding)
            {
                Load log = null;
                log = Add(logs.Held, DropKind.Log, () => logs.Drop(out log.body));
            }
            else for (int i = parts.Count - 1; i >= 0; i--)   // 손바닥에서는 위에 쌓인 것부터
            {
                var part = parts[i];
                var load = Add(part.Body, DropKind.Part, () => parts.Drop(part));
                load.part = part;
                load.fan = (i - (parts.Count - 1) * 0.5f) * partFan;
            }
        }
        setDown.Begin();
        foreach (var load in _waiting) if (!setDown.Toss(load.body, load.fan, out load.at)) return false;
        StartCoroutine(Run(ore, item, landed));
        return true;
    }

    Load Add(Transform body, DropKind kind, Func<IEnumerator> release)
    {
        var load = new Load { body = body, kind = kind, release = release };
        _waiting.Add(load);
        return load;
    }

    IEnumerator Run(OreView ore, Load item, Action<OreView> landed)
    {
        Active = true;
        _steps.Clear();
        while (_waiting.Count > 0)
        {
            Pick();
            float seconds = 0f;
            foreach (var load in _wave)
            {
                var back = load.release();
                if (back != null) _steps.Add(StartCoroutine(back));
                _steps.Add(StartCoroutine(Land(load)));
                setDown.Keep(load.at);
                seconds = Mathf.Max(seconds, load.at.flight.Seconds);
            }
            if (_waiting.Count == 0) break;
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
            setDown.Refresh();
            _waiting.RemoveAll(load => !setDown.Toss(load.body, load.fan, out load.at));   // 그새 놓을 수 없는 곳으로 갔으면 계속 듦
        }
        foreach (var step in _steps) yield return step;
        if (item != null && !(motions.Tongs.Holding || hand.Holding)) ores.SetDown(item.at.Size);
        Physics.SyncTransforms();   // 바로 이어지는 조준이 정착한 자리로 판정하게
        if (item != null && !(motions.Tongs.Holding || hand.Holding)) landed(ore);
        Active = false;
    }

    /// <summary>지금 함께 놓을 것(_wave)을 고르고, 먼저 고른 것과 부딪힐 것은 _waiting에 남긴다.</summary>
    void Pick()
    {
        _wave.Clear();
        if (_waiting.Count == 2 && parts.Count == 0 && SetDownSpot.Crosses(_waiting[0].at, _waiting[1].at, true) && !SetDownSpot.Crosses(_waiting[1].at, _waiting[0].at, true))
            _waiting.Reverse();   // 하나씩 놓게 되더라도 아직 손에 든 것을 뚫고 지나가지 않는 쪽부터
        bool stacked = false;
        foreach (var load in _waiting)
        {
            bool wait = (stacked && load.part != null) || _wave.Exists(other => SetDownSpot.Crosses(load.at, other.at, false));
            if (wait) stacked |= load.part != null;   // 쌓은 파츠는 아래 것이 먼저 빠지지 않게
            else _wave.Add(load);
        }
        _waiting.RemoveAll(_wave.Contains);
    }

    IEnumerator Land(Load load)
    {
        yield return drops.Drop(load.body, load.at, load.kind);
        if (load.part != null) parts.Floor.Add(load.part);
    }
}
