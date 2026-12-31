using UnityEngine;
using UnityEngine.AI;

/// <summary>플레이어가 작업(화로 가열·모루 단조·기름통 담금질·연마)을 시작할 때마다 한 번만 확률을 뽑아, 당첨되면 조수가 구경 자리로 걸어가 작업물을 본다.
/// 구경 자리는 작업 시작 때 계산한다(WatchSpot): 모루·기름통·연마대 = 작업대를 사이에 두고 플레이어 맞은편(판정 콜라이더 경계 밖 margin),
/// 화로 = 플레이어 좌우 옆. NavMesh 위·끝까지 가는 경로·플레이어와 작업물 사이를 가로막지 않는 자리만 쓰고, 막히면 방향을 조금씩 돌려 다시 찾으며, 끝내 없으면 하던 행동을 이어 간다.
/// 작업이 끝나거나 중단되면 배회로 돌아간다. 화로는 재료가 불에서 잠깐 빠져도(뒤집기 등) forgeGrace 동안은 같은 가열로 본다.</summary>
public class AssistantWatch : MonoBehaviour
{
    [System.Serializable]
    struct StationSpot
    {
        public WorkStation station;
    }

    [SerializeField] AssistantWalker walker;
    [Tooltip("시킨 일(보충·정리)이 있으면 구경을 새로 시작하지 않음")]
    [SerializeField] AssistantRestock restock;
    [SerializeField] ForgingController forging;
    [SerializeField] WorkMode work;
    [Tooltip("작업 모드 화면: 진입 때 플레이어가 옮겨 설 자리(모루 앞·연마대 GrindStand)를 구경 자리 기준으로 씀")]
    [SerializeField] WorkFraming framing;
    [Tooltip("구경할 때 바라볼 작업물(재료). 화로에서는 불 속 재료 = 화로 쪽")]
    [SerializeField] Transform focus;
    [Tooltip("작업 모드가 있는 작업대(모루·기름통·연마대)")]
    [SerializeField] StationSpot[] stations;
    [Tooltip("작업을 시작할 때 구경하러 올 확률")]
    [SerializeField, Range(0f, 1f)] float chance = 0.5f;
    [Tooltip("재료가 불에서 빠져도 같은 가열로 보는 시간(초)")]
    [SerializeField, Min(0f)] float forgeGrace = 1f;

    [Header("구경 자리")]
    [Tooltip("작업대 맞은편: 판정 콜라이더(Touch) 경계 밖으로 떨어지는 거리(m)")]
    [SerializeField, Min(0f)] float margin = 0.5f;
    [Tooltip("화로: 플레이어 옆으로 떨어지는 거리(m)")]
    [SerializeField, Min(0.3f)] float besideDistance = 1.05f;
    [Tooltip("자리가 막히면 기준 방향을 이 각도(도)씩 좌우로 돌려 다시 찾음")]
    [SerializeField, Range(5f, 45f)] float angleStep = 15f;
    [Tooltip("찾는 횟수(첫 시도 포함, 화로는 좌우 각각)")]
    [SerializeField, Range(1, 13)] int tries = 7;
    [Tooltip("플레이어와 작업물 사이 선에서 이 거리(m) 안이면 작업을 가로막는 자리로 보고 버림")]
    [SerializeField, Min(0f)] float clearance = 0.5f;
    [Tooltip("계산한 자리와 NavMesh 사이 허용 거리(m)")]
    [SerializeField, Min(0.05f)] float navTolerance = 0.3f;

    readonly System.Random _rng = new System.Random();
    int _work = -1;   // -1 = 작업 없음, 0 = 화로, 1~ = stations 순서 + 1
    float _outOfFire;

    public bool Watching { get; private set; }
    /// <summary>확률을 뽑은 횟수(검증용).</summary>
    public int Rolls { get; private set; }
    /// <summary>지금 작업 번호(-1 = 없음).</summary>
    public int CurrentWork => _work;
    /// <summary>마지막으로 고른 구경 자리(검증용).</summary>
    public Vector3 LastSpot { get; private set; }

    void Update()
    {
        int now = Current();
        if (now == _work) return;
        if (Watching) { Watching = false; walker.Resume(); }
        _work = now;
        if (now < 0 || restock.AnyOrder || restock.Bound) return;
        Rolls++;
        if (_rng.NextDouble() >= chance) return;
        Watching = Go(now > 0 ? stations[now - 1].station : null);
    }

    /// <summary>station(null = 화로) 구경 자리를 찾아 걸어간다. 갈 자리가 없으면 false.</summary>
    bool Go(WorkStation station)
    {
        var player = walker.Viewer.position;
        if (station && framing && framing.Destination is Vector3 stand) player = stand;   // 옮겨 서는 중이어도 최종 자리(모루 = 들어온 쪽 넓은 면 앞, 연마대 = GrindStand)
        var target = station ? station.Touch.bounds.center : focus.position;
        Vector2 from = Flat(player), center = Flat(target);
        int count = station ? tries : tries * 2;
        for (int i = 0; i < count; i++)
        {
            var spot = station
                ? Across(station.Touch, target, WatchSpot.Across(from, center, WatchSpot.Angle(i, angleStep)))
                : Floor(WatchSpot.Beside(from, center, i % 2 == 0 ? 1 : -1, besideDistance, WatchSpot.Angle(i / 2, angleStep)));
            if (!NavMesh.SamplePosition(spot, out var hit, navTolerance, NavMesh.AllAreas)) continue;
            if (WatchSpot.Blocks(Flat(hit.position), from, center, clearance)) continue;
            if (!walker.TravelTo(hit.position, 1f, null, true)) continue;   // 도착하면 플레이어에게 넓은 정면(플레이어가 움직이면 몸만 돌림)
            LastSpot = hit.position;
            return true;
        }
        return false;
    }

    /// <summary>판정 콜라이더를 중심에서 dir 쪽으로 빠져나간 경계에서 margin 더 간 바닥 점.</summary>
    Vector3 Across(Collider touch, Vector3 center, Vector2 dir)
    {
        var d = new Vector3(dir.x, 0f, dir.y);
        float reach = touch.bounds.extents.magnitude * 2f + 1f;
        float exit = touch.Raycast(new Ray(center + d * reach, -d), out var hit, reach) ? reach - hit.distance : touch.bounds.extents.magnitude;
        var p = center + d * (exit + margin);
        return Floor(new Vector2(p.x, p.z));
    }

    Vector3 Floor(Vector2 p) => new Vector3(p.x, walker.Feet.y, p.y);

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    int Current()
    {
        if (work.Working)
            for (int i = 0; i < stations.Length; i++)
                if (stations[i].station && forging.Station == stations[i].station.Stand) return i + 1;
        if (forging.InFire) { _outOfFire = 0f; return 0; }
        if (_work == 0 && (_outOfFire += Time.deltaTime) < forgeGrace) return 0;
        return -1;
    }
}
