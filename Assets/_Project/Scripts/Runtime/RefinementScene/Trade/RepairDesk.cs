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
    public bool BoardOpen => view.Open;
    /// <summary>맡은 의뢰(없으면 null).</summary>
    public RepairOffer Order { get; private set; }
    public event Action Accepted;

    void Awake()
    {
        view.Picked += Accept;
        view.Selected += sound.Click;
    }

    public void OpenBoard()
    {
        if (Order != null || BoardOpen) return;
        _offers ??= Array.ConvertAll(terms.jobs, j => terms.Draw(j, lectern.AllBlades, _rng));
        view.Show(_offers);
        sound.Board();
    }

    public void CloseBoard() => view.Close();

    void Accept(int index)
    {
        if (Order != null || !BoardOpen) return;   // 연타해도 한 번만
        Order = _offers[index];
        _offers = null;
        view.Close();
        int slot = ores.Lend(Order.sword, Order.job.startGrind / 100f, new Pose(rest.position, rest.rotation));
        forging.BeginRepair(slot, Order.job);
        bell.Ring(true);
        Accepted?.Invoke();
    }

    /// <summary>검을 돌려줬다: 의뢰를 비운다(다음에 열면 새 의뢰).</summary>
    public void Complete() => Order = null;
}
