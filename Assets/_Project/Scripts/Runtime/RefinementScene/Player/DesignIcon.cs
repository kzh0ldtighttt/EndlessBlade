using UnityEngine;
using UnityEngine.UI;

/// <summary>왼쪽 위 도안(칼날 윤곽) 아이콘. 양피지를 조준하면 그 도안을, 아니면 작업 중인 재료의 도안을 보이고, 남은 작업 가능 온도(다 달구면 가득, 재가열 하한에서 빔)만큼 칼끝 쪽으로 달군 색을 채운다.</summary>
public class DesignIcon : MonoBehaviour
{
    [SerializeField] RawImage icon;
    [Tooltip("달군 색을 채우는 같은 그림(icon의 자식, 왼쪽부터 온도만큼 폭을 차지)")]
    [SerializeField] RawImage heat;
    [Tooltip("칼날 그림의 길이(기준 해상도 단위). 여백이 다른 그림도 이 길이로 맞추고 높이는 비율대로")]
    [SerializeField, Min(1f)] float length = 180f;
    [Tooltip("달군 색: 막 달궈지기 시작, 가득 달굼")]
    [SerializeField] Color warm = new Color(0.72f, 0.12f, 0.05f), hot = new Color(1f, 0.62f, 0.12f);

    Texture _aimed, _working, _fitted;   // _fitted = 크기를 맞춰 둔 그림(픽셀을 또 읽지 않게)
    Rect _area = new Rect(0f, 0f, 1f, 1f);
    float _heat;

    /// <summary>조준한 양피지의 도안(null = 조준하지 않음).</summary>
    public void ShowAimed(Texture design)
    {
        if (design == _aimed) return;
        _aimed = design;
        Draw();
    }

    /// <summary>작업 중인 재료의 도안(null = 없음)과 남은 작업 가능 온도(0~1).</summary>
    public void ShowWorking(Texture design, float heat01)
    {
        heat01 = Mathf.Ceil(heat01 * 100f) / 100f;   // 끊어서 바꿔 캔버스를 매 프레임 다시 그리지 않음
        if (design == _working && heat01 == _heat) return;
        _working = design;
        _heat = heat01;
        Draw();
    }

    void Draw()
    {
        var design = _aimed ? _aimed : _working;
        gameObject.SetActive(design);
        if (!design) return;
        icon.texture = heat.texture = design;
        if (design != _fitted && design is Texture2D t) Fit(t);
        float level = _aimed ? 0f : _heat;
        heat.enabled = level > 0f;
        heat.color = Color.Lerp(warm, hot, level);
        heat.rectTransform.anchorMax = new Vector2(level, 1f);
        heat.uvRect = new Rect(_area.x, _area.y, _area.width * level, _area.height);
    }

    /// <summary>여백을 뺀 칼날 그림만 length 길이로 보인다(왼쪽 위 고정, 원본 비율).</summary>
    void Fit(Texture2D design)
    {
        _fitted = design;
        _area = SilhouetteRect.Of(design.GetPixels32(), design.width, design.height);
        icon.uvRect = _area;
        icon.rectTransform.sizeDelta = new Vector2(length, length * (_area.height * design.height) / (_area.width * design.width));
    }
}
