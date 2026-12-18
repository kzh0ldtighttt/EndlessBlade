using UnityEngine;

/// <summary>플레이어가 작업(화로 가열·모루 단조·기름통 담금질·연마)을 시작할 때마다 한 번만 확률을 뽑아, 당첨되면 조수가 그 작업대 옆 구경 자리로 걸어가 작업물을 본다.
/// 작업이 끝나거나 중단되면 배회로 돌아간다. 구경 자리까지 NavMesh 경로가 없으면 하던 행동을 이어 간다.
/// 화로는 재료가 불에서 잠깐 빠져도(뒤집기 등) forgeGrace 동안은 같은 가열로 본다.</summary>
public class AssistantWatch : MonoBehaviour
{
    [System.Serializable]
    struct StationSpot
    {
        public WorkStation station;
        [Tooltip("구경 자리(NavMesh 위, 플레이어 조작 공간·시야 밖)")]
        public Transform spot;
    }

    [SerializeField] AssistantWalker walker;
    [SerializeField] ForgingController forging;
    [SerializeField] WorkMode work;
    [Tooltip("구경할 때 바라볼 작업물(재료)")]
    [SerializeField] Transform focus;
    [Tooltip("화로 가열 구경 자리")]
    [SerializeField] Transform forgeSpot;
    [Tooltip("작업 모드가 있는 작업대(모루·기름통·연마대)와 구경 자리")]
    [SerializeField] StationSpot[] stations;
    [Tooltip("작업을 시작할 때 구경하러 올 확률")]
    [SerializeField, Range(0f, 1f)] float chance = 0.5f;
    [Tooltip("재료가 불에서 빠져도 같은 가열로 보는 시간(초)")]
    [SerializeField, Min(0f)] float forgeGrace = 1f;

    readonly System.Random _rng = new System.Random();
    int _work = -1;   // -1 = 작업 없음, 0 = 화로, 1~ = stations 순서 + 1
    float _outOfFire;

    public bool Watching { get; private set; }
    /// <summary>확률을 뽑은 횟수(검증용).</summary>
    public int Rolls { get; private set; }
    /// <summary>지금 작업 번호(-1 = 없음).</summary>
    public int CurrentWork => _work;

    void Update()
    {
        int now = Current();
        if (now == _work) return;
        if (Watching) { Watching = false; walker.Resume(); }
        _work = now;
        if (now < 0) return;
        Rolls++;
        if (_rng.NextDouble() >= chance) return;
        var spot = now == 0 ? forgeSpot : stations[now - 1].spot;
        Watching = spot && walker.TravelTo(spot.position, 1f, focus.position);
    }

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
