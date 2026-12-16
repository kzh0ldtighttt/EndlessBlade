using UnityEngine;

/// <summary>화면 중앙이 가리키는 대상 하나를 고른다(재료·도구·작업대). 들고 있는 것은 대상에서 뺀다. 손이 닿는지는 WorkMode.Decide가 본다.</summary>
public class AimSelector : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] WorkMode work;
    [SerializeField] WorkStation[] stations;
    [Tooltip("조준 광선 길이(m). 실제로 쓸 수 있는 거리는 ArmReach가 정함")]
    [SerializeField, Min(0.1f)] float reach = 2f;

    readonly RaycastHit[] _hits = new RaycastHit[16];

    public AimKind Find(out WorkStation station)
    {
        station = null;
        float stationDistance = float.MaxValue, oreDistance = float.MaxValue, toolDistance = float.MaxValue;
        var hands = work.Hands;
        bool oreFree = hands == HandState.Empty || hands == HandState.Tools, toolsFree = hands == HandState.Empty || hands == HandState.Material;
        int n = Physics.RaycastNonAlloc(new Ray(view.transform.position, view.transform.forward), _hits, reach, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i].collider;
            float d = _hits[i].distance;
            if (c == work.OreTouch) { if (oreFree) oreDistance = d; }
            else if (c == work.TongsTouch || c == work.HammerTouch) { if (toolsFree) toolDistance = Mathf.Min(toolDistance, d); }
            else if (d < stationDistance)
                foreach (var s in stations)
                    if (s.Touch == c) { station = s; stationDistance = d; break; }
        }
        bool ore = oreDistance <= toolDistance;
        float item = Mathf.Min(oreDistance, toolDistance);
        if (item < float.MaxValue && AimRules.ItemWins(item, stationDistance, station && station == (ore ? work.OreAt : work.Bench)))
            return ore ? AimKind.Material : AimKind.Tools;
        if (!station) return AimKind.None;
        return station == work.Bench ? AimKind.Display : AimKind.Station;
    }
}
