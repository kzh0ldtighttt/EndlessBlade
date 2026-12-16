/// <summary>화면 중앙이 가리키는 대상.</summary>
public enum AimKind { None, Station, Display, Material, Tools }
public enum HandState { Empty, Material, Tools, ToolsWithMaterial }
public enum AimAction { None, Use, PickByHand, PickWithTongs, PickTools, PutDown }

/// <summary>1인칭 자유 이동에서 조준 대상·손 상태·재료 온도로 E의 동작 하나를 정한다(씬과 무관한 순수 로직).
/// 안내와 실행이 같은 결과를 쓰므로 표시와 동작이 어긋나지 않는다. 조준한 대상에 할 일이 없으면 None이고 뒤의 대상으로 넘어가지 않는다.</summary>
public static class AimRules
{
    public static AimAction Decide(AimKind aimed, HandState hands, bool hot)
    {
        switch (aimed)
        {
            case AimKind.Station: return AimAction.Use;
            case AimKind.Display: return hands == HandState.Empty ? AimAction.None : AimAction.PutDown;   // 진열대는 작업 모드가 없고 든 것을 내려놓기만
            case AimKind.Tools: return hands == HandState.Empty ? AimAction.PickTools : AimAction.None;
            case AimKind.Material when hands == HandState.Tools: return AimAction.PickWithTongs;
            case AimKind.Material when hands == HandState.Empty && !hot: return AimAction.PickByHand;
            default: return AimAction.None;
        }
    }

    /// <summary>재료·도구가 놓인 작업대의 판정 상자 안에 있으면 상자가 먼저 맞아도 재료·도구를 고르고, 아니면 가까운 쪽을 고른다.</summary>
    public static bool ItemWins(float itemDistance, float stationDistance, bool restsOnStation) => restsOnStation || itemDistance <= stationDistance;
}
