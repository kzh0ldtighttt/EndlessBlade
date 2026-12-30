using System;
using System.Collections;
using UnityEngine;

/// <summary>재련 동작 연출: 집게·망치·손과 원석을 모루·기름통·작업대의 지점으로 옮기는 코루틴 모음.
/// 단계와 판정은 모르고, 언제 무엇을 할지는 ForgingController·WorkMode가 정한다.</summary>
public class ForgingMotions : MonoBehaviour
{
    [SerializeField] Transform viewer;
    [SerializeField] TongsRig tongs;
    [SerializeField] HammerRig hammer;
    [Tooltip("왼손(집게)·오른손(망치) 장갑. 비우면 도구만 움직임")]
    [SerializeField] HandReach leftHand;
    [SerializeField] HandReach rightHand;
    [Tooltip("작업대의 광석들(동작은 지금 광석에)")]
    [SerializeField] OreSet ores;
    [Tooltip("모루 상판 가운데 원석을 놓을 지점(원석 바닥 가운데, +z = 칼끝 방향. 칼끝은 플레이어 오른쪽으로 맞춤)")]
    [SerializeField] Transform anvilSpot;
    [Tooltip("연마대 위 칼날을 놓을 지점(칼날 피벗, +z = 칼끝 방향. 칼끝은 플레이어 오른쪽으로 맞춤)")]
    [SerializeField] Transform grindSpot;
    [Tooltip("기름 담금질 통(CoalBarrel)")]
    [SerializeField] QuenchBarrel barrel;
    [Tooltip("원석을 모루·작업대에 올리는 시간(초)")]
    [SerializeField, Min(0.05f)] float placeSeconds = 0.5f;
    [Tooltip("모루 위에서 회전하기 전에 소재를 띄울 간격(m)")]
    [SerializeField, Min(0.02f)] float anvilClearance = 0.17f;

    [Tooltip("연마할 때 칼날에 직각으로 문 집게가 숫돌 쪽으로 숙인 각도(도). 클수록 왼손이 높아짐")]
    [SerializeField, Range(0f, 45f)] float grindPitch = 10f;
    [Tooltip("망치 대기 지점(모루에 놓은 소재 기준 m, +z = 칼끝 방향, +y = 위)")]
    [SerializeField] Vector3 hammerAside = new Vector3(0f, 0.05f, 0.36f);

    OreView ore => ores.Current;

    public TongsRig Tongs => tongs;
    public HammerRig Hammer => hammer;
    public QuenchBarrel Barrel => barrel;
    public Vector3 AnvilPosition => anvilSpot.position;
    public Vector3 GrindPosition => grindSpot.position;

    /// <summary>집게·망치가 작업대에 놓였을 때 왼손·오른손이 쥐는 점.</summary>
    public Vector3 LeftRest => leftHand.RestPoint;
    public Vector3 RightRest => rightHand.RestPoint;
    /// <summary>놓인 집게·망치를 지금 자리에서 쥐는 점(작업대 원래 자리, 세워 두었거나 바닥이면 그 자리).</summary>
    public Vector3 TongsPoint => tongs.Parked || tongs.Dropped ? leftHand.ToolPoint : LeftRest;
    public Vector3 HammerPoint => hammer.Parked || hammer.Dropped ? rightHand.ToolPoint : RightRest;

    /// <summary>플레이어가 놓인 도구 tool을 쥐러 손을 뻗는 중(닿기 전까지는 아직 Dropped).</summary>
    public bool Reaching(IHandTool tool) => (ReferenceEquals(tool, tongs) ? leftHand : rightHand).OnTool;

