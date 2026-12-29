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
    [Tooltip("설비 위에 던져 놓은 물건")]
    [SerializeField] LooseItems loose;

    /// <summary>바닥에 내려놓은 재료·도구·장작이 body와 겹침(설비로 덮지 않게).</summary>
    public bool Blocked(in Footprint body) => ores.FloorBlocked(body) || work.FloorBlocked(body);

    /// <param name="prop">방금 move만큼 옮긴 설비(윗면은 이미 새 자리에 있음)</param>
    public void Carry(PlaceableProp prop, RigidMove move)
    {
        Physics.SyncTransforms();   // 같은 프레임에 되돌릴 때도 판정 상자가 지금 자리에 있게
        foreach (var item in loose.All())
        {
            var top = loose.TopAt(move.Point(item.Touch.bounds.center));
            if (top && top.transform.IsChildOf(prop.transform)) move.Apply(item.Body);
        }
        var station = prop.Station;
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
