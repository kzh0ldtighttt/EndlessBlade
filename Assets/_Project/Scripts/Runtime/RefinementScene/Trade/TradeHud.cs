using UnityEngine;
using UnityEngine.UI;

/// <summary>수주·판매 표시: 소지금(항상), 받은 계약(구석), 거절·정산 결과(잠시), 창구 조준 중 확인표·가격. 상태는 모두 아이콘 + 숫자·표식이다.
/// 만족 목표는 어디에도 보이지 않는다.</summary>
public class TradeHud : MonoBehaviour
{
    [SerializeField] IconLabel money;
    [Header("받은 계약(최소치)")]
    [SerializeField] GameObject order;
    [SerializeField] RawImage orderDesign;
    [SerializeField] IconLabel orderGrind, orderQuench, orderPay;
    const string GrindNeed = "{0}%↑", QuenchNeed = "{0}↑";
    [Header("납품 창구 확인표(요구 도안 + 맞음 표식, 지금 값 / 최소치)")]
    [SerializeField] GameObject check;
    [SerializeField] RawImage checkDesign;
    [SerializeField] IconLabel checkMatch, checkGrind, checkQuench, checkGem;
    [Header("광석 가격")]
    [SerializeField] IconLabel price;
    [Header("거절·정산 결과(잠시 표시)")]
    [SerializeField] GameObject result;
    [SerializeField] IconLabel verdict;
    [SerializeField] RawImage resultDesign;
    [Tooltip("거절 때 도안 옆 X")]
    [SerializeField] IconLabel resultMatch;
    [SerializeField] IconLabel resultPay, resultGrind, resultQuench, resultGem, resultTotal, resultFame;
    [SerializeField, Min(0.5f)] float resultSeconds = 4f;

    float _hideAt;
    int _checkKey = -1, _price = -1;

    void Awake()
    {
        order.SetActive(false);
        check.SetActive(false);
        price.Hide();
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

    /// <summary>광석 가격 칸. 켜고 끄기는 InteractionHud.</summary>
    public GameObject Price(int amount)
    {
        if (amount != _price) { _price = amount; price.Show(amount.ToString()); }
        return price.gameObject;
    }

    public void ShowPurse(Purse purse) => money.Count(purse.Money);

    public void HideOrder() => order.SetActive(false);

    public void ShowOrder(in TradeNeed o)
    {
        _checkKey = -1;   // 다음 주문의 확인표는 새 최소치로
        order.SetActive(true);
        SetDesign(orderDesign, o.design);
        orderGrind.Show(string.Format(GrindNeed, o.minGrind));
        if (o.minQuench > 0) orderQuench.Show(string.Format(QuenchNeed, o.minQuench)); else orderQuench.Hide();
        orderPay.Show(o.pay.ToString());
    }

    /// <summary>거절: X와 걸린 항목 아이콘만.</summary>
    public void ShowRefusal(Refusal r, PartDefinition design)
    {
        ShowResult(false);
        if ((r & Refusal.WrongDesign) != 0) { SetDesign(resultDesign, design); resultMatch.Show(false); }
        if ((r & Refusal.LowGrind) != 0) resultGrind.Show(false);
        if ((r & Refusal.LowQuench) != 0) resultQuench.Show(false);
    }

    /// <summary>정산: 실제 지급액만, 0에서 굴러 올라간다. 목표 도달 여부는 보이지 않는다.</summary>
    public void ShowSettlement(Settlement s)
    {
        ShowResult(true);
        resultPay.Count(s.basePay, "{0}", 0);
        resultGrind.Count(s.grindBonus, "+{0}", 0);
        resultQuench.Count(s.quenchBonus, "+{0}", 0);
        resultGem.Count(s.gemPay, "+{0}", 0);
        resultTotal.Count(s.Total, "= {0}", 0);
        resultFame.Count(s.fame, "+{0}", 0);
    }

    /// <summary>수리 보수만(보너스·명성 없음).</summary>
    public void ShowRepairPay(int pay)
    {
        ShowResult(true);
        resultPay.Count(pay, "{0}", 0);
    }

    /// <summary>결과 칸을 켜고 항목은 모두 비운다.</summary>
    void ShowResult(bool ok)
    {
        result.SetActive(true);
        verdict.Show(ok);
        SetDesign(resultDesign, null);
        resultMatch.Hide(); resultPay.Hide(); resultGrind.Hide(); resultQuench.Hide(); resultGem.Hide(); resultTotal.Hide(); resultFame.Hide();
        _hideAt = Time.time + resultSeconds;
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
        if (_hideAt > 0f && Time.time >= _hideAt) { _hideAt = 0f; result.SetActive(false); }
    }
}
