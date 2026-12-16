using System;
using System.Collections;
using UnityEngine;

/// <summary>재련 동작 연출: 집게·망치·손과 원석을 화로·모루·기름통·작업대의 지점으로 옮기는 코루틴 모음.
/// 단계와 판정은 모르고, 언제 무엇을 할지는 ForgingController·WorkMode가 정한다.</summary>
public class ForgingMotions : MonoBehaviour
{
    [SerializeField] Transform viewer;
    [SerializeField] TongsRig tongs;
    [SerializeField] HammerRig hammer;
    [Tooltip("왼손(집게)·오른손(망치) 장갑. 비우면 도구만 움직임")]
    [SerializeField] HandReach leftHand;
    [SerializeField] HandReach rightHand;
    [SerializeField] OreView ore;
    [Tooltip("화로 안에서 원석을 달굴 지점(원석 피벗 위치·자세)")]
    [SerializeField] Transform heatSpot;
    [Tooltip("모루 상판 위 원석을 놓을 지점(원석 바닥 가운데, +z = 칼끝 방향)")]
    [SerializeField] Transform anvilSpot;
    [Tooltip("칼날을 내려놓을 작업대 위 지점(칼날 피벗 위치·자세)")]
    [SerializeField] Transform benchSpot;
    [Tooltip("기름 담금질 통(CoalBarrel)")]
    [SerializeField] QuenchBarrel barrel;
    [Tooltip("원석을 화로에 넣거나 모루에 올리는 시간(초)")]
    [SerializeField, Min(0.05f)] float placeSeconds = 0.5f;
    [Tooltip("화로 입구에서 불쪽으로 밀어 넣는 거리(m, 원석 칼끝 기준 — 긴 칼날도 칼끝 쪽만 이만큼 들어감)")]
    [SerializeField, Min(0f)] float forgeDepth = 0.35f;
    [Tooltip("화로에 넣기 전·꺼낸 뒤 칼끝을 입구 앞에 둘 거리(m). 여기서 곧게 밀어 넣고 빼 화로 벽을 피함")]
    [SerializeField, Min(0f)] float forgeApproach = 0.12f;
    [Tooltip("모루 위에서 회전하기 전에 소재를 띄울 간격(m)")]
    [SerializeField, Min(0.02f)] float anvilClearance = 0.17f;

    float _rawTip;   // 처음 원석의 칼끝(로컬 z). 칼날이 길어진 만큼 화로 앞쪽에 둠
    Pose _benchOre;  // 작업대 위 원석의 원래 자리

    public TongsRig Tongs => tongs;
    public HammerRig Hammer => hammer;
    public QuenchBarrel Barrel => barrel;
    public Vector3 HeatPosition => heatSpot.position;
    public Vector3 AnvilPosition => anvilSpot.position;
    public Vector3 BenchPosition => benchSpot.position;

    void Start()   // OreView.Awake(형태 계산) 뒤
    {
        _rawTip = ore.TipLocal.z;
        _benchOre = new Pose(ore.transform.position, ore.transform.rotation);
    }

    /// <summary>작업대에 재료를 둘 자리: 짧은 원석은 원래 자리, 길어진 소재·칼날은 칼날 자리.</summary>
    public Pose BenchRest => ore.Length > 0.3f ? new Pose(benchSpot.position, benchSpot.rotation) : _benchOre;
    public Pose AnvilRest => new Pose(anvilSpot.position, anvilSpot.rotation);

    /// <summary>화로 안 원석 피벗 위치(depth = 입구에서 들어간 칼끝 거리, 음수면 입구 앞). 길어진 칼날은 칼끝만 같은 깊이로.</summary>
    Vector3 HeatPoint(float depth) => heatSpot.position + heatSpot.forward * (depth - (ore.TipLocal.z - _rawTip));

    /// <summary>왼손 집게, 오른손 망치를 각자 손을 뻗어 쥐고 든다.</summary>
    public IEnumerator TakeTools() => Both(Take(leftHand, () => tongs.Carry()), Take(rightHand, () => hammer.Carry()));

