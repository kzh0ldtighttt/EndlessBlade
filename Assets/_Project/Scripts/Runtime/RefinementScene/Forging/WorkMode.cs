using System.Collections;
using UnityEngine;

/// <summary>작업 모드 진입·종료와 자유 이동 중 집기·내려놓기. 입력 장치를 모르며, PC의 E와 추후 모바일 입력이 같은 Enter·Leave·Handle을 부른다.
/// 진입·종료 모두 선 자리 그대로다. 작업 모드 안의 클릭은 기존 탭 판정(ForgingController.Tap)을 그 작업대에만 쓴다.
/// 종료하면 모루에 놓인 재료는 거기 두고 도구와 들고 있던 재료는 계속 든다. 진행 상태는 그대로다.</summary>
public class WorkMode : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] ForgingMotions motions;
    [SerializeField] WorkFraming framing;
    [SerializeField] OreView ore;
    [SerializeField] HandCarry hand;
    [SerializeField] WorkStation bench;
    [SerializeField] ArmReach reach;
    [SerializeField] WorkStation anvil;

    bool _busy;

    public bool Working { get; private set; }
    public bool Busy => _busy || forging.Busy;
    /// <summary>도구·재료를 두는 진열대(작업 모드 없음).</summary>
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

    /// <summary>조준한 대상에 지금 할 일. 손이 닿지 않으면 None(안내도 실행도 없음).</summary>
    public AimAction Decide(AimKind aimed, WorkStation station)
    {
        var action = AimRules.Decide(aimed, Hands, OreHot);
        return Reaches(action, station) ? action : AimAction.None;
    }

    bool Reaches(AimAction action, WorkStation station)
    {
        switch (action)
        {
            case AimAction.Use: return station == anvil ? reach.ToAnvil : reach.ToBarrel;
            case AimAction.PickTools: return reach.ToTools;
            case AimAction.PutDown: return reach.ToBench;
            default: return reach.ToOre;
        }
    }

    /// <summary>선 자리에서 작업 모드로 들어간다. 이미 작업 중이거나 움직이는 중, 손이 닿지 않으면 false.</summary>
    public bool Enter(WorkStation station)
    {
        if (Busy || Working || !Reaches(AimAction.Use, station)) return false;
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

    /// <summary>조준 결과대로 재료나 도구를 집거나 진열대에 내려놓는다.</summary>
    public bool Handle(AimAction action)
    {
        if (Busy || Working || !Reaches(action, null)) return false;
        StartCoroutine(Run(action == AimAction.PutDown ? PutRun() : PickRun(action)));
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
        Working = true;
        forging.Station = station.Stand;
        yield return framing.Enter(forging.LookTarget(station.Stand), station.WorkFov);
        if (hand.Holding && station == anvil)
        {
            yield return hand.Put(motions.AnvilRest);
            OreAt = anvil;
        }
        if (NeedsOre && OreAt == station) yield return forging.Resume();   // 두고 간 작업을 이어서
    }

    IEnumerator LeaveRun()
    {
        if (motions.Tongs.Holding && forging.OreOnAnvil)
        {
            OreAt = anvil;
            yield return motions.LetGo();
        }
        forging.Station = null;
        yield return framing.Exit();
        Working = false;
    }

    /// <summary>든 재료를 먼저, 재료가 없으면 도구를 진열대 원래 자리에 둔다.</summary>
    IEnumerator PutRun()
    {
        if (!HeldItem) { yield return motions.PutToolsDown(); yield break; }
        yield return forging.PutOnBench(hand.Holding ? hand.Put(motions.BenchRest) : motions.OntoBench());
        OreAt = bench;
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
