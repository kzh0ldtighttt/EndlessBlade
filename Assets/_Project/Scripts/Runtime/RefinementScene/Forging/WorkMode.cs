using System.Collections;
using UnityEngine;

/// <summary>작업 모드 진입·종료와 자유 이동 중 집기. 입력 장치를 모르며, PC의 E와 추후 모바일 입력이 같은 Enter·Leave·PickUp을 부른다.
/// 작업 모드 안의 클릭은 기존 탭 흐름(ForgingController.Tap)을 그대로 쓴다.
/// 종료하면 재료는 모루·화로(뜨거울 때)에 두거나 작업대로 가져가고, 도구는 작업대 원래 자리에 내려놓는다. 진행 상태는 그대로다.</summary>
public class WorkMode : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] ForgingMotions motions;
    [SerializeField] PlayerRig player;
    [SerializeField] OreView ore;
    [SerializeField] HandCarry hand;
    [SerializeField] WorkStation bench;
    [SerializeField] WorkStation forge;
    [SerializeField] WorkStation anvil;

    bool _busy;

    public bool Working { get; private set; }
    public bool Busy => _busy || forging.Busy;
    /// <summary>도구를 두는 작업대.</summary>
    public WorkStation Bench => bench;
    /// <summary>재료가 놓인 작업대(들고 있으면 의미 없음).</summary>
    public WorkStation OreAt { get; private set; }
    public bool OreHot => forging.IsHot;
    public HandState Hands => motions.Tongs.InHand ? (motions.Tongs.Holding ? HandState.ToolsWithMaterial : HandState.Tools)
                            : hand.Holding ? HandState.Material : HandState.Empty;
    /// <summary>손이나 집게에 들린 감상 가능한 물체(빈손·빈 집게·도구뿐이면 null).</summary>
    public Transform HeldItem => motions.Tongs.Holding || hand.Holding ? ore.transform : null;
    public Collider OreTouch => ore.Touch;
    public Collider TongsTouch => motions.Tongs.Touch;
    public Collider HammerTouch => motions.Hammer.Touch;

    bool NeedsTools => forging.Step != ForgeStep.SelectTongs && !forging.IsDone && !motions.Tongs.InHand;
    bool NeedsOre => motions.Tongs.InHand && !motions.Tongs.Holding && !forging.IsDone && !(forging.Step == ForgeStep.PickOre && OreAt == bench);

    void Awake() => OreAt = bench;

    /// <summary>작업대로 걸어가 작업 모드로 들어간다. 이미 작업 중이거나 움직이는 중이면 false.</summary>
    public bool Enter(WorkStation station)
    {
        if (Busy || Working) return false;
        StartCoroutine(Run(EnterRun(station)));
        return true;
    }

    /// <summary>작업을 마치고 자유 이동으로. 동작 중이면 false(끝난 뒤 다시 부를 것).</summary>
    public bool Leave()
    {
        if (Busy || !Working) return false;
        StartCoroutine(Run(LeaveRun()));
        return true;
    }

    /// <summary>조준 결과대로 재료나 도구를 집는다.</summary>
    public bool PickUp(AimAction action)
    {
        if (Busy || Working) return false;
        StartCoroutine(Run(PickRun(action)));
        return true;
    }

    /// <summary>작업 모드에서 화면의 한 점을 눌러 작업한다.</summary>
    public void Press(Vector2 screen)
    {
        if (Working && !Busy && !forging.IsDone && !NeedsTools && !NeedsOre) forging.Tap(screen);
    }

    /// <summary>감상하는 동안 손·집게가 재료를 끌고 가지 않게 멈춘다.</summary>
    public void Freeze(bool frozen)
    {
        motions.Tongs.enabled = !frozen;
        hand.Freeze(frozen);
    }

    IEnumerator Run(IEnumerator steps)
    {
        _busy = true;
        yield return steps;
        _busy = false;
    }

    IEnumerator EnterRun(WorkStation station)
    {
        yield return player.WalkTo(station.Stand, forging.LookTarget(station.Stand));
        Working = forging.Engaged = true;
        if (hand.Holding && (station == bench || station == anvil))
        {
            yield return hand.Put(station == bench ? motions.BenchRest : motions.AnvilRest);
            OreAt = station;
        }
        if (forging.IsDone) yield break;
        if (station == bench && NeedsTools && !hand.Holding) yield return forging.TakeTools();   // 하던 작업을 이어서
        if (NeedsOre && OreAt == station) yield return forging.Resume();
    }

    IEnumerator LeaveRun()
    {
        forging.Engaged = false;
        var tongs = motions.Tongs;
        if (tongs.Holding)
        {
            OreAt = null;
            if (forging.OreOnAnvil) OreAt = anvil;
            else if (forging.OreInForge) OreAt = forge;
            else if (player.At == forge.Stand && forging.IsHot) { yield return forging.ReturnToForge(); OreAt = forge; }
            else if (player.At == anvil.Stand) { yield return motions.OntoAnvil(); OreAt = anvil; }
            if (OreAt) yield return motions.LetGo();
        }
        if (tongs.InHand)
        {
            if (player.At != bench.Stand) yield return player.WalkTo(bench.Stand, motions.Hammer.RestPosition);
            if (tongs.Holding) yield return motions.OntoBench();
            if (!OreAt) OreAt = bench;
            yield return motions.PutToolsDown();
        }
        Working = false;
    }

    IEnumerator PickRun(AimAction action)
    {
        if (action == AimAction.PickTools) { yield return forging.TakeTools(); yield break; }
        if (action == AimAction.PickWithTongs) yield return forging.LiftOre();
        else
        {
            forging.OreLifted();
            yield return hand.Take(ore);
        }
        OreAt = null;
    }
}