    /// <summary>든 재료를 rest에 내려놓을 자세: 덩어리는 손안에서 돌지 않게 지금 향한 쪽 그대로 눕힌다.</summary>
    public Pose Rested(Pose rest) => ore.IsLong ? rest : new Pose(rest.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(ore.transform.forward, Vector3.up), Vector3.up));
    /// <summary>모루에 놓을 자세: 왼쪽(집게) = 뿌리, 오른쪽 = 칼끝.</summary>
    public Pose AnvilRest => TipRight(anvilSpot);
    public Pose GrindRest => TipRight(grindSpot);
    /// <summary>놓인 재료의 칼끝이 플레이어 왼쪽을 향함(반대쪽 면에서 놓았음).</summary>
    public bool TipLeft => Vector3.Dot(ore.transform.forward, viewer.right) < 0f;

    /// <summary>spot 자리에서 칼끝(+z)이 플레이어 오른쪽을 향하게(어느 쪽에서 와도 같은 구도) spot을 수직축으로 뒤집은 자세.</summary>
    public Pose TipRight(Transform spot) =>
        new Pose(spot.position, WorkSpot.TipRight(spot.rotation, viewer.right));
    /// <summary>작업자가 stand 자세로 섰을 때 모루에 놓일 재료의 뿌리(손잡이) 방향(월드).</summary>
    public Vector3 AnvilRootFrom(Pose stand) => WorkSpot.TipRight(anvilSpot.rotation, stand.right) * Vector3.back;

    public IEnumerator TakeTongs() => Take(leftHand, () => tongs.Carry());
    public IEnumerator TakeHammer() => Take(rightHand, () => hammer.Carry());

    public IEnumerator PutHammerDown() => PutDown(rightHand, () => hammer.PutDown());

    /// <summary>든 망치를 pose(망치 루트)에 기대어 세워 두고 오른손을 뗀다(연마대 임시 거치, 작업대 원래 자리는 그대로).</summary>
    public IEnumerator ParkHammer(Pose pose) => PutDown(rightHand, () => hammer.Park(pose));

    /// <summary>기대어 둔 망치가 있으면 오른손이 쥐던 것(크랭크)을 놓고 쉬는 자세가 된 뒤 다시 든다.</summary>
    public IEnumerator UnparkHammer()
    {
        if (!hammer.Parked) yield break;
        yield return null;   // 연마대가 크랭크를 놓기 시작하는 프레임
        while (rightHand && !rightHand.Resting) yield return null;
        yield return TakeHammer();
    }

    /// <summary>든 집게·망치를 각자 임시 자리(집게 루트·망치 루트 자세)에 세워 두고 손을 뗀다(조립대, 작업대 원래 자리는 그대로).</summary>
    public IEnumerator ParkTools(Pose tongsPose, Pose hammerPose) =>
        Both(tongs.InHand ? PutDown(leftHand, () => tongs.Park(tongsPose)) : Nothing(), hammer.InHand ? ParkHammer(hammerPose) : Nothing());

    /// <summary>세워 둔 집게·망치(연마대에 기대 둔 망치 포함)를 다시 든다. withTongs·withHammer = 이 작업대에 세워 둔 것만.</summary>
    public IEnumerator UnparkTools(bool withTongs, bool withHammer) =>
        Both(withTongs && tongs.Parked ? TakeTongs() : Nothing(), withHammer ? UnparkHammer() : Nothing());

    /// <summary>들고 있는 집게·망치를 한꺼번에 각자 작업대 원래 자리에 내려놓고 손을 뗀다.</summary>
    public IEnumerator PutToolsDown() => Both(tongs.InHand ? PutDown(leftHand, () => tongs.PutDown()) : Nothing(), hammer.InHand ? PutHammerDown() : Nothing());

    /// <summary>집게에 문 재료만 놓는다. 부르는 순간 풀리고, 돌려주는 것은 빈 집게가 운반 자세로 돌아오는 움직임이다.</summary>
    public IEnumerator DropLoad()
    {
        tongs.Release();
        return tongs.Carry();
    }

    /// <summary>손을 펴서 집게(문 재료도 풀림)·망치를 놓는다. 부르는 순간 풀리고, 돌려주는 것은 손이 빈손으로 돌아오는 움직임이다.</summary>
    public IEnumerator DropTongs()
    {
        tongs.Drop();
        return leftHand.Release(still: true);
    }

    public IEnumerator DropHammer()
    {
        hammer.Drop();
        return rightHand.Release(still: true);
    }

    /// <summary>망치를 들고 있을 때만 든 자세로(놓인 망치는 그대로).</summary>
    IEnumerator CarryHammer() => hammer.InHand ? hammer.Carry() : Nothing();

    /// <summary>원석을 그 자리에서 집게로 문다(lifting = 집어 들 각도로, 아니면 누르는 각도로).</summary>
    public IEnumerator Grip(bool lifting) => lifting ? tongs.Grab(ore) : tongs.Follow(ore);

    public IEnumerator Raise() => tongs.Carry();

    /// <summary>원석을 놓고 도구만 든다.</summary>
    public IEnumerator LetGo()
    {
        tongs.Release();
        return Both(tongs.Carry(), CarryHammer());
    }

    /// <summary>모루에서 충분히 들어 올린 뒤 든다.</summary>
    public IEnumerator LiftFromAnvil()
    {
        yield return Place(ore.transform.position + Vector3.up * anvilClearance, ore.transform.rotation, 0f);
        yield return Both(tongs.Carry(anvilSpot.position.y + 0.02f), CarryHammer());
    }

    public IEnumerator OntoAnvil()
    {
        var rest = AnvilRest;
        yield return Both(tongs.Follow(ore), PoseTween.Move(ore.transform, rest.position + Vector3.up * anvilClearance, rest.rotation, placeSeconds, 0.08f,
            clearOre: ore, floor: rest.position.y + 0.02f));
        yield return Place(rest.position, rest.rotation, 0f);
    }

    /// <summary>망치를 모루의 칼끝 쪽(플레이어 오른쪽) 바깥에서 대기시킨다(소재 길이와 상관없이 같은 자리라 다음 보너스 표시를 가리지 않음).</summary>
    public IEnumerator ReadyHammer()
    {
        var rest = AnvilRest;
        return hammer.InHand ? hammer.Ready(rest.position + rest.rotation * hammerAside) : Nothing();
    }

    /// <summary>통 입구 위로 옮겨 칼끝부터 수직으로 담그고, 다 식으면 입구 위까지 수직으로 꺼낸 뒤 든다.</summary>
    public IEnumerator Quench(Action onSurface, Func<bool> cooled)
    {
        yield return Both(tongs.Follow(ore, pick: false), barrel.Dip(ore, viewer, onSurface, cooled));
        yield return tongs.Carry(pick: false);
    }

    /// <summary>집게로 문 재료를 rest(진열대 칼날 자리·받침 등)에 내려놓고 집게를 뗀다.</summary>
    public IEnumerator PlaceOn(Pose rest) => PlaceAndRelease(Rested(rest));

    /// <summary>집게로 문 칼날을 숫돌 위 대기 자세로 옮긴다. 칼날은 가로로 놓이고, 옮기는 동안 집게는 화면 아래쪽에서 앞으로 뻗어 칼날 길이축에 직각이 된다(이후 연마대가 칼날을 움직이면 그 각도로 따라감).</summary>
    public IEnumerator OntoGrind()
    {
        var rest = GrindRest;
        var ahead = Vector3.Cross(rest.rotation * Vector3.forward, Vector3.up);   // 칼끝이 오른쪽이면 플레이어 앞쪽
        tongs.HoldStill(Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(grindPitch, 0f, 0f));
        yield return Place(rest.position + Vector3.up * anvilClearance, rest.rotation, 0.05f);
        yield return Place(rest.position, rest.rotation, 0f);
        tongs.FollowAgain();
    }

    /// <summary>숫돌에서 곧게 들어 올린 뒤 드는 자세로(칼날이 숫돌 위를 쓸고 돌지 않게).</summary>
    public IEnumerator LiftFromGrind()
    {
        yield return Place(ore.transform.position + Vector3.up * anvilClearance, ore.transform.rotation, 0f);
        yield return tongs.Carry(keepRoll: true);
    }

    IEnumerator PlaceAndRelease(Pose rest)
    {
        tongs.Keep();
        yield return Place(rest.position + Vector3.up * anvilClearance, rest.rotation, 0.05f);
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
    }

    static IEnumerator PutDown(HandReach hand, Func<IEnumerator> putDown)
    {
        yield return putDown();
        if (hand) yield return hand.Release();
    }

    static IEnumerator Nothing() { yield break; }

    IEnumerator Both(IEnumerator a, IEnumerator b)
    {
        var other = StartCoroutine(b);
        yield return a;
        yield return other;
    }
}
