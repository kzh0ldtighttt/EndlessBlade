/// <summary>화면 중앙이 가리키는 대상.</summary>
public enum AimKind { None, Station, Display, Material, Tongs, Hammer, Assistant, Bell, Woodpile, Forge, FallenLog, Part }
/// <summary>두 손에 든 것(겹쳐 가짐): 왼손 집게(물고 있는 재료), 오른손 망치, 맨손으로 든 재료, 장작, 또는 파츠 하나(Part). 왼손바닥에 쌓은 파츠(PartStack).</summary>
[System.Flags]
public enum HandState { Empty = 0, Tongs = 1, Hammer = 2, TongsMaterial = 4, HandMaterial = 8, Log = 16, Part = 32, PartStack = 64 }
public enum AimAction { None, Use, PickByHand, PickWithTongs, PickTongs, PickHammer, PutDown, Interact, PickLog, ReturnLog, AddFuel, PickPart, StorePart, ChangeOil }

/// <summary>1인칭 자유 이동에서 조준 대상·손 상태·재료 온도로 E의 동작 하나를 정한다(씬과 무관한 순수 로직).
/// 안내와 실행이 같은 결과를 쓰므로 표시와 동작이 어긋나지 않는다. 조준한 대상에 할 일이 없으면 None이고 뒤의 대상으로 넘어가지 않는다.
/// 집게는 왼손, 망치는 오른손에만 들고 하나씩 집는다. 맨손으로 재료·장작을 드는 손은 오른손이다.
/// 파츠는 첫 하나를 빈 오른손으로 집고, 두 번째부터는 왼손이 비어 있어야(또는 이미 파츠를 쌓고 있어야) 오른손으로 집어 왼손바닥에 쌓는다.</summary>
public static class AimRules
{
    const HandState RightHand = HandState.Hammer | HandState.HandMaterial | HandState.Log | HandState.Part;

    /// <param name="hilted">조준한 재료가 손잡이가 달린 검: 오른손(망치·맨손 재료)이 비어 있을 때만 맨손으로 집는다(왼손 빈 집게는 상관없음).</param>
    public static AimAction Decide(AimKind aimed, HandState hands, bool hot, bool hilted = false)
    {
        switch (aimed)
        {
            case AimKind.Material when hilted: return hot || Has(hands, RightHand | HandState.TongsMaterial) ? AimAction.None : AimAction.PickByHand;
            case AimKind.Station: return AimAction.Use;
            case AimKind.Display: return (hands & ~(HandState.Log | HandState.Part | HandState.PartStack)) == HandState.Empty ? AimAction.None : AimAction.PutDown;   // 진열대는 작업 모드가 없고 든 것을 내려놓기만
            case AimKind.Tongs: return Has(hands, HandState.Tongs | HandState.PartStack) ? AimAction.None : AimAction.PickTongs;
            case AimKind.Hammer: return Has(hands, RightHand) ? AimAction.None : AimAction.PickHammer;
            case AimKind.Material when Has(hands, HandState.Tongs): return Has(hands, HandState.TongsMaterial) ? AimAction.None : AimAction.PickWithTongs;
            case AimKind.Material when hands == HandState.Empty && !hot: return AimAction.PickByHand;
            case AimKind.Assistant: return (hands & ~(HandState.Tongs | HandState.TongsMaterial | HandState.Hammer)) == HandState.Empty ? AimAction.Interact : AimAction.None;   // 도구(집게에 문 재료 포함)를 든 채로도 메뉴를 염
            case AimKind.Woodpile: return Has(hands, HandState.Log) ? AimAction.ReturnLog : Has(hands, RightHand) ? AimAction.None : AimAction.PickLog;
            case AimKind.FallenLog: return Has(hands, RightHand) ? AimAction.None : AimAction.PickLog;
            case AimKind.Part: return Has(hands, RightHand & ~HandState.Part) || (Has(hands, HandState.Part) && Has(hands, HandState.Tongs)) ? AimAction.None : AimAction.PickPart;
            case AimKind.Forge: return Has(hands, HandState.Log) ? AimAction.AddFuel : AimAction.None;
            default: return AimAction.None;
        }
    }

    public static bool Has(HandState hands, HandState any) => (hands & any) != 0;

    /// <summary>재료·도구가 놓인 작업대의 판정 상자 안에 있으면 상자가 먼저 맞아도 재료·도구를 고르고, 아니면 가까운 쪽을 고른다.</summary>
    public static bool ItemWins(float itemDistance, float stationDistance, bool restsOnStation) => restsOnStation || itemDistance <= stationDistance;
}
