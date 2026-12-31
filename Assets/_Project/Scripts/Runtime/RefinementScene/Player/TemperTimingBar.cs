using UnityEngine;
using UnityEngine.UI;

/// <summary>담금질 준비 타격의 타이밍 막대: 망치 한 쌍이 양 끝에서 함께 나와 가운데에서 만난다. 겹쳐 있을 때 치면 부딪치며 빛나고, 아니면 바깥으로 튕긴다. 시간과 판정은 HammerTiming이 갖고, 여기서는 그림의 실제 폭을 알려 주고 그대로 그린다.</summary>
public class TemperTimingBar : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [Tooltip("켜고 끌 막대(가로 폭 = 망치가 오가는 범위)")]
    [SerializeField] RectTransform bar;
    [Tooltip("왼쪽·오른쪽 망치(pivot = 타격면 쪽 끝, 오른쪽은 좌우 반전)")]
    [SerializeField] Image left, right;
    [Tooltip("망치 그림에서 실제로 보이는 가로 범위(칸 폭에 대한 비율: 자루 쪽 끝, 타격면). 판정 폭이 됨")]
    [SerializeField] Vector2 visible = new Vector2(0.133f, 0.992f);
    [Tooltip("맞부딪칠 때 가운데의 빛")]
    [SerializeField] RawImage flash;
    [Tooltip("빗나갔을 때 바깥으로 튕기는 거리")]
    [SerializeField, Min(0f)] float bounce = 40f;

    void Awake() => bar.gameObject.SetActive(false);

    void LateUpdate()
    {
        var timing = forging.Timing;
        if (bar.gameObject.activeSelf != timing.Running) bar.gameObject.SetActive(timing.Running);
        if (!timing.Running) return;
        float box = left.rectTransform.rect.width, width = box * (visible.y - visible.x);
        float run = bar.rect.width * 0.5f - width;   // 타격면이 가는 거리: 처음에 망치가 막대 끝 안쪽에 듦
        timing.OverlapShare = width / run;
        float x = run * (1f - timing.Progress), alpha = timing.Alpha, scale = 1f, light = 0f, t = timing.OutcomeProgress;
        if (timing.Outcome == HammerTiming.Result.Hit)
        {
            x = 0f;
            alpha = 1f - t * t;
            light = 1f - t;
            scale = 1f + 0.25f * light;
        }
        else if (timing.Outcome == HammerTiming.Result.Miss)
        {
            x += (x < 0f ? -bounce : bounce) * t * (2f - t);
            alpha = 1f - t;
        }
        x -= box * (1f - visible.y) * scale;   // 칸 끝이 아니라 그림의 타격면이 x에 오게
        Place(left, -x, scale, scale, alpha);
        Place(right, x, -scale, scale, alpha);
        flash.canvasRenderer.SetAlpha(light);
    }

    static void Place(Image hammer, float x, float scaleX, float scaleY, float alpha)
    {
        hammer.rectTransform.anchoredPosition = new Vector2(x, 0f);
        hammer.rectTransform.localScale = new Vector3(scaleX, scaleY, 1f);
        hammer.canvasRenderer.SetAlpha(alpha);
    }
}
