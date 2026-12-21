using UnityEngine;
using UnityEngine.UI;

/// <summary>수주·판매 표시: 소지금(항상), 받은 계약(구석), 거절·정산 결과(잠시). 창구 조준 안내 문구도 여기서 만들어(바뀐 때만) InteractionHud에 넘긴다.
/// 문구는 합의된 것만(소지금, 수주 받기, 주문, 납품 확인표·판매, 납품 불가 사유, 만족/불만족 정산, 광석 구매).</summary>
public class TradeHud : MonoBehaviour
{
    [SerializeField] Text money;
    [SerializeField] string moneyFormat = "소지금 {0}G";
    [SerializeField] Text order;
    [SerializeField] string orderFormat = "주문: {0}\n연마 {1}%↑ (요구 {2}%)\n담금질 {3}회↑ (요구 {4}회)\n대금 {5}G";
    [Tooltip("거절·정산 결과(잠시 표시)")]
    [SerializeField] Text result;
    [SerializeField, Min(0.5f)] float resultSeconds = 4f;
    [SerializeField] string takeOrderText = "[E] 수주 받기";
    [SerializeField] string checkFormat = "도안 {0} · 연마 {1}% · 담금질 {2}회 · 세트 {3} · 보석 {4}\n[E] 판매";
    [SerializeField] string matchText = "일치";
    [SerializeField] string mismatchText = "다름";
    [SerializeField] string yesText = "예";
    [SerializeField] string noText = "아니오";
    [SerializeField] string refusalFormat = "납품 불가: {0}";
    [SerializeField] string wrongDesignText = "도안이 다름";
    [SerializeField] string lowGrindText = "연마 부족";
    [SerializeField] string lowQuenchText = "담금질 부족";
    [SerializeField] string settleFormat = "{0} 정산\n기본 대금 {1}G\n연마 보너스 +{2}G\n담금질 보너스 +{3}G\n보석 +{4}G\n명성 +{5}\n합계 {6}G";
    [SerializeField] string satisfiedText = "만족";
    [SerializeField] string unsatisfiedText = "불만족";
    [SerializeField] string buyFormat = "[E] 광석 구매 ({0} {1}G)";

    float _hideAt;
    int _checkKey = -1, _buyKey = -1;
    string _check, _buy;

    public string TakeOrderText => takeOrderText;

    /// <summary>납품 창구 확인표(같은 값이면 이전 문자열 재사용).</summary>
    public string CheckText(in SwordFacts f, SwordContract c)
    {
        int key = ((f.design == c.design ? 1 : 0) * 2 + (f.Set ? 1 : 0)) * 2 + (f.gem ? 1 : 0) + f.grindPercent * 8 + f.quenches * 8000;
        if (key != _checkKey)
        {
            _checkKey = key;
            _check = string.Format(checkFormat, f.design == c.design ? matchText : mismatchText, f.grindPercent, f.quenches, f.Set ? yesText : noText, f.gem ? yesText : noText);
        }
        return _check;
    }

    public string BuyText(int index, string oreName, int price)
    {
        if (index != _buyKey) { _buyKey = index; _buy = string.Format(buyFormat, oreName, price); }
        return _buy;
    }

    public void ShowPurse(Purse purse) => money.text = string.Format(moneyFormat, purse.Money);

    public void ShowOrder(SwordContract c) => order.text = c ? string.Format(orderFormat, c.design ? c.design.displayName : "", c.minGrind, c.needGrind, c.minQuench, c.needQuench, c.basePrice) : "";

    public void ShowRefusal(Refusal r)
    {
        string reasons = "";
        if ((r & Refusal.WrongDesign) != 0) reasons = wrongDesignText;
        if ((r & Refusal.LowGrind) != 0) reasons += (reasons.Length > 0 ? ", " : "") + lowGrindText;
        if ((r & Refusal.LowQuench) != 0) reasons += (reasons.Length > 0 ? ", " : "") + lowQuenchText;
        Show(string.Format(refusalFormat, reasons));
    }

    public void ShowSettlement(Settlement s) => Show(string.Format(settleFormat, s.satisfied ? satisfiedText : unsatisfiedText, s.basePay, s.grindBonus, s.quenchBonus, s.gemPay, s.fame, s.Total));

    void Show(string text)
    {
        result.text = text;
        _hideAt = Time.time + resultSeconds;
    }

    void Update()
    {
        if (_hideAt > 0f && Time.time >= _hideAt) { _hideAt = 0f; result.text = ""; }
    }
}
