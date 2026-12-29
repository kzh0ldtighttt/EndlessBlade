using System;
using UnityEngine;

/// <summary>작업대의 광석들(철·은·금 등)과 지금 다루는 광석 하나(Current). 광석마다 놓인 곳(진열대 등, 들고 있거나 바닥이면 null)과
/// 칼날 자리를 기억한다. 진행 상태(ForgingSession)는 ForgingController가 같은 순서로 광석마다 따로 갖는다.
/// 다른 광석은 지금 광석을 들고 있지 않고 진열대나 바닥(SetDown)에 내려놓았을 때만 고를 수 있다(모루·연마대에 둔 채 바꾸지 않음).</summary>
public class OreSet : MonoBehaviour
{
    [Tooltip("광석들(순서 = 진행 상태 순서). 처음엔 모두 작업대(home)에 놓임")]
    [SerializeField] OreView[] ores;
    [Tooltip("광석이 처음 놓인 작업대(도구·광석 진열대)")]
    [SerializeField] WorkStation home;
    [Tooltip("재료 보관대(가구만 있고 재료를 놓지 않음: 조준해도 할 일 없음)")]
    [SerializeField] WorkStation storage;
    [Tooltip("손님이 맡긴 검 칸(ores의 하나). 제작 재고가 아니라 판매·구매하지 않고, 수리 의뢰를 받은 동안만 있음")]
    [SerializeField] OreView loan;
    [Tooltip("맡긴 검이 놓이는 접수 창구")]
    [SerializeField] WorkStation loanDesk;
    [Tooltip("진열대 위 완성 칼날 자리(칼날 피벗 위치·자세)")]
    [SerializeField] Transform[] displaySlots;

    int _current;
    WorkStation[] _at;
    Transform[] _slot;   // 광석마다 차지한 칼날 자리(없으면 null)
    bool[] _sold;        // 판매해 사라진 광석(구매하면 다시 작업대 처음 자리에)
    Rect[] _loose;       // 바닥에 떨어뜨린 광석이 차지하는 크기(광석 로컬 x, z). 아니면 폭 0

    public OreView Current => ores[_current];
    public int Index => _current;
    public int Count => ores.Length;
    public OreView this[int i] => ores[i];
    public WorkStation Storage => storage;
    /// <summary>지금 광석이 바뀜(새 광석을 집기 직전).</summary>
    public event Action Changed;

    /// <summary>지금 광석이 놓인 작업대(들고 있으면 null).</summary>
    public WorkStation At
    {
        get => _at[_current];
        set => _at[_current] = value;
    }

    void Awake()
    {
        _at = new WorkStation[ores.Length];
        _slot = new Transform[ores.Length];
        _sold = new bool[ores.Length];
        _loose = new Rect[ores.Length];
        for (int i = 0; i < ores.Length; i++) _at[i] = home;
        if (!loan) return;
        _sold[IndexOf(loan)] = true;
        _at[IndexOf(loan)] = null;
    }

    void Start() { if (loan) loan.gameObject.SetActive(false); }   // OreView.Awake가 끝난 뒤

    /// <summary>지금 재료가 손님이 맡긴 검.</summary>
    public bool OnLoan => loan && Current == loan;
    /// <summary>손님이 맡긴 검 칸.</summary>
    public OreView Loan => loan;
    public bool IsLoan(int i) => ores[i] == loan;

    /// <summary>손님 검을 sword 구성의 완제품(칼날 연마율 grind)으로 접수 창구 rest에 내놓는다. 칸 번호를 돌려준다.</summary>
    public int Lend(SwordLoadout sword, float grind, Pose rest)
    {
        int i = IndexOf(loan);
        _sold[i] = false;
        _at[i] = loanDesk;
        _slot[i] = null;
        _loose[i] = default;
        loan.gameObject.SetActive(true);
        loan.Restore();
        loan.SetDesign(sword.blade);
        loan.ResetShape(true);
        loan.Dress(sword);
        loan.transform.SetPositionAndRotation(rest.position, rest.rotation);
        loan.Gloss.SetLevel(grind);
        if (i == _current) Changed?.Invoke();
        return i;
    }

    /// <summary>터치 콜라이더의 광석(없으면 null).</summary>
    public OreView Find(Collider touch)
    {
        foreach (var o in ores) if (o.Touch == touch) return o;
        return null;
    }

    public int IndexOf(OreView ore) => Array.IndexOf(ores, ore);

    /// <summary>ore가 놓인 작업대(들고 있으면 null).</summary>
    public WorkStation AtOf(OreView ore) => _at[IndexOf(ore)];

