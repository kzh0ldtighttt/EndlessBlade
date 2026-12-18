using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>작업 모드 진입·종료와 자유 이동 중 집기·내려놓기. 입력 장치를 모르며, PC의 E와 추후 모바일 입력이 같은 Enter·Leave·Handle을 부른다.
/// 모루는 들어온 쪽 넓은 면의 상판 가운데 앞으로 짧게 옮겨 서며 좌우축을 모루의 긴 축에 맞추고(설 자리가 없으면 들어가지 않음), 다른 작업대와 종료는 선 자리 그대로다.
/// 연마대는 담금질까지 마친 칼날을 들었을 때(또는 칼날이 연마대 위에 있을 때)만 쓰고, 연마대 앞 자리로 옮겨 서서 든 칼날을 올린 뒤 연마(GrindingStation)를 받는다.
/// 연마 중(Grinding)에 올린 칼날은 집지 않고, 충분히 갈면(Ground) 일반 재료처럼 집어 회수한다.
/// 작업 모드 안의 클릭은 기존 탭 판정(ForgingController.Tap)을 그 작업대에만 쓴다.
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
    [Tooltip("3차 작업 연마대")]
    [SerializeField] WorkStation grind;
    [SerializeField] PlayerRig player;
    [Tooltip("모루 앞 설 자리와 NavMesh 사이 허용 거리(m). 더 떨어지면 설 수 없는 자리로 보고 들어가지 않음")]
    [SerializeField, Min(0.01f)] float spotTolerance = 0.1f;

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
        if (grind && OreAt == grind && aimed == AimKind.Material && forging.Step == ForgeStep.Grinding) aimed = station == grind ? AimKind.Station : AimKind.None;   // 연마 중인 칼날은 집지 않고 3차 작업 대상
        var action = AimRules.Decide(aimed, Hands, OreHot);
        if (grind && action == AimAction.Use && station == grind && !forging.OnGrinder && !(forging.CanGrind && HeldItem)) return AimAction.None;   // 칼날 없이는 안내도 없음
        return Reaches(action, station) ? action : AimAction.None;
    }

    bool Reaches(AimAction action, WorkStation station)
    {
        switch (action)
        {
            case AimAction.Use: return station == anvil ? reach.ToAnvil : grind && station == grind ? reach.ToGrind : reach.ToBarrel;
            case AimAction.PickTools: return reach.ToTools;
            case AimAction.PutDown: return reach.ToBench;
            default: return reach.ToOre;
        }
    }

    /// <summary>작업 모드로 들어간다. 이미 작업 중이거나 움직이는 중, 손이 닿지 않거나 모루 앞에 설 자리가 없으면 false.</summary>
    public bool Enter(WorkStation station)
    {
        if (Busy || Working || !Reaches(AimAction.Use, station)) return false;
        Pose? spot = null;
        if (station == anvil)
        {
            if (!AnvilSpot(out var pose)) return false;
            spot = pose;
        }
        else if (grind && station == grind)   // 연마대 앞 정해진 자리(칼날·숫돌·크랭크가 다 보이는 곳)
        {
            if (NavMesh.Raycast(player.transform.position, grind.Stand.position, out _, NavMesh.AllAreas)) return false;
            spot = new Pose(new Vector3(grind.Stand.position.x, player.transform.position.y, grind.Stand.position.z), grind.Stand.rotation);
        }
        StartCoroutine(Run(EnterRun(station, spot)));
        return true;
    }

    /// <summary>들어온 쪽 넓은 면 앞의 설 자리: NavMesh 위이고(모루와 겹치지 않음), 지금 자리에서 막힘 없이 가며, 거기서 모루에 손이 닿아야 한다.</summary>
    bool AnvilSpot(out Pose pose)
    {
        var feet = player.transform.position;
        if (!anvil.TryFacing(feet, out pose)) return false;
        if (!NavMesh.SamplePosition(pose.position, out var hit, spotTolerance, NavMesh.AllAreas)) return false;
        if (NavMesh.Raycast(feet, hit.position, out _, NavMesh.AllAreas)) return false;
        pose.position = new Vector3(hit.position.x, feet.y, hit.position.z);
        return reach.ToAnvilFrom(pose.position + player.EyeOffset);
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

    IEnumerator Run(IEnumerator steps)
    {
        _busy = true;
        yield return steps;
        _busy = false;
    }

    IEnumerator EnterRun(WorkStation station, Pose? spot)
    {
        Working = true;
        forging.Station = station.Stand;
        yield return framing.Enter(forging.LookTarget(station.Stand), station.WorkFov, spot);
        if (hand.Holding && station == anvil)
        {
            yield return hand.Put(motions.Rested(motions.AnvilRest));
            OreAt = anvil;
        }
        if (grind && station == grind && forging.CanGrind && HeldItem)
        {
            yield return forging.PutOnGrind(hand.Holding ? hand.Put(motions.GrindRest) : motions.OntoGrind());
            OreAt = grind;
        }
        if (NeedsOre && OreAt == station && station != grind) yield return forging.Resume();   // 두고 간 작업을 이어서(연마대는 칼날을 집지 않음)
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
        yield return forging.PutOnBench(hand.Holding ? hand.Put(motions.Rested(motions.BenchRest)) : motions.OntoBench());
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
