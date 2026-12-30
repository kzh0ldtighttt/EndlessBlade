using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>작업 모드 진입·종료와 자유 이동 중 집기·내려놓기. 입력 장치를 모르고, DesktopControls가 Enter·Leave·Handle을 부른다.
/// 모루는 들어온 쪽 넓은 면의 상판 가운데 앞으로 짧게 옮겨 서며 좌우축을 모루의 긴 축에 맞추고(설 자리가 없으면 들어가지 않음), 다른 작업대와 종료는 선 자리 그대로다.
/// 모루는 단조가 남았으면 망치를 든 때만 쓰고, 집게로 문 재료가 바로 두드릴 상태일 때 들어가 한 번에 모루에 올리고 망치를 대기시킨다(식었거나 모루 차례가 아니면 든 채 동작 불가음). 손님 검은 손잡이가 뿔 쪽에 놓이는 면에서는 쓰지 않는다. 연마대는 숫돌·크랭크가 오른쪽에 오는 넓은 면에서, 왼손 집게로 연마할 칼날을 물고 오른손에 맨손 재료가 없을 때만 쓴다.
/// 연마대 앞 자리로 옮겨 서서(취소되면 든 것 그대로), 오른손에 망치가 있으면 연마대 왼쪽(grindHammerRest)에 기대어 두고, 집게로 문 칼날을 숫돌 위로 옮기고 연마(GrindingStation)를 받으며,
/// 마치면 집게에 문 채 들어 올리고 크랭크를 놓은 뒤 기대어 둔 망치를 다시 든다.
/// 집게(왼손)·망치(오른손)는 하나씩 집고, 내려놓기는 한 번에 든 것을 모두 원래 자리에 둔다.
/// 작업 모드 안의 클릭은 모루의 타격 판정(ForgingController.Tap)으로 넘긴다.
/// 기름통은 담금질할 차례의 칼날을 집게로 물었을 때만 쓰고, E 한 번에 담금질까지 마치고 나온다.
/// 종료(E)하면 모루에 놓인 재료는 단조가 끝났든 아니든 집게로(집게가 없으면 맨손으로) 들고 나온다. 형태와 진행 상태는 그대로다.
/// 자유 이동 중에는 무엇을 조준하든 두 손에 든 것(재료·집게·망치·장작·파츠)을 모두 보는 쪽 바닥에 던져 놓을 수 있다(HandDrop). 정착할 때까지 이동·시점은 되고 집기·작업 진입은 안 된다(Dropping).
/// 가드·핸들·보석은 조립대 트레이나 바닥에서 집어 들고(PartCarry), 든 채 조립대에 쓰면 트레이에 되돌려 놓는다. 파츠를 든 동안은 다른 작업대에 들어가지 않는다.
/// 단조 한 단계를 마치거나 연마율이 100%가 되면(ForgingController.StageDone) 집게로 칼날을 들고 스스로 종료한다. 조립대는 E로 나올 때 칼날(집게)·검(오른손)을 들고 나오며,
/// 손잡이가 달린 검이면 세워 둔 도구는 조립대에 남아 따로 집는다. 자동 종료와 E는 같은 Leave를 쓰므로 회수는 한 번이다.
/// 장작은 빈 오른손으로 더미에서 한 개를 들어 화로에 넣고(가득이면 안내도 없음), 든 동안은 다른 작업대에 들어가지 않는다.
/// 염색대는 가드·손잡이를 갖춘 검을 오른손에 들었을 때만 쓰고, 검을 받침에 두고 색을 고른 뒤(DyeStation) 다시 들고 나온다.
/// 작업대에 던져 놓은 물건이 있으면 들어가기 전에 옆 바닥으로 치우고(StationClear, 자리가 없으면 들어가지 않음), 모루에 던져 둔 재료는 빈 집게로 들어갈 때 치우지 않고 물어 이어서 작업한다.
/// 광석은 여러 개(OreSet)이고, 손대지 않은 광석은 작업대 원래 자리에, 완성 칼날과 수리 중인 손님 검(임시)은 진열대 칼날 자리(최대 3개)에 놓는다.
/// 손님이 맡긴 완제품은 맨손으로도 집게로도 손잡이를 쥐고(제작 검은 손잡이가 달리면 맨손만), 맨손으로 든 채 집게를 집으면 집게로 넘긴다.
/// 지금 재료를 진열대나 바닥에 내려놓았을 때만 다른 광석·칼날을 집어 이어 간다(재료마다 진행 상태 따로).</summary>
public class WorkMode : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] ForgingMotions motions;
    [SerializeField] WorkFraming framing;
    [Tooltip("작업대의 광석들")]
    [SerializeField] OreSet ores;
    [SerializeField] HandCarry hand;
    [Tooltip("장작 들기·화로에 넣기")]
    [SerializeField] LogCarry logs;
    [SerializeField] ForgeFuel fuel;
    [SerializeField] WorkStation bench;
    [Tooltip("집게·망치의 원래 자리(도구 진열대)")]
    [SerializeField] WorkStation toolRack;
    [SerializeField] ArmReach reach;
    [Tooltip("든 것을 모두 바닥에 던져 놓기")]
    [SerializeField] HandDrop dropping;
    [Tooltip("가드·핸들·보석 들기와 바닥의 파츠")]
    [SerializeField] PartCarry parts;
    [Tooltip("던져 놓은 물건")]
    [SerializeField] LooseItems loose;
    [Tooltip("작업 전에 작업면의 임시 물건 치우기")]
    [SerializeField] StationClear clearing;
    [SerializeField] WorkStation anvil;
    [Tooltip("담금질 기름통(E 한 번에 담금질까지 하고 스스로 종료)")]
    [SerializeField] WorkStation barrel;
    [Tooltip("3차 작업 연마대")]
    [SerializeField] WorkStation grind;
    [Tooltip("연마 중 망치를 기대어 세워 둘 자세(망치 루트, 플레이어 기준 연마대 왼쪽). 작업대 원래 자리와 별개")]
    [SerializeField] Transform grindHammerRest;
    [Tooltip("조립대(연마를 마친 칼날에 가드·보석). 비우면 없음")]
    [SerializeField] AssemblyBench assembly;
    [Tooltip("염색대(완성 검의 가드·손잡이 색). 비우면 없음")]
    [SerializeField] DyeStation dye;
    [Tooltip("도안서(E = 지금 광석의 도안 넘기기, 작업 모드 없음). 비우면 없음")]
    [SerializeField] DesignLectern lectern;
    [SerializeField] PlayerRig player;
    [Tooltip("2D 조수(E 상호 작용이 닿는 거리 판정). 볼 꼬집기는 지금 부르지 않음")]
    [SerializeField] AssistantPinch assistant;
    [Tooltip("보조에게 일을 시키는 화면(E 상호 작용)")]
    [SerializeField] AssistantMenu assistantMenu;
    [Tooltip("모루 앞 설 자리와 NavMesh 사이 허용 거리(m). 더 떨어지면 설 수 없는 자리로 보고 들어가지 않음")]
    [SerializeField, Min(0.01f)] float spotTolerance = 0.1f;

    bool _busy;
    WorkStation _at;   // 마지막으로 들어간 작업대
    WorkStation _tongsAt, _hammerAt;   // 도구를 마지막으로 세워 둔 작업대(Parked일 때만 의미 있음)
    OreView ore => ores.Current;

    public bool Working { get; private set; }
    public bool Busy => _busy || forging.Busy || (assistant && assistant.Running) || (assembly && assembly.Busy);
    /// <summary>놓은 물건이 날아가 정착하는 중(이동·시점은 됨).</summary>
    public bool Dropping => dropping.Active;
    public AssemblyBench Assembly => assembly;
    /// <summary>조립대 작업 모드(들어가는 중부터 나올 때까지).</summary>
    public bool Assembling => Working && IsAssembly(_at);
    public DyeStation Dye => dye;
    /// <summary>염색대 작업 모드(들어가는 중부터 나올 때까지).</summary>
    public bool Dyeing => Working && IsDye(_at);
    /// <summary>모루 작업 모드(들어가는 중부터 나올 때까지).</summary>
    public bool AtAnvil => Working && _at == anvil;
    /// <summary>담금질 자동 진행 중(진입 → 담그기 → 복귀, 입력을 받지 않음).</summary>
    public bool Quenching => Working && _at == barrel;
    /// <summary>연마대 작업 모드(크랭크와 상관없이 들어가는 중부터 나올 때까지).</summary>
    public bool Grinding => Working && grind && _at == grind;
    bool IsAssembly(WorkStation station) => assembly && station == assembly.Station;
    bool IsDye(WorkStation station) => dye && station == dye.Station;
    bool IsLectern(WorkStation station) => lectern && station == lectern.Station;
    /// <summary>재료를 두는 진열대(작업 모드 없음).</summary>
    public WorkStation Bench => bench;
    /// <summary>집게·망치의 원래 자리(작업 모드 없음).</summary>
    public WorkStation ToolRack => toolRack;
    /// <summary>지금 다루는 광석.</summary>
    public OreView CurrentOre => ore;
    /// <summary>재료가 놓인 작업대(들고 있으면 의미 없음).</summary>
    public WorkStation OreAt => ores.At;
    /// <summary>재료 보관대(재료를 놓지 않음).</summary>
    public WorkStation Storage => ores.Storage;
    /// <summary>터치 콜라이더의 광석(없으면 null).</summary>
    public OreView FindOre(Collider touch) => ores.Find(touch);
    /// <summary>광석 target이 놓인 작업대(들고 있으면 null).</summary>
    public WorkStation RestOf(OreView target) => ores.AtOf(target);
    public bool OreHot => forging.IsHot;
    public HandState Hands
    {
        get
        {
            var h = HandState.Empty;
            if (motions.Tongs.InHand) h |= motions.Tongs.Holding ? HandState.Tongs | HandState.TongsMaterial : HandState.Tongs;
            if (motions.Hammer.InHand) h |= HandState.Hammer;
            if (hand.Holding) h |= HandState.HandMaterial;
            if (logs.Holding) h |= HandState.Log;
            if (parts.Count > 0) h |= parts.OnPalm ? HandState.PartStack : HandState.Part;
            return h;
        }
    }
    /// <summary>손이나 집게에 들린 감상 가능한 물체(빈손·빈 집게·도구뿐이면 null).</summary>
    public Transform HeldItem => motions.Tongs.Holding || hand.Holding ? ore.transform : null;
    public Collider TongsTouch => motions.Tongs.Touch;
    public Collider HammerTouch => motions.Hammer.Touch;
    /// <summary>놓인 집게·망치가 있는 작업대(원래 자리 = 도구 진열대, 세워 두었으면 그 작업대, 바닥이면 null).</summary>
    public WorkStation TongsAt => motions.Tongs.Parked ? _tongsAt : motions.Tongs.Dropped ? null : toolRack;
    public WorkStation HammerAt => motions.Hammer.Parked ? _hammerAt : motions.Hammer.Dropped ? null : toolRack;
    /// <summary>판정 상자가 조립대 트레이의 파츠임.</summary>
    public bool OnTray(Collider touch) => assembly && assembly.PickOf(touch) != null;
    /// <summary>들어가는 사이 재료가 식거나 길이 막혀 모루에 올리지 못하고 도로 나옴(동작 불가음).</summary>
    public event System.Action AnvilRefused;
    /// <summary>마지막 Enter·Handle이 임시 물건을 치울 자리가 없거나 모루 앞에 설 수 없어 취소됨(동작 불가음).</summary>
    public bool ClearFailed { get; private set; }
    /// <summary>판정 상자가 설비 위에 던져 놓은 물건이면 그 설비(아니면 null).</summary>
    public WorkStation StationUnder(Collider touch) => loose.StationUnder(touch);

    /// <summary>station에서 지금 바로 가공을 시작할 수 있음: 위에 얹힌 임시 물건을 조준해도 집기보다 작업이 먼저.</summary>
    public bool ReadyToWork(WorkStation station) =>
        station && (station == anvil ? (HeldItem ? forging.NeedsHammer : LooseOnAnvil()) : station == grind || IsAssembly(station) || IsDye(station)) && Usable(station) && Reaches(AimAction.Use, station);

    /// <summary>아무 재료도 들지 않았을 때, 모루에 던져 놓은 두드릴 재료(없으면 null). 집게를 들었으면 물어 바로 작업하고, 없으면 모루를 쓰지 못한다(치우지도 않음).</summary>
    OreView LooseOnAnvil()
    {
        if (HeldItem) return null;
        OreView found = null;
        for (int i = 0; i < ores.Count; i++)
        {
            var o = ores[i];
            if (o.HandOnly || !ores.OnFloor(o) || !ores.CanSelect(o) || !forging.NeedsHammerOf(o) || loose.StationUnder(o.Touch) != anvil) continue;
            if (o == ore) return o;
            found ??= o;
        }
        return found;
    }

    /// <summary>판정 상자의 바닥 장작(없으면 null).</summary>
    public Transform FindLog(Collider touch) => logs.Find(touch);
    /// <summary>판정 상자가 바닥의 파츠임.</summary>
    public bool OnFloorPart(Collider touch) => parts.Floor.Find(touch) != null;
    /// <summary>판정 상자가 지금 집을 대상이 되는 조립대 트레이의 파츠임(조립할 칼날을 들었으면 조립대 사용이 먼저라 대상이 아님).</summary>
    public bool OnTrayPart(Collider touch) => assembly && assembly.PickOf(touch) != null && (parts.Count > 0 || !Usable(assembly.Station));
    /// <summary>바닥에 떨어뜨린 도구·장작·파츠가 body와 겹침(재료는 OreSet.FloorBlocked).</summary>
    public bool FloorBlocked(in Footprint body) =>
        (motions.Tongs.Dropped && Footprint.OnFloor(TongsTouch.bounds.min.y) && body.Overlaps(Footprint.Of((BoxCollider)TongsTouch))) || (motions.Hammer.Dropped && Footprint.OnFloor(HammerTouch.bounds.min.y) && body.Overlaps(Footprint.Of((BoxCollider)HammerTouch))) || logs.FloorBlocked(body) || parts.Floor.Overlap(body);

    bool NeedsTools => forging.Step != ForgeStep.SelectTongs && !forging.IsDone && !motions.Tongs.InHand;
    bool NeedsOre => motions.Tongs.InHand && !motions.Tongs.Holding && !forging.IsDone && !(forging.Step == ForgeStep.PickOre && OreAt == bench);

    /// <summary>조준한 대상에 지금 할 일. 손이 닿지 않으면 None(안내도 실행도 없음). target = 조준한 광석(재료를 조준했을 때), log = 조준한 바닥 장작, part = 조준한 파츠.</summary>
    public AimAction Decide(AimKind aimed, WorkStation station, OreView target = null, Transform log = null, Collider part = null)
    {
        if (parts.Count > 0 && aimed == AimKind.Station && IsAssembly(station)) return StoreOrNone;
        if (!target) target = ore;
        if (aimed == AimKind.Material && !ores.CanSelect(target)) return AimAction.None;   // 지금 재료를 모루·연마대에 둔 채로는 다른 광석을 집지 않음
        if (aimed == AimKind.Station && station == barrel && Hands == HandState.Empty)   // 빈손: 쓴 기름만 갈 수 있음
            return motions.Barrel.Oil.Used && Reaches(AimAction.ChangeOil, station) ? AimAction.ChangeOil : AimAction.None;
        var action = AimRules.Decide(aimed, Hands, target == ore ? OreHot : forging.IsHotOre(target), aimed == AimKind.Material && target.HandOnly);
        if (aimed == AimKind.Part && (action == AimAction.None || parts.Full)) return parts.Count > 0 && !OnFloorPart(part) ? StoreOrNone : AimAction.None;   // 더 못 집으면 트레이에는 되돌려 놓기만
        if (action == AimAction.AddFuel && !fuel.CanAdd) return AimAction.None;   // 가득
        if (action == AimAction.PickLog && !log && !logs.Stocked) return AimAction.None;   // 빈 더미
        if (action == AimAction.Use && !Usable(station)) return AimAction.None;   // 도구·칼날이 갖춰지지 않으면 안내도 없음
        return Reaches(action, station, target, log, part) ? action : AimAction.None;
    }

    AimAction StoreOrNone => parts.CanStore && Reaches(AimAction.StorePart, assembly.Station) ? AimAction.StorePart : AimAction.None;

    /// <summary>든 재료를 진열대에 놓을 자리: 손대지 않은 덩어리(원래 자리)나 완성 칼날·손님 검(진열 자리). 없으면 false.</summary>
    bool PutPose(WorkStation station, out Pose pose, out bool slot)
    {
        pose = default;
        slot = true;
        if (station != bench) return false;
        if (ores.OnLoan) return ores.FreeSlot(out pose);   // 손님 검은 수리 중 언제든 임시로(완료 아님: ForgingSession.CanComplete)
        if (forging.Pristine && !ore.IsLong) { pose = ore.Home; slot = false; return true; }
        return (forging.CanComplete || forging.IsDone) && ores.FreeSlot(out pose);
    }

    /// <summary>모루에 올릴(또는 둔) 손님 검의 손잡이가 지금 선 쪽에서는 뿔을 향함(가드·손잡이가 모루를 뚫음).</summary>
    bool HiltOverHorn => (LooseOnAnvil() is OreView waiting ? waiting == ores.Loan : ores.OnLoan && (HeldItem || OreAt == anvil)) && anvil.TryFacing(player.transform.position, out var stand) && anvil.TowardHorn(motions.AnvilRootFrom(stand));

    bool AnvilReady => LooseOnAnvil() ? motions.Tongs.InHand && motions.Hammer.InHand : motions.Hammer.InHand || !forging.NeedsHammer;

    /// <summary>올릴 재료(모루에 던져 둔 것이나, 집게를 들고 문 것·맨손에 든 것)를 지금은 두드릴 수 없음: 덜 달궜거나 모루 차례가 아님.</summary>
    bool Unworkable => LooseOnAnvil() is OreView waiting ? !forging.CanAnvilOf(waiting) : HeldItem && motions.Tongs.InHand && !forging.CanAnvil;

    /// <summary>모루를 쓸 준비는 됐는데 재료를 두드릴 수 없거나 손님 검의 손잡이가 뿔 쪽이라 들어갈 수 없음(E를 누른 순간 동작 불가음).</summary>
    public bool AnvilBlocks(AimKind aimed, WorkStation station) =>
        aimed == AimKind.Station && station == anvil && !logs.Holding && parts.Count == 0 && AnvilReady && (HiltOverHorn || (Unworkable && motions.Hammer.InHand)) && reach.ToAnvil;   // 망치 없는 모루는 소리 없이 무시

    /// <summary>칼날을 들었는데 기름을 다 써서 담글 수 없음(E를 누른 순간 동작 불가음).</summary>
    public bool OilBlocks(AimKind aimed, WorkStation station) =>
        aimed == AimKind.Station && station == barrel && HeldItem && ore.IsLong && motions.Barrel.Oil.Spent && reach.ToBarrel;

    /// <summary>모루: 단조가 남았으면 망치를 들었을 때만, 손님 검은 손잡이가 뿔 반대쪽에 놓이는 면에서만. 연마대: 왼손 집게로 연마할 칼날을 물고 오른손에 맨손 재료가 없을 때만(망치는 진입 뒤 기대어 둠).</summary>
    bool Usable(WorkStation station)
    {
        if ((logs.Holding || parts.Count > 0) && !IsLectern(station)) return false;
        if (station == anvil) return AnvilReady && !HiltOverHorn && !Unworkable;
        if (station == barrel) return motions.Tongs.Holding && forging.CanQuench && !motions.Barrel.Oil.Spent;   // 담금질할 차례의 칼날을 물었고 기름이 남았을 때만
        if (IsLectern(station)) return lectern.CanChange;   // 첫 타격 뒤엔 안내도 없음
        if (grind && station == grind) return forging.CanGrind && motions.Tongs.Holding && !hand.Holding && (ores.OnLoan || !ore.Design.IsSpecial);   // 특수 검은 수리 의뢰로 맡았을 때만
        if (IsAssembly(station)) return ore.IsLong && !ores.OnLoan && forging.CanAssemble && (motions.Tongs.Holding || hand.Holding || OreAt == station);   // 담금질을 마친 칼날(연마율 무관)을 들었거나 이미 받침에 있음
        if (IsDye(station)) return hand.Holding && !ores.OnLoan && forging.CanAssemble && dye.Accepts(ore);   // 가드·손잡이를 갖춘 검을 오른손에 들었을 때만
        return true;
    }

    // 도안서는 집는 것이 없어 팔 길이를 보지 않는다: 조준 거리(AimSelector.reach) 안이면 도안 아이콘과 E가 함께 된다
    bool Reaches(AimAction action, WorkStation station, OreView target = null, Transform log = null, Collider part = null)
    {
        switch (action)
        {
            case AimAction.Use: return station == anvil ? reach.ToAnvil : grind && station == grind ? reach.ToGrind && grind.Beside(player.transform.position) : IsAssembly(station) ? reach.ToPoint(assembly.Cradle.position) && assembly.Station.Beside(player.transform.position) : IsDye(station) ? reach.ToPoint(dye.Cradle.position) && station.Beside(player.transform.position) : IsLectern(station) ? true : reach.ToBarrel;
            case AimAction.ChangeOil: return reach.ToBarrel;
            case AimAction.PickTongs: return reach.ToTongs;
            case AimAction.PickHammer: return reach.ToHammer;
            case AimAction.PutDown: return HeldItem ? PutPose(station, out var rest, out _) && reach.ToRest(motions.Rested(rest)) : station == toolRack && reach.ToTools;
            case AimAction.Interact: return assistant && assistant.Near && reach.Sees(assistant.CheekPoint);
            case AimAction.PickLog when log: return reach.ToFloor(log.position);
            case AimAction.PickLog:
            case AimAction.ReturnLog: return reach.ToPoint(logs.PilePoint);
            case AimAction.AddFuel: return reach.ToPoint(logs.MouthPoint) && reach.Sees(logs.MouthPoint);   // 화로 뒤나 벽 너머에서는 안 됨
            case AimAction.PickPart: return part && (OnFloorPart(part) ? reach.ToFloor(part.bounds.center) : reach.ToPoint(part.bounds.center));
            case AimAction.StorePart: return reach.ToPoint(assembly.Cradle.position);
            default: return reach.ToOreOf(target ? target : ore);
        }
    }

    /// <summary>작업 모드로 들어간다. 이미 작업 중이거나 움직이는 중, 손이 닿지 않거나 모루 앞에 설 자리가 없으면 false.</summary>
    public bool Enter(WorkStation station)
    {
        ClearFailed = false;
        if (Busy || Dropping || Working || !Usable(station) || !Reaches(AimAction.Use, station)) return false;
        if (IsLectern(station)) { lectern.Next(); return true; }   // 도안만 넘김(작업 모드 없음)
        Pose? spot = null;
        if (station == anvil)
        {
            if (!AnvilSpot(out var pose)) { ClearFailed = true; return false; }
            spot = pose;
        }
        else if ((grind && station == grind) || IsAssembly(station) || IsDye(station))
        {
            if (!FixedSpot(station, out var pose)) return false;
            spot = pose;
        }
        if (spot is Pose p && player.Blocked(player.transform.position, p.position)) { ClearFailed = station == anvil; return false; }   // 설 자리까지 조수가 막고 있음
        var waiting = station == anvil ? LooseOnAnvil() : null;
        if (!clearing.Plan(station, waiting, spot, null)) { ClearFailed = true; return false; }
        if (waiting) forging.Select(waiting);
        StartCoroutine(Run(Cleared(station == barrel ? QuenchRun() : EnterRun(station, spot, waiting))));
        return true;
    }

    /// <summary>임시 물건을 치운 뒤 next(Plan이 끝난 뒤 부를 것).</summary>
    IEnumerator Cleared(IEnumerator next)
    {
        if (clearing.Any) yield return clearing.Run(!motions.Hammer.InHand && !hand.Holding && !logs.Holding && parts.Count == 0, !motions.Tongs.InHand && !parts.OnPalm);
        yield return next;
    }

    /// <summary>연마대 앞 정해진 자리(칼날·숫돌·크랭크가 다 보이는 곳, 연마·숫돌 폭 편집 공용): 손이 닿는 넓은 면 쪽에 서 있고 지금 자리에서 막힘 없이 가야 한다.</summary>
    public bool GrindSpot(out Pose spot)
    {
        spot = default;
        return grind && reach.ToGrind && FixedSpot(grind, out spot);
    }

    /// <summary>작업대의 정해진 설 자리(연마대·조립대): 쓸 수 있는 면 쪽에 서 있고 지금 자리에서 막힘 없이 가야 한다.</summary>
    bool FixedSpot(WorkStation station, out Pose spot)
    {
        spot = default;
        var feet = player.transform.position;
        if (!station.Beside(feet) || NavMesh.Raycast(feet, station.Stand.position, out _, NavMesh.AllAreas)) return false;
        spot = new Pose(new Vector3(station.Stand.position.x, feet.y, station.Stand.position.z), station.Stand.rotation);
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

    void Update()
    {
        if (Working && !Busy && forging.StageDone) Leave();   // E와 겹쳐도 먼저 시작한 쪽이 Busy라 한 번만
    }

    /// <summary>작업을 마치고 자유 이동으로. 동작 중이면 false(끝난 뒤 다시 부를 것).</summary>
    public bool Leave()
    {
        if (Busy || !Working) return false;
        StartCoroutine(Run(LeaveRun()));
        return true;
    }

    /// <summary>조준 결과대로 재료나 도구를 집거나 진열대에 내려놓는다(station = 조준한 작업대, target = 조준한 광석, log = 조준한 바닥 장작, part = 조준한 파츠).</summary>
    public bool Handle(AimAction action, WorkStation station = null, OreView target = null, Transform log = null, Collider part = null)
    {
        ClearFailed = false;
        if (Busy || Dropping || Working || !Reaches(action, station, target, log, part)) return false;
        if (action == AimAction.Interact) { assistantMenu.Open(); return true; }
        if (action == AimAction.ChangeOil) { motions.Barrel.Oil.Change(); return true; }
        if ((action == AimAction.PickByHand || action == AimAction.PickWithTongs) && target && !forging.Select(target)) return false;
        if (action == AimAction.PickLog) { StartCoroutine(Run(logs.Take(log))); return true; }
        if (action == AimAction.PickPart) { StartCoroutine(Run(parts.Take(part))); return true; }
        if (action == AimAction.StorePart) { StartCoroutine(Run(parts.Store())); return true; }
        if (action == AimAction.ReturnLog) { StartCoroutine(Run(logs.Return())); return true; }
        if (action == AimAction.AddFuel)
        {
            if (!fuel.Reserve()) return false;
            StartCoroutine(Run(logs.Feed(fuel.Land)));
            return true;
        }
        if (action == AimAction.PutDown && HeldItem && PutPose(station, out var rest, out _))   // 놓을 자리에 던져 둔 물건부터 치움
        {
            if (!clearing.Plan(station, null, null, Footprint.At(SetDownSpot.SizeOf(HeldItem), motions.Rested(rest)))) { ClearFailed = true; return false; }
            StartCoroutine(Run(Cleared(PutRun(station))));
            return true;
        }
        StartCoroutine(Run(action == AimAction.PutDown ? PutRun(station) : PickRun(action)));
        return true;
    }

    /// <summary>작업 모드에서 화면의 한 점을 눌러 작업한다.</summary>
    public void Press(Vector2 screen) => Press(forging.RayAt(screen));

    /// <summary>작업 모드에서 월드 광선으로 누른다.</summary>
    public void Press(Ray ray)
    {
        if (assembly && assembly.Active) { if (!Busy) assembly.Click(ray); return; }
        if (Working && !Busy && !forging.IsDone && !NeedsTools && !NeedsOre) forging.Tap(ray);
    }

    static Pose PoseOf(Transform t) => new Pose(t.position, t.rotation);

    IEnumerator Run(IEnumerator steps)
    {
        _busy = true;
        yield return steps;
        _busy = false;
    }

    /// <param name="waiting">모루에 던져 둔 재료(들어가면서 집게로 뭄)</param>
    IEnumerator EnterRun(WorkStation station, Pose? spot, OreView waiting = null)
    {
        Working = true;
        _at = station;
        forging.Station = station.Stand;
        yield return framing.Enter(IsAssembly(station) ? assembly.LookPoint : IsDye(station) ? dye.LookPoint : forging.LookTarget(station.Stand), station.WorkFov, spot);
        if (framing.Cancelled)   // 옮겨 서는 도중 조수가 막음: 작업 모드 없이 원래 시선·화각으로
        {
            if (station == anvil) AnvilRefused?.Invoke();
            forging.Station = null;
            yield return framing.Exit();
            Working = false;
            yield break;
        }
        if (waiting) yield return TakeOre(true);
        if (hand.Holding && station == anvil)
        {
            yield return hand.Put(motions.Rested(motions.AnvilRest));
            ores.At = anvil;
        }
        if (motions.Tongs.InHand && IsAssembly(station)) _tongsAt = station;
        if (motions.Hammer.InHand && (station == grind || IsAssembly(station))) _hammerAt = station;
        if (grind && station == grind && motions.Hammer.InHand) yield return motions.ParkHammer(new Pose(grindHammerRest.position, grindHammerRest.rotation));   // 오른손을 비워 크랭크를 쥠
        if (grind && station == grind && forging.CanGrind && motions.Tongs.Holding) yield return forging.PutOnGrind(motions.OntoGrind());   // 칼날은 계속 집게에 물림
        if (IsAssembly(station))   // 든 칼날을 받침에 눕혀 놓고(이미 있으면 그대로) 조립
        {
            if (OreAt != station)
            {
                var rest = motions.TipRight(assembly.Cradle);
                yield return hand.Holding ? hand.Put(motions.Rested(rest)) : motions.PlaceOn(rest);
                ores.Place(station, null);
            }
            yield return motions.ParkTools(PoseOf(assembly.TongsRest), PoseOf(assembly.HammerRest));   // 두 손을 비워 조립
            assembly.Begin(ore);
            yield break;
        }
        if (IsDye(station))   // 든 검을 받침에 눕히고 색을 고름(왼손 도구는 든 채)
        {
            yield return hand.Put(motions.Rested(motions.TipRight(dye.Cradle)));
            ores.Place(station, null);
            dye.Begin(ore);
            yield break;
        }
        if (NeedsOre && OreAt == station && station != grind) yield return forging.Resume();   // 두고 간 작업을 이어서(연마대는 칼날을 집지 않음)
        if (station != anvil || !motions.Tongs.Holding || forging.OreOnAnvil) yield break;
        yield return forging.PutOnAnvil();   // 클릭 없이 바로 올리고 망치 대기까지
        if (forging.OreOnAnvil) yield break;
        AnvilRefused?.Invoke();
        yield return LeaveRun();
    }

    /// <summary>기름통: 들어가서 담그고 식혀 꺼낸 뒤 바로 나온다. 한 동작이라 그동안 E·클릭은 Busy로 막힌다.</summary>
    IEnumerator QuenchRun()
    {
        yield return EnterRun(barrel, null);
        if (!Working) yield break;   // 들어가지 못함
        yield return forging.Quench();
        motions.Barrel.Oil.Dip();
        yield return LeaveRun();
    }

    IEnumerator LeaveRun()
    {
        if (_at == anvil && (forging.OreOnAnvil || OreAt == anvil))   // 단조가 끝났든 아니든 모루에 남기지 않음
        {
            while (ore.IsMorphing || ore.Shake.Shaking || (forging.StageDone && !ore.IsFinished)) yield return null;   // 마지막 변형이 끝난 뒤, 떨림이 자리를 되돌리지 않게 멎은 뒤
            if (motions.Tongs.Holding)
            {
                if (forging.OreOnAnvil)
                {
                    forging.OreLifted();
                    yield return motions.LiftFromAnvil();
                }
                ores.Lift();
            }
            else yield return TakeOre(motions.Tongs.InHand && !ore.HandOnly);   // 맨손으로 올려 둔 재료
        }
        if (forging.OnGrinder)   // 집게에 문 칼날을 숫돌에서 들어 올림
        {
            forging.OreLifted();
            yield return motions.LiftFromGrind();
        }
        if (dye && dye.Active)   // 검을 다시 오른손에
        {
            dye.End();
            yield return TakeOre(false);
        }
        bool assembling = assembly && assembly.Active;
        bool byHand = assembling && (ore.HandOnly || TongsAt != _at);   // 손잡이가 달린 검, 또는 집게 없이 맨손으로 들고 온 칼날
        if (assembling) assembly.End();
        if (!byHand) yield return motions.UnparkTools(TongsAt == _at, HammerAt == _at);   // 연마대에 기대어 둔 망치(크랭크를 놓은 뒤)·조립대에 세워 둔 집게·망치
        if (assembling) yield return TakeOre(!byHand);
        forging.Station = null;
        yield return framing.Exit();
        Working = false;
    }

    /// <summary>든 재료를 먼저(원래 자리·진열 자리), 재료가 없으면 들고 있는 도구를 모두 각자 원래 자리에 둔다.</summary>
    IEnumerator PutRun(WorkStation station)
    {
        if (!HeldItem) { yield return motions.PutToolsDown(); yield break; }
        PutPose(station, out var rest, out bool slot);
        var place = hand.Holding ? hand.Put(motions.Rested(rest)) : motions.PlaceOn(rest);
        yield return station == bench ? forging.PutOnBench(place) : place;   // 작업대에 놓을 때만 완료 판정
        ores.Place(station, slot ? rest : (Pose?)null);
    }

    /// <summary>두 손에 든 것을 모두 보는 쪽 바닥에 던져 놓는다(완료 판정 없음). 빈손이거나 하나라도 떨어질 자리가 없으면 모두 든 채 false.</summary>
    public bool Drop() => !Busy && !Working && Hands != HandState.Empty && dropping.Begin();

    /// <summary>든 칼날·검을 rest(창구 받침)에 내려놓고 done을 부른다(판매). 놓는 동안 Busy. 들고 있지 않거나 움직이는 중이면 false.</summary>
    public bool HandOver(Pose rest, System.Action done)
    {
        if (!CanHandOver(rest)) return false;
        StartCoroutine(Run(HandOverRun(rest, done)));
        return true;
    }

    /// <summary>든 것을 rest에 내려놓을 수 있음(움직이는 중이 아니고 손이 닿음, 내려놓기와 같은 거리 판정).</summary>
    public bool CanHandOver(Pose rest) => !Busy && !Dropping && HeldItem && reach.ToRest(motions.Rested(rest));

    IEnumerator HandOverRun(Pose rest, System.Action done)
    {
        yield return hand.Holding ? hand.Put(motions.Rested(rest)) : motions.PlaceOn(rest);
        done();
    }

    IEnumerator PickRun(AimAction action)
    {
        if (action == AimAction.PickTongs)
        {
            yield return forging.TakeTongs();
            if (hand.Holding && ores.OnLoan) yield return HandToTongs();   // 손님 검은 집게로 물어야 공정을 할 수 있음
            yield break;
        }
        if (action == AimAction.PickHammer) { yield return motions.TakeHammer(); yield break; }
        yield return TakeOre(action == AimAction.PickWithTongs);
    }

    /// <summary>오른손에 든 검의 손잡이를 집게로 문 뒤 오른손을 뗀다.</summary>
    IEnumerator HandToTongs()
    {
        yield return motions.Grip(true);
        yield return hand.LetGo();
        yield return motions.Raise();
    }

    /// <summary>놓인 재료를 집게(왼손) 또는 맨손(오른손)으로 집어 들고 놓인 곳 기록을 비운다.</summary>
    IEnumerator TakeOre(bool byTongs)
    {
        if (byTongs) yield return forging.LiftOre();
        else
        {
            forging.OreLifted();
            yield return hand.Take(ore);
        }
        ores.Lift();
    }
}