    /// <summary>ore로 바꿔 다룰 수 있음: 같은 광석이거나, 지금 광석과 ore가 모두 진열대나 바닥에 놓여 있음.</summary>
    public bool CanSelect(OreView ore)
    {
        if (ore == Current) return true;
        int i = IndexOf(ore);
        return !_sold[i] && (_sold[_current] || Parked(_current)) && Parked(i);
    }

    bool Parked(int i) => IsLoose(i) || (_at[i] && (_at[i] == home || _at[i] == loanDesk));

    bool IsLoose(int i) => _loose[i].width > 0f;

    /// <summary>ore가 던져 놓은 채임(바닥·설비 윗면·상점 창구).</summary>
    public bool OnFloor(OreView ore) => IsLoose(IndexOf(ore));

    /// <summary>바닥에 놓인 광석이 body와 겹침(설비를 그 위에 놓지 못하게).</summary>
    public bool FloorBlocked(in Footprint body)
    {
        for (int i = 0; i < ores.Length; i++) if (IsLoose(i) && Footprint.OnFloor(ores[i].transform.position.y) && body.Overlaps(Footprint.At(_loose[i], new Pose(ores[i].transform.position, ores[i].transform.rotation)))) return true;
        return false;
    }

    /// <summary>지금 광석을 바닥에 떨어뜨렸다고 기록한다. size = 차지하는 크기(광석 로컬 x, z).</summary>
    public void SetDown(Rect size)
    {
        Lift();
        _loose[_current] = size;
    }

    /// <summary>ore를 지금 광석으로(CanSelect일 때만). 바뀌면 true.</summary>
    public bool Select(OreView ore)
    {
        if (ore == Current || !CanSelect(ore)) return false;
        _current = IndexOf(ore);
        Changed?.Invoke();
        return true;
    }

    /// <summary>지금 광석을 집어 듦: 놓였던 칼날 자리를 비운다.</summary>
    public void Lift()
    {
        _at[_current] = null;
        _slot[_current] = null;
        _loose[_current] = default;
    }

    public bool IsSold(int i) => _sold[i];

    /// <summary>판매해 비어 있어 새 광석을 들일 수 있는 자리(손님 검 칸은 아님).</summary>
    public bool CanRestock(int i) => _sold[i] && ores[i] != loan;

    /// <summary>지금 광석을 판매함(손님 검은 돌려줌): 숨기고 놓인 곳·칼날 자리 기록을 비운다.</summary>
    public void Sell()
    {
        _sold[_current] = true;
        _at[_current] = null;
        _slot[_current] = null;
        _loose[_current] = default;
        Current.gameObject.SetActive(false);
    }

    /// <summary>i번 광석을 새로 들여옴(원석 복구는 OreView.Restore): 작업대 처음 자리에 다시 보인다.</summary>
    public void Restock(int i)
    {
        _sold[i] = false;
        _at[i] = home;
        _slot[i] = null;
        ores[i].gameObject.SetActive(true);
        if (i == _current) Changed?.Invoke();   // 팔린 광석이 지금 광석이었으면 도안서 등 다시 표시
    }

    /// <summary>새로 들여온 i번 광석이 상점 창구에 나와 있음(진열대가 아니라 던져 놓은 것처럼 집음). size = 차지하는 크기(광석 로컬 x, z).</summary>
    public void Deliver(int i, Rect size)
    {
        Restock(i);
        _at[i] = null;
        _loose[i] = size;
    }

    /// <summary>진열대에 남은 칼날 자리. 없으면 false.</summary>
    public bool FreeSlot(out Pose pose)
    {
        for (int i = 0; i < displaySlots.Length; i++)
        {
            var s = displaySlots[OnLoan ? displaySlots.Length - 1 - i : i];   // 손님 검은 끝자리부터: 앞자리는 손잡이가 작업대 원석 자리와 겹침
            if (Array.IndexOf(_slot, s) >= 0) continue;
            pose = new Pose(s.position, s.rotation);
            return true;
        }
        pose = default;
        return false;
    }

    /// <summary>지금 광석을 station의 칼날 자리(pose 위치)에 놓았다고 기록한다. 덩어리를 원래 자리에 둔 경우 slot 없이 station만.</summary>
    public void Place(WorkStation station, Pose? slotPose)
    {
        Lift();
        _at[_current] = station;
        if (slotPose is not Pose p) return;
        foreach (var s in displaySlots)
            if ((s.position - p.position).sqrMagnitude < 1e-6f) { _slot[_current] = s; break; }
    }
}
