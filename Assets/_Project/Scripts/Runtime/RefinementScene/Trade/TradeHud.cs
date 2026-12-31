using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>수주·판매 표시: 소지금(항상), 받은 계약(구석, 제작 주문은 보수 대신 제한 시간 막대), 거절(잠시)·정산 결과(확인할 때까지), 창구 조준 중 확인표. 상태는 모두 아이콘 + 숫자·표식이다.
/// 만족 목표는 어디에도 보이지 않는다.</summary>
public class TradeHud : MonoBehaviour
{
    [SerializeField] IconLabel money;
    [Header("받은 계약(지금 값/최소치)")]
    [SerializeField] GameObject order;
    [Tooltip("받은 계약·칼날 수치 칸이 나타나고 사라지는 시간(초)")]
    [SerializeField, Min(0f)] float orderFade = 0.3f;
    [SerializeField] RawImage orderDesign;
    [SerializeField] IconLabel orderGrind, orderQuench;
    [Tooltip("보수 금액(수리 의뢰만)")]
    [SerializeField] IconLabel orderPay;
    [Tooltip("보수 칸 자리의 3구간 막대(제작 주문만)")]
    [SerializeField] OrderTimerBar orderTimer;
    const string GrindNeed = "{0}%↑", QuenchNeed = "{0}↑";
    [Header("납품 창구 확인표(요구 도안 + 맞음 표식, 지금 값 / 최소치)")]
    [SerializeField] GameObject check;
    [SerializeField] RawImage checkDesign;
    [SerializeField] IconLabel checkMatch, checkGrind, checkQuench, checkGem;
    [Header("거절·정산 결과")]
    [SerializeField] GameObject result;
    [SerializeField] IconLabel verdict;
    [SerializeField] RawImage resultDesign;
    [Tooltip("거절 때 도안 옆 X")]
    [SerializeField] IconLabel resultMatch;
    [SerializeField] IconLabel resultPay, resultGrind, resultQuench, resultGem, resultTotal, resultFame;
    [Tooltip("납품한 구간의 시간 보너스(없으면 숨김)")]
    [SerializeField] IconLabel resultTime;
    [Tooltip("거절 표시 시간(초). 정산은 E로 확인할 때까지")]
    [SerializeField, Min(0.5f)] float resultSeconds = 4f;
    [Tooltip("정산 항목 하나를 띄우고 다음 항목까지(초)")]
    [SerializeField, Min(0f)] float stepSeconds = 0.3f;

    float _hideAt;
    int _checkKey = -1;
    TradeNeed _need;   // 받은 계약의 최소치
    int _grind = -1, _quench = -1;   // 마지막으로 보인 지금 값(-1 = 아직 없음)
    CanvasGroup _orderGroup;
    bool _orderOn;   // 나타나 있어야 함(사라지는 동안에는 false인 채 마지막 값이 남음)
    bool _revealing, _rush;   // _rush: 순서를 기다리지 않고 나머지를 바로 띄움

    /// <summary>정산 결과가 떠 있음(E로 확인할 때까지).</summary>
    public bool ResultOpen { get; private set; }

    void Awake()
    {
        _orderGroup = order.GetComponent<CanvasGroup>();
        _orderGroup.alpha = 0f;
        order.SetActive(false);
        check.SetActive(false);
        result.SetActive(false);
    }

    /// <summary>납품 창구 확인표(같은 값이면 그대로). 켜고 끄기는 InteractionHud.</summary>
    public GameObject Check(in SwordFacts f, in TradeNeed o)
    {
        bool match = f.design == o.design;
        int key = (match ? 2 : 0) + (f.gem ? 1 : 0) + f.grindPercent * 4 + f.quenches * 4000;
        if (key != _checkKey)
        {
            _checkKey = key;
            checkMatch.Show(match);
            checkGrind.Show(f.grindPercent + "% / " + string.Format(GrindNeed, o.minGrind));
            if (o.minQuench > 0) checkQuench.Show(f.quenches + " / " + string.Format(QuenchNeed, o.minQuench)); else checkQuench.Hide();
            if (o.gemPays) checkGem.Show(f.gem); else checkGem.Hide();
        }
        SetDesign(checkDesign, o.design);
        return check;
    }

    public void ShowPurse(Purse purse) => money.Count(purse.Money);

    public void HideOrder() => _orderOn = false;   // 다 흐려지면 Update가 끔

    /// <summary>timed = 제한 시간이 있는 제작 주문(수리 의뢰는 null).</summary>
    public void ShowOrder(in TradeNeed o, SwordOrder timed = null)
    {
        _checkKey = -1;   // 다음 주문의 확인표는 새 최소치로
        TurnOnOrder();
        orderDesign.enabled = true;
        SetDesign(orderDesign, o.design);
        _need = o;
        _grind = _quench = -1;
        ShowProgress(0, 0);   // 지금 값은 TradeCounter가 이어서 넘김
        orderTimer.gameObject.SetActive(timed != null);
        if (timed == null) { orderPay.Show(o.pay.ToString()); return; }
        orderPay.Hide();
        orderTimer.Begin(timed);
    }

