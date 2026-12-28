using UnityEngine;

/// <summary>설비를 옮길 때 그 위에 놓인 것(광석·칼날, 집게·망치)과, 옛 자리를 기억해 둔 값(광석·도구의 원래 자리, 손이 뻗는 점, 크랭크 손잡이 방향)을 함께 옮긴다.
/// 손에 든 것은 그대로 두고 돌아갈 자리만 바꾼다.</summary>
public class PropCargo : MonoBehaviour
{
    [SerializeField] WorkMode work;
    [SerializeField] OreSet ores;
    [SerializeField] TongsRig tongs;
    [SerializeField] HammerRig hammer;
    [SerializeField] HandReach leftHand;
    [SerializeField] HandReach rightHand;
    [SerializeField] GrindingStation grinder;

    /// <summary>바닥에 내려놓은 재료·도구·장작이 body와 겹침(설비로 덮지 않게).</summary>
    public bool Blocked(in Footprint body) => ores.FloorBlocked(body) || work.FloorBlocked(body);

    /// <param name="station">옮긴 설비의 작업 지점(없으면 실린 것도 없음)</param>
    public void Carry(WorkStation station, RigidMove move)
    {
        if (!station) return;
        bool bench = station == work.Bench;
        for (int i = 0; i < ores.Count; i++)
        {
            if (ores.AtOf(ores[i]) == station) move.Apply(ores[i].transform);
            if (bench) ores[i].MoveHome(move);
        }
        if (station == work.ToolRack)
        {
            tongs.MoveRest(move);
            hammer.MoveRest(move);
            leftHand.MoveRest(move);
            rightHand.MoveRest(move);
        }
        if (tongs.Parked && work.TongsAt == station) tongs.MovePark(move);
        if (hammer.Parked && work.HammerAt == station) hammer.MovePark(move);
        if (grinder.Station == station) grinder.AlignHandle();
    }
}
