using UnityEngine;
using UnityEngine.UI;

/// <summary>연마 작업 모드 진행도: 좌측 상단 작은 칼날 아이콘 두 개(위 = 앞면(면 0), 아래 = 뒷면(면 1)). 칸별 연마량을 0% 빨강 ~ 100% 초록으로 칠하고
/// 지금 숫돌에 닿는 면(GrindingStation.DownFace)에 테두리를 켠다. 연마 모드가 아니면 숨기고, 연마 상태는 GrindGloss의 지도에서 그대로 이어 읽는다.
/// 실루엣 = 칼날 모델의 칸별 반폭(뿌리 왼쪽 → 칼끝 오른쪽). 텍스처는 처음 한 번 만들고 바뀐 때만 다시 칠한다.</summary>
public class GrindProgressHud : MonoBehaviour
{
    [SerializeField] GrindingStation grinder;
    [Tooltip("작업대의 광석들(연마 지도는 지금 광석의 것)")]
    [SerializeField] OreSet ores;
    [Tooltip("켜고 끌 묶음(아이콘 두 개의 부모)")]
    [SerializeField] GameObject root;
    [SerializeField] RawImage front, back;
    [Tooltip("지금 작업 중인 면 테두리(앞면, 뒷면 순)")]
    [SerializeField] Behaviour frontFrame, backFrame;
    [SerializeField] Color unground = new Color(0.85f, 0.15f, 0.12f);
    [SerializeField] Color ground = new Color(0.2f, 0.85f, 0.25f);
    [Tooltip("아이콘 텍스처 세로 픽셀(칼날 폭 방향)")]
    [SerializeField, Range(4, 64)] int rows = 12;
    [Tooltip("다시 칠하는 최소 간격(초)")]
    [SerializeField, Min(0f)] float paintInterval = 0.1f;

    Texture2D[] _textures;
    Color32[] _pixels;
    float _painted = -1f, _lastPaint;
    int _face = -1;
    GrindGloss _drawn;   // 마지막으로 칠한 광석의 지도(광석이 바뀌면 다시 칠함)
    GrindGloss gloss => ores.Current.Gloss;

    void Awake() => root.SetActive(false);

    void LateUpdate()
    {
        bool show = grinder.Active && gloss.Ready;
        if (root.activeSelf != show) root.SetActive(show);
        if (!show) return;
        if (_textures == null) Build();
        int face = grinder.DownFace;
        if (face != _face)
        {
            _face = face;
            frontFrame.enabled = face == 0;
            backFrame.enabled = face == 1;
        }
        float progress = gloss.Progress;
        if (_drawn != gloss || (progress != _painted && Time.time - _lastPaint >= paintInterval)) Paint(progress);
    }

    void Build()
    {
        int bins = gloss.Width.Length;
        _textures = new Texture2D[2];
        for (int f = 0; f < 2; f++) _textures[f] = new Texture2D(bins, rows, TextureFormat.RGBA32, false) { name = "GrindProgress" + f, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        front.texture = _textures[0];
        back.texture = _textures[1];
        _pixels = new Color32[bins * rows];
        Paint(gloss.Progress);
    }

    void Paint(float progress)
    {
        _painted = progress;
        _drawn = gloss;
        _lastPaint = Time.time;
        var width = gloss.Width;
        var level = gloss.Map.Level;
        int bins = width.Length;
        for (int f = 0; f < 2; f++)
        {
            for (int b = 0; b < bins; b++)
            {
                Color32 c = Color.Lerp(unground, ground, level[f * bins + b]);
                float half = width[b] * rows * 0.5f;
                for (int y = 0; y < rows; y++)
                {
                    float d = Mathf.Abs(y + 0.5f - rows * 0.5f);
                    c.a = (byte)(255f * Mathf.Clamp01(half - d + 0.5f));   // 가장자리 반 픽셀 부드럽게
                    _pixels[y * bins + b] = c;
                }
            }
            _textures[f].SetPixels32(_pixels);
            _textures[f].Apply(false);
        }
    }

    void OnDestroy()
    {
        if (_textures == null) return;
        foreach (var t in _textures) Destroy(t);
    }
}