    /// <summary>의뢰가 없을 때 칼날의 지금 연마율·담금질 횟수만(목표 없음). 도안의 레이아웃 자리는 남겨 의뢰가 있을 때와 같은 높이에 표시한다.</summary>
    public void ShowFree(int grindPercent, int quenches)
    {
        if (_orderOn && grindPercent == _grind && quenches == _quench) return;
        (_grind, _quench) = (grindPercent, quenches);
        orderDesign.gameObject.SetActive(true);
        orderDesign.enabled = false;
        orderPay.Hide();
        orderTimer.gameObject.SetActive(false);
        orderGrind.Show(grindPercent + "%");
        orderQuench.Show(quenches.ToString());
        TurnOnOrder();
    }

    void TurnOnOrder()
    {
        _orderOn = true;
        order.SetActive(true);
    }

    /// <summary>받은 계약의 지금 값/최소치(값이 바뀔 때만 다시 씀). 담금질 최소치가 없으면 그 칸은 숨김.</summary>
    public void ShowProgress(int grindPercent, int quenches)
    {
        if (grindPercent == _grind && quenches == _quench) return;
        (_grind, _quench) = (grindPercent, quenches);
        orderGrind.Show(grindPercent + "%/" + _need.minGrind + "%");
        if (_need.minQuench > 0) orderQuench.Show(quenches + "/" + _need.minQuench); else orderQuench.Hide();
    }

    public void ShowTime(SwordOrder o) => orderTimer.Draw(o);

    /// <summary>거절: X와 걸린 항목 아이콘만.</summary>
    public void ShowRefusal(Refusal r, PartDefinition design)
    {
        ShowResult(false);
        if ((r & Refusal.WrongDesign) != 0) { SetDesign(resultDesign, design); resultMatch.Show(false); }
        if ((r & Refusal.LowGrind) != 0) resultGrind.Show(false);
        if ((r & Refusal.LowQuench) != 0) resultQuench.Show(false);
    }

    /// <summary>정산: 지급 항목을 하나씩 차례로 띄우고, 확인(ConfirmResult)할 때까지 남긴다. 목표 도달 여부는 보이지 않는다.</summary>
    public void ShowSettlement(Settlement s)
    {
        ShowResult(true);
        StartCoroutine(Reveal(s));
    }

    IEnumerator Reveal(Settlement s)
    {
        ResultOpen = _revealing = true;
        yield return Step(resultPay, s.basePay, "{0}");
        if (s.timeBonus > 0) yield return Step(resultTime, s.timeBonus, "+{0}");
        yield return Step(resultQuench, s.quenchBonus, "+{0}");
        yield return Step(resultGrind, s.grindBonus, "+{0}");
        if (s.gemPay > 0) yield return Step(resultGem, s.gemPay, "+{0}");
        yield return Step(resultTotal, s.Total, "= {0}");
        yield return Step(resultFame, s.fame, "+{0}");
        _revealing = false;
    }

    /// <summary>항목 하나를 0에서 굴려 올리고 다음 항목까지 기다린다(확인을 누르면 나머지를 바로 다 띄움).</summary>
    IEnumerator Step(IconLabel label, int value, string format)
    {
        label.Count(value, format, 0);
        for (float t = 0f; t < stepSeconds && !_rush; t += Time.deltaTime) yield return null;
    }

    /// <summary>띄우는 중이면 나머지를 바로 보이고, 다 보였으면 결과를 닫는다.</summary>
    public void ConfirmResult()
    {
        if (_revealing) { _rush = true; return; }
        ResultOpen = false;
        result.SetActive(false);
    }

    /// <summary>수리 보수만(보너스·명성 없음). 확인할 때까지 남긴다.</summary>
    public void ShowRepairPay(int pay)
    {
        ShowResult(true);
        ResultOpen = true;
        resultPay.Count(pay, "{0}", 0);
    }

    /// <summary>결과 칸을 켜고 항목은 모두 비운다.</summary>
    void ShowResult(bool ok)
    {
        result.SetActive(true);
        verdict.Show(ok);
        SetDesign(resultDesign, null);
        resultMatch.Hide(); resultPay.Hide(); resultTime.Hide(); resultGrind.Hide(); resultQuench.Hide(); resultGem.Hide(); resultTotal.Hide(); resultFame.Hide();
        _hideAt = ok ? 0f : Time.time + resultSeconds;   // 정산은 확인할 때까지
        _rush = false;
    }

    /// <summary>도안 아이콘을 칸(LayoutElement 크기)에 맞춰 보인다. 아이콘이 없으면 숨김.</summary>
    public static void SetDesign(RawImage image, PartDefinition design)
    {
        var icon = design ? design.grindIcon : null;
        image.gameObject.SetActive(icon);
        if (image.texture == icon) return;   // 확인표는 매 프레임 부름
        image.texture = icon;
        if (!icon) return;
        var box = image.GetComponent<LayoutElement>();   // 칸 크기는 도안과 상관없이 고정(옆 수치가 밀리지 않게)
        image.uvRect = SilhouetteRect.Fit(SilhouetteRect.Of(icon.GetPixels32(), icon.width, icon.height), icon.width, icon.height, box.preferredHeight / box.preferredWidth);
    }

    void Update()
    {
        if (order.activeSelf)
        {
            _orderGroup.alpha = Mathf.MoveTowards(_orderGroup.alpha, _orderOn ? 1f : 0f, orderFade > 0f ? Time.deltaTime / orderFade : 1f);
            if (!_orderOn && _orderGroup.alpha <= 0f) order.SetActive(false);
        }
        if (_hideAt > 0f && Time.time >= _hideAt) { _hideAt = 0f; result.SetActive(false); }
    }
}
