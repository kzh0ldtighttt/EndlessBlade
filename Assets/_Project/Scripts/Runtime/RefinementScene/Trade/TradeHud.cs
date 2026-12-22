using UnityEngine;
using UnityEngine.UI;

/// <summary>수주·판매 표시: 소지금(항상), 받은 계약(구석), 거절·정산 결과(잠시), 창구 조준 중 확인표·가격. 상태는 모두 아이콘 + 숫자·표식이고,
/// 글자는 누를 수 있는 키 안내(수주 받기, 판매, 광석 구매)만 만들어 InteractionHud에 넘긴다.</summary>
public class TradeHud : MonoBehaviour
{
    [SerializeField] IconLabel money;
    [Header("받은 계약(최소 / 요구)")]
    [SerializeField] GameObject order;
    [SerializeField] RawImage orderDesign;
    [SerializeField] IconLabel orderGrind, orderQuench, orderPay;
    [SerializeField] string grindNeedFormat = "{0}%↑ / {1}%";
    [SerializeField] string quenchNeedFormat = "{0}↑ / {1}";
    [Header("납품 창구 확인표")]
    [SerializeField] GameObject check;
    [SerializeField] RawImage checkDesign;
    [SerializeField] IconLabel checkMatch, checkGrind, checkQuench, checkSet, checkGem;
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
    [Header("키 안내")]
    [SerializeField] string takeOrderText = "[E] 수주 받기";
    [SerializeField] string sellText = "[E] 판매";
    [SerializeField] string buyFormat = "[E] 광석 구매 ({0})";

    float _hideAt;
    int _checkKey = -1, _buyKey = -1, _price = -1;
    string _buy;

    public string TakeOrderText => takeOrderText;
    public string SellText => sellText;

    void Awake()
    {
        order.SetActive(false);
        check.SetActive(false);
        price.Hide();
        result.SetActive(false);
    }

    /// <summary>납품 창구 확인표(같은 값이면 그대로). 켜고 끄기는 InteractionHud.</summary>
    public GameObject Check(in SwordFacts f, SwordContract c)
    {
        bool match = f.design == c.design;
        int key = ((match ? 1 : 0) * 2 + (f.Set ? 1 : 0)) * 2 + (f.gem ? 1 : 0) + f.grindPercent * 8 + f.quenches * 8000;
        if (key != _checkKey)
        {
            _checkKey = key;
            checkMatch.Show(match);
            checkGrind.Show(f.grindPercent + "%");
            checkQuench.Show(f.quenches.ToString());
            checkSet.Show(f.Set);
            checkGem.Show(f.gem);
        }
        SetDesign(checkDesign, f.design);
        return check;
    }

    public string BuyText(int index, string oreName)
    {
        if (index != _buyKey) { _buyKey = index; _buy = string.Format(buyFormat, oreName); }
        return _buy;
    }

    /// <summary>광석 가격 칸. 켜고 끄기는 InteractionHud.</summary>
    public GameObject Price(int amount)
    {
        if (amount != _price) { _price = amount; price.Show(amount.ToString()); }
        return price.gameObject;
    }

    public void ShowPurse(Purse purse) => money.Show(purse.Money.ToString());

    public void ShowOrder(SwordContract c)
    {
        order.SetActive(c);
        if (!c) return;
        SetDesign(orderDesign, c.design);
        orderGrind.Show(string.Format(grindNeedFormat, c.minGrind, c.needGrind));
        orderQuench.Show(string.Format(quenchNeedFormat, c.minQuench, c.needQuench));
        orderPay.Show(c.basePrice.ToString());
    }

    /// <summary>거절: X와 걸린 항목 아이콘만.</summary>
    public void ShowRefusal(Refusal r, PartDefinition design)
    {
        ShowResult(false);
        if ((r & Refusal.WrongDesign) != 0) { SetDesign(resultDesign, design); resultMatch.Show(false); }
        if ((r & Refusal.LowGrind) != 0) resultGrind.Show(false);
        if ((r & Refusal.LowQuench) != 0) resultQuench.Show(false);
    }

    public void ShowSettlement(Settlement s)
    {
        ShowResult(s.satisfied);
        resultPay.Show(s.basePay.ToString());
        resultGrind.Show("+" + s.grindBonus);
        resultQuench.Show("+" + s.quenchBonus);
        resultGem.Show("+" + s.gemPay);
        resultTotal.Show("= " + s.Total);
        resultFame.Show("+" + s.fame);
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

    static void SetDesign(RawImage image, PartDefinition design)
    {
        var icon = design ? design.grindIcon : null;
        image.texture = icon;
        image.gameObject.SetActive(icon);
    }

    void Update()
    {
        if (_hideAt > 0f && Time.time >= _hideAt) { _hideAt = 0f; result.SetActive(false); }
    }
}
