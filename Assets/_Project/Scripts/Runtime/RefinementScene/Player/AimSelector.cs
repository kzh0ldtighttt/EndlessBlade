using UnityEngine;

/// <summary>화면 중앙이 가리키는 대상 하나를 고른다(재료·도구·파츠·작업대). 들고 있는 것은 대상에서 뺀다. 손이 닿는지는 WorkMode.Decide가 본다.</summary>
public class AimSelector : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] WorkMode work;
    [SerializeField] WorkStation[] stations;
    [Tooltip("2D 조수(볼 꼬집기 대상)")]
    [SerializeField] AssistantPinch assistant;
    [Tooltip("창구 호출 종(창구 판정 상자 안에 있어도 종을 먼저 고름)")]
    [SerializeField] ServiceBell[] bells;
    [Tooltip("장작 보관대와 화구 입구의 판정 상자(장작 집기·넣기). 화구 상자는 설 수 있는 자리까지 나오지 않게: 눈이 상자 안에 들어가면 광선이 맞지 않음")]
    [SerializeField] Collider woodpile, forge;
    [Tooltip("조준 광선 길이(m). 실제로 쓸 수 있는 거리는 ArmReach가 정함(도안서는 조준되면 바로 씀)")]
    [SerializeField, Min(0.1f)] float reach = 2f;

    readonly RaycastHit[] _hits = new RaycastHit[16];

    /// <summary>화면 중앙 조준 광선.</summary>
    public Ray Ray => new Ray(view.transform.position, view.transform.forward);

    /// <summary>Find가 AimKind.Bell일 때 조준한 종.</summary>
    public ServiceBell Bell { get; private set; }

    /// <summary>Find가 AimKind.FallenLog일 때 조준한 바닥 장작.</summary>
    public Transform FallenLog { get; private set; }

    /// <summary>Find가 AimKind.Part일 때 조준한 파츠(바닥이나 조립대 트레이).</summary>
    public Collider Part { get; private set; }

    /// <summary>마지막 Find에서 화면 중앙에 가장 먼저 닿은 콜라이더(손에 든 것 제외, 없으면 null).</summary>
    public Collider Nearest { get; private set; }
    /// <summary>Nearest까지의 거리(없으면 조준 광선 길이).</summary>
    public float NearestDistance { get; private set; }

    /// <summary>조준 대상 종류와 작업대, 재료를 조준했으면 그 광석.</summary>
    public AimKind Find(out WorkStation station, out OreView aimedOre)
    {
        station = null;
        aimedOre = null;
        Bell = null;
        FallenLog = null;
        Part = null;
        Nearest = null;
        float nearest = float.MaxValue;
        float bellDistance = float.MaxValue, fuelDistance = float.MaxValue;
        float partDistance = float.MaxValue;
        bool onTray = false;
        var fuelKind = AimKind.None;
        float stationDistance = float.MaxValue, oreDistance = float.MaxValue, tongsDistance = float.MaxValue, hammerDistance = float.MaxValue, assistantDistance = float.MaxValue;
        var hands = work.Hands;
        bool oreFree = !AimRules.Has(hands, HandState.TongsMaterial | HandState.HandMaterial);
        bool tongsFree = !AimRules.Has(hands, HandState.Tongs), hammerFree = !AimRules.Has(hands, HandState.Hammer);
        int n = Physics.RaycastNonAlloc(new Ray(view.transform.position, view.transform.forward), _hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i].collider;
            float d = _hits[i].distance;
            var hitOre = work.FindOre(c);
            bool held = hitOre ? !oreFree && hitOre.transform == work.HeldItem : c == work.TongsTouch ? !tongsFree : c == work.HammerTouch && !hammerFree;
            if (!held && d < nearest) { nearest = d; Nearest = c; }
            if (hitOre) { if (oreFree && d < oreDistance) { oreDistance = d; aimedOre = hitOre; } }
            else if (c == work.TongsTouch) { if (tongsFree) tongsDistance = d; }
            else if (c == work.HammerTouch) { if (hammerFree) hammerDistance = d; }
            else if (assistant && c == assistant.Touch) { if (!assistant.Running) assistantDistance = d; }
            else if (work.OnFloorPart(c) || work.OnTrayPart(c))
            {
                if (d >= partDistance) continue;
                partDistance = d;
                Part = c;
                onTray = !work.OnFloorPart(c);
            }
            else if (c == woodpile || c == forge || work.FindLog(c))
            {
                if (d >= fuelDistance) continue;
                fuelDistance = d;
                FallenLog = work.FindLog(c);
                fuelKind = FallenLog ? AimKind.FallenLog : c == forge ? AimKind.Forge : AimKind.Woodpile;
            }
            else
            {
                if (d < stationDistance)
                    foreach (var s in stations)
                        if (s.Touch == c) { station = s; stationDistance = d; break; }
                if (d < bellDistance)
                    foreach (var b in bells)
                        if (b.Touch == c) { Bell = b; bellDistance = d; break; }
            }
        }
        NearestDistance = Mathf.Min(nearest, reach);
        float toolDistance = Mathf.Min(tongsDistance, hammerDistance);
        if (assistantDistance < Mathf.Min(Mathf.Min(oreDistance, toolDistance), Mathf.Min(stationDistance, partDistance))) return AimKind.Assistant;
        bool ore = oreDistance <= toolDistance;
        var itemTouch = ore ? aimedOre ? aimedOre.Touch : null : tongsDistance <= hammerDistance ? work.TongsTouch : work.HammerTouch;
        float item = Mathf.Min(oreDistance, toolDistance);
        if (Part && partDistance < Mathf.Min(Mathf.Min(item, fuelDistance), bellDistance) && AimRules.ItemWins(partDistance, stationDistance, station && station == (onTray ? work.Assembly.Station : work.StationUnder(Part))))
        {
            if (WorkFirst(Part, ref station)) { aimedOre = null; return AimKind.Station; }
            station = null;
            aimedOre = null;
            return AimKind.Part;
        }
        bool logOnStation = FallenLog && station && station == work.StationUnder(FallenLog.GetComponent<Collider>());
        if (fuelDistance < Mathf.Min(Mathf.Min(item, logOnStation ? float.MaxValue : stationDistance), bellDistance))
        {
            if (FallenLog && WorkFirst(FallenLog.GetComponent<Collider>(), ref station)) { aimedOre = null; return AimKind.Station; }
            station = null;
            aimedOre = null;
            return fuelKind;
        }
        if (Bell && bellDistance < item) { station = null; aimedOre = null; return AimKind.Bell; }   // 종은 창구가 아님: 거래로 넘어가지 않음
        if (item < float.MaxValue && AimRules.ItemWins(item, stationDistance, station && station == (ore ? work.RestOf(aimedOre) : tongsDistance <= hammerDistance ? work.TongsAt : work.HammerAt) || (station && station == work.StationUnder(itemTouch))))
        {
            if (!(ore && aimedOre == work.CurrentOre) && WorkFirst(itemTouch, ref station)) { aimedOre = null; return AimKind.Station; }
            return ore ? AimKind.Material : tongsDistance <= hammerDistance ? AimKind.Tongs : AimKind.Hammer;
        }
        aimedOre = null;
        if (!station) return AimKind.None;
        return station == work.Bench || station == work.Storage || station == work.ToolRack ? AimKind.None : AimKind.Station;   // 진열대·보관대는 E로 할 일이 없음(내려놓기는 Q)
    }

    /// <summary>touch가 작업대에 던져 놓은 물건이고 그 작업대에서 바로 일할 수 있음: 물건 대신 작업대를 고른다(E = 치우고 작업 시작).</summary>
    bool WorkFirst(Collider touch, ref WorkStation station)
    {
        var under = work.StationUnder(touch);
        if (!work.ReadyToWork(under)) return false;
        station = under;
        return true;
    }
}
