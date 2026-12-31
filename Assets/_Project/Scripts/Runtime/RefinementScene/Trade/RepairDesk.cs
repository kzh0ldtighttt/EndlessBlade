using System;
using UnityEngine;

/// <summary>수리 의뢰: 게시판의 의뢰 뽑기(받기 전까지 같은 세 장), 수락, 맡은 의뢰 하나. 수락이 성립한 순간에만 접수 창구 종이 한 번 울리고 맡긴 검이 받침에 나타난다.
/// 언제 게시판을 열고 언제 검을 돌려받는지는 TradeCounter가 정한다.</summary>
public class RepairDesk : MonoBehaviour
{
    [SerializeField] WorkStation board;
    [SerializeField] RepairBoardView view;
    [SerializeField] RepairTerms terms;
    [Tooltip("맡길 칼날을 고르는 도안서(특수 검까지 모든 칼날 중에서 뽑음)")]
    [SerializeField] DesignLectern lectern;
    [SerializeField] OreSet ores;
    [SerializeField] ForgingController forging;
    [Tooltip("접수 창구 받침 위 칼날 자리(칼날 피벗 위치·자세)")]
    [SerializeField] Transform rest;
    [Tooltip("수락하면 한 번 울릴 접수 창구 종")]
    [SerializeField] ServiceBell bell;
    [Tooltip("게시판이 열리는 순간과 의뢰를 고르는 순간의 소리")]
    [SerializeField] UiSound sound;

    readonly System.Random _rng = new System.Random();
    RepairOffer[] _offers;

    public WorkStation Board => board;
    /// <summary>맡긴 검이 놓이는 자리.</summary>
    public Vector3 RestPoint => rest.position;
    public bool BoardOpen => view.Open;
    /// <summary>맡은 의뢰(없으면 null).</summary>
    public RepairOffer Order { get; private set; }
    /// <summary>조수가 맡은 의뢰(없으면 null). 손님 검 자리가 하나라 플레이어의 수리 의뢰와 동시에 있을 수 없다.</summary>
    public RepairOffer HelperOrder { get; private set; }
    /// <summary>수리 의뢰를 새로 받을 수 있음(플레이어도 조수도 맡은 것이 없음).</summary>
    public bool Open => Order == null && HelperOrder == null;
    /// <summary>조수가 받을 난이도 1 의뢰가 있음.</summary>
    public bool HasSimple => Array.Exists(terms.jobs, IsSimple);
    static bool IsSimple(RepairJob job) => job.seals == 1 && job.quenches == 0;   // shortcut: 조수는 연마만 함. 난이도 1에 담금질·단조가 생기면 AssistantRepair에 그 공정을 추가
    public event Action Accepted;

    void Awake()
    {
        view.Picked += Accept;
        view.Selected += sound.Click;
    }

    public void OpenBoard()
    {
        if (!Open || BoardOpen) return;
        DrawOffers();
        view.Show(_offers);
        sound.Board();
    }

    void DrawOffers() => _offers ??= Array.ConvertAll(terms.jobs, j => terms.Draw(j, lectern.AllBlades, _rng));

    /// <summary>조수가 게시판의 난이도 1 의뢰 한 장을 받는다(그 장만 새 의뢰로 바뀜). 플레이어가 게시판을 보는 중이거나 이미 맡은 의뢰가 있으면 false.</summary>
    public bool AcceptForHelper()
    {
        if (!Open || BoardOpen) return false;
        DrawOffers();
        int i = Array.FindIndex(_offers, o => IsSimple(o.job));
        if (i < 0) return false;
        HelperOrder = _offers[i];
        _offers[i] = terms.Draw(HelperOrder.job, lectern.AllBlades, _rng);
        PutOut(HelperOrder);
        ores.LoanTaken = true;
        if (ores.OnLoan) forging.SelectNext();
        return true;
    }

    /// <summary>조수가 검을 돌려줬다(납품이나 취소).</summary>
    public void CompleteHelp()
    {
        HelperOrder = null;
        ores.ReturnLoan();
    }

    /// <summary>맡긴 검을 받침에 내놓고 종을 울린다.</summary>
    void PutOut(RepairOffer offer)
    {
        int slot = ores.Lend(offer.sword, offer.job.startGrind / 100f, new Pose(rest.position, rest.rotation));
        forging.BeginRepair(slot, offer.job);
        bell.Ring(true);
    }

    public void CloseBoard() => view.Close();

    void Accept(int index)
    {
        if (!Open || !BoardOpen) return;   // 연타해도 한 번만
        Order = _offers[index];
        _offers = null;
        view.Close();
        PutOut(Order);
        Accepted?.Invoke();
    }

    /// <summary>검을 돌려줬다: 의뢰를 비운다(다음에 열면 새 의뢰).</summary>
    public void Complete() => Order = null;
}
