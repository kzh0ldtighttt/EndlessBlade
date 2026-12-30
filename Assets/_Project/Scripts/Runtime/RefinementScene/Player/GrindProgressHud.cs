using UnityEngine;
using UnityEngine.UI;

/// <summary>연마 작업 모드 진행도: 좌측 상단 칼날 아이콘 두 개(위 = 앞면(면 0), 아래 = 뒷면(면 1)). 칸별 연마량을 0% 빨강 ~ 100% 초록으로 칠하고
/// 지금 숫돌에 닿는 면(GrindingStation.DownFace)에 테두리를 켠다. 연마 모드가 아니면 숨기고, 연마 상태는 GrindGloss의 지도에서 그대로 이어 읽는다.
/// 실루엣 = 지금 광석 도안(OreView.Design)의 grindIcon(칼날 모델 정투영, 탱 끝까지, 칼끝 오른쪽). 마스크 열마다 지도 길이 칸을 대응(Core/GrindIconMap)하고,
/// 아이콘 아래에는 날 몸체 전체의 면적 가중 연마율(정수 %, GrindMap.Percent)과 담금질 횟수를 둔다. 받은 주문 칸이 같은 칼날의 수치를 요구치와 함께 보여 주면 여기서는 숨긴다. 슴베는 갈지 않으므로 처음부터 완료 색이다. 아이콘은 광석·도안·지도가 바뀔 때만 다시 만든다. 마스크가 없으면 아이콘 칸 전체를 칼날로 본다.
/// 여백을 뺀 칼날 그림이 칸에 꽉 차게 uv로 맞춘다(SilhouetteRect.Fit, 원본 비율).</summary>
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
    [Tooltip("두 아이콘 아래 전체 연마율")]
    [SerializeField] IconLabel total;
    [Tooltip("담금질 횟수(아이콘 + 숫자)")]
    [SerializeField] IconLabel quench;
    [SerializeField] ForgingController forging;
    [Tooltip("받은 주문이 이미 같은 수치를 보여 주는지 확인(비우면 늘 표시)")]
    [SerializeField] TradeCounter trade;
    [SerializeField] Color unground = new Color(0.85f, 0.15f, 0.12f);
    [SerializeField] Color ground = new Color(0.2f, 0.85f, 0.25f);
    [Tooltip("다시 칠하는 최소 간격(초)")]
    [SerializeField, Min(0f)] float paintInterval = 0.1f;

    Texture2D[] _textures;
    Color32[] _pixels;
    Color32[] _binColors;
    byte[] _alpha;
    int[] _columns;
    int _width, _height;
    float _painted = -1f, _lastPaint;
    int _face = -1;
    GrindGloss _drawn;   // 마지막으로 만든 광석의 연마 상태
    GrindMap _map;       // 그 지도(테스트 키로 지우면 새 지도)
    Texture2D _mask;     // 그 도안의 마스크
    GrindGloss gloss => ores.Current.Gloss;
    Texture2D Icon => ores.Current.Design ? ores.Current.Design.grindIcon : null;

    void Awake() => root.SetActive(false);

    void LateUpdate()
    {
        bool show = (grinder.Active || grinder.Finishing) && grinder.Gripping && gloss.Ready;   // 100%가 회수 동작 동안 보이게
        if (root.activeSelf != show) root.SetActive(show);
        if (!show) return;
        if (_drawn != gloss || _map != gloss.Map || _mask != Icon) Build();
        int face = grinder.DownFace;
        if (face != _face)
        {
            _face = face;
            frontFrame.enabled = face == 0;
            backFrame.enabled = face == 1;
        }
        float progress = gloss.Progress;
        int percent = GrindMap.Percent(progress);
        if (trade && trade.ShowsQuench) quench.Hide();
        else quench.Count(forging.Durability);
        if (trade && trade.ShowsGrind) total.Hide();
        else if (percent == 100) total.Count(percent, "{0}%", percent);   // 완료되면 곧 회수되므로 바로 100%
        else total.Count(percent, "{0}%");
        if (progress != _painted && Time.time - _lastPaint >= paintInterval) Paint(progress);
    }

    void Build()
    {
        _drawn = gloss;
        quench.Hide();
        total.Hide();   // 다른 광석의 숫자에서 이어지지 않게
        _map = gloss.Map;
        _mask = Icon;
        int w = _mask ? _mask.width : 180, h = _mask ? _mask.height : 22;
        if (_textures == null || w != _width || h != _height)
        {
            Release();
            _width = w; _height = h;
            _textures = new Texture2D[2];
            for (int f = 0; f < 2; f++) _textures[f] = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "GrindProgress" + f, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            front.texture = _textures[0];
            back.texture = _textures[1];
            _pixels = new Color32[w * h];
            _alpha = new byte[w * h];
        }
        var view = new Rect(0f, 0f, 1f, 1f);
        if (_mask)
        {
            var src = _mask.GetPixels32();
            for (int i = 0; i < src.Length; i++) _alpha[i] = src[i].a;
            var box = front.rectTransform.rect;
            view = SilhouetteRect.Fit(SilhouetteRect.Of(src, w, h), w, h, box.height / box.width);
        }
        else for (int i = 0; i < _alpha.Length; i++) _alpha[i] = 255;
        front.uvRect = back.uvRect = view;   // 보이는 영역만 맞추고 텍스처·지도 대응은 그대로
        _columns = GrindIconMap.Columns(_alpha, w, h, _map.Bins);
        if (_binColors == null || _binColors.Length != _map.Level.Length) _binColors = new Color32[_map.Level.Length];
        Paint(gloss.Progress);
    }

    void Paint(float progress)
    {
        _painted = progress;
        _lastPaint = Time.time;
        var level = _map.Level;
        int bins = _map.Bins;
        float tang = ores.Current.Design ? ores.Current.Design.tang : 0f;
        for (int i = 0; i < level.Length; i++) _binColors[i] = GrindBand.InTang(i % bins, bins, tang) ? ground : Color.Lerp(unground, ground, level[i]);
        for (int f = 0; f < 2; f++)
        {
            for (int y = 0; y < _height; y++)
                for (int x = 0; x < _width; x++)
                {
                    int i = y * _width + x, b = _columns[x];
                    Color32 c = b < 0 ? default : _binColors[f * bins + b];
                    c.a = b < 0 ? (byte)0 : _alpha[i];
                    _pixels[i] = c;
                }
            _textures[f].SetPixels32(_pixels);
            _textures[f].Apply(false);
        }
    }

    void Release()
    {
        if (_textures == null) return;
        foreach (var t in _textures) Destroy(t);
        _textures = null;
    }

    void OnDestroy() => Release();
}
