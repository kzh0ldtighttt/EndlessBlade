using UnityEngine;
using UnityEngine.UI;

/// <summary>제작 주문의 제한 시간 막대: 구간 칸 셋의 폭을 구간 길이 비율로 나누고, 1구간(오른쪽 끝)부터 줄어든다. 색·칸 사이 틈은 프리팹이 정한다.</summary>
public class OrderTimerBar : MonoBehaviour
{
    [Tooltip("1·2·3구간 칸(바탕). 가로 앵커는 코드가 정함")]
    [SerializeField] RectTransform[] sections;
    [Tooltip("1·2·3구간 채움(Filled·Horizontal·Left). Source Image가 비면 줄어들지 않음")]
    [SerializeField] Image[] fills;

    const float Steps = 100f;

    public void Begin(SwordOrder o)
    {
        var s = o.terms.sectionSeconds;
        float total = Mathf.Max(0.001f, s.x + s.y + s.z), right = 1f;
        for (int i = 0; i < sections.Length; i++)
        {
            float left = right - s[i] / total;
            sections[i].anchorMin = new Vector2(left, 0f);
            sections[i].anchorMax = new Vector2(right, 1f);
            right = left;
        }
        Draw(o);
    }

    public void Draw(SwordOrder o)
    {
        for (int i = 0; i < fills.Length; i++) fills[i].fillAmount = Mathf.Ceil(o.Left(i) * Steps) / Steps;   // 끊어서 바꿔 캔버스를 매 프레임 다시 그리지 않음
    }
}
