using UnityEngine;
using UnityEngine.UI;

/// <summary>담금질 준비 타격의 타이밍 막대: 같은 방향을 보는 망치 한 쌍이 양 끝에서 함께 나와 가운데에서 똑같이 포개진다. 겹쳐 있을 때 치면 한 자루로 포개지며 빛나고, 아니면 바깥으로 튕긴다. 시간과 판정은 HammerTiming이 갖고, 여기서는 그림의 실제 폭을 알려 주고 그대로 그린다.</summary>
public class TemperTimingBar : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [Tooltip("켜고 끌 막대(가로 폭 = 망치가 오가는 범위)")]
    [SerializeField] RectTransform bar;
    [Tooltip("왼쪽·오른쪽에서 나오는 망치(같은 그림·같은 방향)")]
    [SerializeField] Image left, right;
    [Tooltip("망치 그림에서 실제로 보이는 가로 범위(칸 폭에 대한 비율: 자루 쪽 끝, 타격면). 판정 폭이 됨")]
    [SerializeField] Vector2 visible = new Vector2(0.133f, 0.992f);
    [Tooltip("포개질 때 가운데의 빛")]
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
        float run = (bar.rect.width - width) * 0.5f;   // 보이는 그림의 가운데가 가는 거리: 처음에 망치가 막대 끝 안쪽에 듦
        timing.OverlapShare = width * 0.5f / run;
        timing.Drawn();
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
            x += (x < 0f ? -bounce : bounce) * t * (2f - t);   // 오던 쪽으로 튕겨 나감
            alpha = 1f - t;
        }
        float shift = box * ((visible.x + visible.y) * 0.5f - left.rectTransform.pivot.x) * scale;   // pivot에서 보이는 그림의 가운데까지
        Place(left, -x - shift, scale, alpha);
        Place(right, x - shift, scale, alpha);
        flash.canvasRenderer.SetAlpha(light);
    }

    static void Place(Image hammer, float x, float scale, float alpha)
    {
        hammer.rectTransform.anchoredPosition = new Vector2(x, 0f);
        hammer.rectTransform.localScale = new Vector3(scale, scale, 1f);
        hammer.canvasRenderer.SetAlpha(alpha);
    }
}