    public IEnumerator PutHammerDown() => PutDown(rightHand, () => hammer.PutDown());

    /// <summary>집게와 망치를 작업대 원래 자리에 내려놓고 손을 뗀다.</summary>
    public IEnumerator PutToolsDown() => Both(PutDown(leftHand, () => tongs.PutDown()), PutHammerDown());

    /// <summary>원석을 그 자리에서 집게로 문다.</summary>
    public IEnumerator Grip(bool inForge) => tongs.Follow(ore, inForge);

    public IEnumerator Raise() => tongs.Carry();

    /// <summary>원석을 놓고 도구만 든다.</summary>
    public IEnumerator LetGo()
    {
        tongs.Release();
        return Both(tongs.Carry(), hammer.Carry());
    }

    /// <summary>모루에서 충분히 들어 올린 뒤 든다.</summary>
    public IEnumerator LiftFromAnvil()
    {
        yield return Place(ore.transform.position + Vector3.up * anvilClearance, ore.transform.rotation, 0f);
        yield return Both(tongs.Carry(anvilSpot.position.y + 0.02f), hammer.Carry());
    }

    public IEnumerator IntoForge()
    {
        yield return Both(tongs.Follow(ore, true), Place(HeatPoint(-forgeApproach), heatSpot.rotation, 0.05f));   // 입구 앞에 정렬
        yield return Place(HeatPoint(forgeDepth), heatSpot.rotation, 0f);                                    // 곧게 밀어 넣음
    }

    public IEnumerator OutOfForge()
    {
        yield return Place(HeatPoint(-forgeApproach), heatSpot.rotation, 0f);   // 칼끝이 입구를 빠져나올 때까지 곧게 뺌
        yield return tongs.Carry();
    }

    public IEnumerator OntoAnvil()
    {
        yield return Both(tongs.Follow(ore), PoseTween.Move(ore.transform, anvilSpot.position + Vector3.up * anvilClearance, anvilSpot.rotation, placeSeconds, 0.08f,
            clearOre: ore, floor: anvilSpot.position.y + 0.02f));
        yield return Place(anvilSpot.position, anvilSpot.rotation, 0f);
    }

    public IEnumerator ReadyHammer() => hammer.Ready(ore.TopCenter);

    /// <summary>통 입구 위로 옮겨 칼끝부터 수직으로 담그고, 다 식으면 입구 위까지 수직으로 꺼낸 뒤 든다.</summary>
    public IEnumerator Quench(Action onSurface, Func<bool> cooled)
    {
        yield return Both(tongs.Follow(ore), barrel.Dip(ore, viewer, onSurface, cooled));
        yield return tongs.Carry();
    }

    /// <summary>작업대 위에 재료를 내려놓고 집게를 뗀다.</summary>
    public IEnumerator OntoBench()
    {
        var rest = BenchRest;
        yield return Both(tongs.Follow(ore), Place(rest.position + Vector3.up * anvilClearance, rest.rotation, 0.05f));
        yield return Place(rest.position, rest.rotation, 0f);
        tongs.Release();
        yield return tongs.Carry();
    }

    IEnumerator Place(Vector3 position, Quaternion rotation, float arc) => PoseTween.Move(ore.transform, position, rotation, placeSeconds, arc);

    /// <summary>손을 뻗어 쥔 뒤 도구를 든다.</summary>
    static IEnumerator Take(HandReach hand, Func<IEnumerator> carry)
    {
        if (hand) yield return hand.Grab();
        yield return carry();
        if (hand) hand.LockToolGrip();
    }

    static IEnumerator PutDown(HandReach hand, Func<IEnumerator> putDown)
    {
        yield return putDown();
        if (hand) yield return hand.Release();
    }

    IEnumerator Both(IEnumerator a, IEnumerator b)
    {
        var other = StartCoroutine(b);
        yield return a;
        yield return other;
    }
}
