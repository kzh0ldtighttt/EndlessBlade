using UnityEngine;

/// <summary>담금질 준비 타격의 타이밍 막대: 망치 한 쌍이 양 끝에서 함께 나와 가운데에서 맞부딪친다. 시간과 판정은 HammerTiming이 갖고, 여기서는 그대로 그리기만 한다.</summary>
public class TemperTimingBar : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [Tooltip("켜고 끌 막대(가로 폭 = 망치가 오가는 범위)")]
    [SerializeField] RectTransform bar;
    [Tooltip("가운데 판정 구간(폭은 판정 시간에 맞춰 정함)")]
    [SerializeField] RectTransform zone;
    [Tooltip("왼쪽·오른쪽 망치(pivot = 타격면 쪽 끝, 오른쪽은 좌우 반전)")]
    [SerializeField] RectTransform left, right;

    void Awake() => bar.gameObject.SetActive(false);

    void LateUpdate()
    {
        var timing = forging.Timing;
        if (bar.gameObject.activeSelf != timing.Running) bar.gameObject.SetActive(timing.Running);
        if (!timing.Running) return;
        float run = bar.rect.width * 0.5f - left.rect.width;   // 타격면이 가는 거리: 처음에 망치가 막대 끝 안쪽에 듦
        zone.sizeDelta = new Vector2(2f * run * timing.WindowShare, zone.sizeDelta.y);
        if (left.gameObject.activeSelf != timing.Shown)
        {
            left.gameObject.SetActive(timing.Shown);
            right.gameObject.SetActive(timing.Shown);
        }
        float x = run * (1f - timing.Progress);
        left.anchoredPosition = new Vector2(-x, 0f);
        right.anchoredPosition = new Vector2(x, 0f);
    }
}
