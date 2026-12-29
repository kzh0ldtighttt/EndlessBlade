using UnityEngine;

/// <summary>선 자리에서 팔을 뻗어 닿는지 판정한다. 어깨에서 손이 실제로 가야 하는 점(손잡이, 재료의 쥐는 점, 놓을 자리)까지의 거리로 재고,
/// 집게를 들었으면 그 길이만큼 더 닿는다. 안내·E·작업 모드 클릭·터치가 모두 이 판정을 쓴다.</summary>
public class ArmReach : MonoBehaviour
{
    [SerializeField] Transform viewer;
    [SerializeField] ForgingMotions motions;
    [Tooltip("작업대의 광석들(판정은 지금 광석, 집을 광석은 ToOreOf)")]
    [SerializeField] OreSet ores;
    [SerializeField] HandCarry hand;
    [SerializeField] WorkStation anvil;
    [Tooltip("눈에서 어깨까지 내려온 높이(m)")]
    [SerializeField, Min(0f)] float shoulderDrop = 0.25f;
    [Tooltip("어깨에서 맨손이 닿는 거리(m, 몸을 숙이는 만큼 포함)")]
    [SerializeField, Min(0.1f)] float arm = 1.05f;
    [Tooltip("집게를 들었을 때 더 닿는 거리(m)")]
    [SerializeField, Min(0f)] float tongs = 0.2f;
    [Tooltip("바닥에서 집을 때 몸을 숙여 어깨가 내려가는 높이(m)")]
    [SerializeField, Min(0f)] float bend = 0.75f;

    /// <summary>손에 든 도구의 진열대 자리까지(내려놓기, 둘 다 들었으면 둘 다).</summary>
    public bool ToTools => (!motions.Tongs.InHand || Within(motions.LeftRest, 0f)) && (!motions.Hammer.InHand || Within(motions.RightRest, 0f));
    /// <summary>놓인 도구를 지금 자리에서(조립대에 세워 둔 것 포함).</summary>
    public bool ToTongs => motions.Tongs.Dropped ? ToFloor(motions.TongsPoint) : Within(motions.TongsPoint, 0f);
    public bool ToHammer => motions.Hammer.Dropped ? ToFloor(motions.HammerPoint) : Within(motions.HammerPoint, 0f);
    /// <summary>놓인 광석 target의 쥐는 점까지 닿는지.</summary>
    public bool ToOreOf(OreView target)
    {
        var grip = At(target, new Pose(target.transform.position, target.transform.rotation));
        return Within(ores.OnFloor(target) ? Bent(grip) : grip, Extra(target));
    }
    /// <summary>놓인 것의 쥐는 점까지 닿는지. 낮을수록 더 숙인다(바닥 = bend, 어깨 높이면 숙이지 않음).</summary>
    public bool ToFloor(Vector3 point) => Within(Bent(point), 0f);
    Vector3 Bent(Vector3 point) => point + Vector3.up * Mathf.Clamp(viewer.position.y - shoulderDrop - point.y, 0f, bend);
    /// <summary>눈에서 point까지 벽·기둥·화로 본체(CarryBlocker)에 가리지 않음.</summary>
    public bool Sees(Vector3 point) => !Physics.Linecast(viewer.position, point, Blockers, QueryTriggerInteraction.Ignore);
    const int Blockers = 1 << 2;
    /// <summary>든 재료를 rest 자리(진열대 칼날 자리)에 놓을 때 닿는지.</summary>
    public bool ToRest(Pose rest) => Within(At(ores.Current, rest), Extra(ores.Current));
    /// <summary>모루는 넓은 옆면 쪽에 서 있을 때만.</summary>
    public bool ToAnvil => ToAnvilFrom(viewer.position);
    /// <summary>눈이 eye에 있을 때 모루에 닿는지(옮겨 설 자리 확인용).</summary>
    public bool ToAnvilFrom(Vector3 eye) => anvil.Beside(eye) && Within(motions.AnvilPosition, eye, motions.Tongs.InHand ? tongs : 0f);
    public bool ToBarrel => Within(motions.Barrel.Surface);
    public bool ToGrind => Within(motions.GrindPosition);
    /// <summary>빈손으로 point(조수 볼 등)까지 닿는지.</summary>
    public bool ToPoint(Vector3 point) => Within(point, 0f);

    /// <summary>재료가 pose에 있을 때 집게나 손이 쥐는 점.</summary>
    Vector3 At(OreView ore, Pose pose) => pose.position + pose.rotation * (ByTongs(ore) ? ore.HoldInner : hand.GripLocal(ore));

    /// <summary>집게로 다루는 재료(손잡이가 달린 검은 집게를 들었어도 오른손 맨손으로 손잡이를 쥠).</summary>
    bool ByTongs(OreView ore) => motions.Tongs.InHand && !ore.HandOnly;

    float Extra(OreView ore) => ByTongs(ore) ? tongs : 0f;

    bool Within(Vector3 point) => Within(point, motions.Tongs.InHand ? tongs : 0f);

    bool Within(Vector3 point, float extra) => Within(point, viewer.position, extra);

    bool Within(Vector3 point, Vector3 eye, float extra) => (point - eye + Vector3.up * shoulderDrop).sqrMagnitude <= (arm + extra) * (arm + extra);
}
