using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>재사용 검증 도구: 플레이 중 Main Camera(후처리 포함)로 한 곳을 여러 프레임 그려 깜빡임의 종류를 가른다.
/// Run(대상 상자, 볼 광원, 프레임 수, 프레임당 도는 각도, 프레임당 옆으로 옮기는 거리) → 잠시 뒤 Report("차이 그림.png" 또는 null).
/// 광원 기여 = 광원을 켠 그림과 끈 그림의 대상 영역 밝기 차(0~255). 0으로 떨어지는 프레임이 있으면 광원이 선택에서 빠진 것이고, 고른데 화면만 변하면 표면·다른 광원 쪽이다.
/// 화소 변화 = 정지 상태에서 바로 앞 프레임과 8/255 넘게 달라진 화소 비율(시점을 움직이면 움직임까지 세므로 정지일 때만 볼 것).</summary>
public static class FlickerProbe
{
    const int W = 640, H = 360;
    static Bounds _box;
    static Light _light;
    static int _left;
    static float _yaw, _side;
    static Color32[] _before;
    static int[] _changes;
    static readonly List<float> Mean = new List<float>(), Part = new List<float>(), Moved = new List<float>(), Power = new List<float>();
    static Texture2D _tex;

    public static bool Running => _left > 0;

    public static void Run(Bounds box, Light light, int frames, float yawPerFrame = 0f, float sidePerFrame = 0f)
    {
        _box = box; _light = light; _left = frames; _yaw = yawPerFrame; _side = sidePerFrame;
        _before = null;
        _changes = new int[W * H];
        Mean.Clear(); Part.Clear(); Moved.Clear(); Power.Clear();
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || _left <= 0) { _left = 0; EditorApplication.update -= Tick; return; }
        _left--;
        var cam = Camera.main;
        var on = Render(cam);
        var rect = Area(cam);
        Mean.Add(Average(on, rect));
        if (_light)
        {
            Power.Add(_light.isActiveAndEnabled ? _light.intensity : 0f);
            _light.enabled = false;
            Part.Add(Mean[Mean.Count - 1] - Average(Render(cam), rect));
            _light.enabled = true;
        }
        if (_before != null)
        {
            int n = 0, total = 0;
            for (int y = rect.yMin; y < rect.yMax; y++)
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    int i = y * W + x; total++;
                    if (Mathf.Abs(on[i].r - _before[i].r) <= 8 && Mathf.Abs(on[i].g - _before[i].g) <= 8 && Mathf.Abs(on[i].b - _before[i].b) <= 8) continue;
                    n++; _changes[i]++;
                }
            Moved.Add(total > 0 ? (float)n / total : 0f);
        }
        _before = on;
        var rig = Object.FindAnyObjectByType<PlayerRig>();
        if (_yaw != 0f) rig.Turn(new Vector2(_yaw, 0f));
        if (_side != 0f) rig.transform.position += rig.transform.right * _side;
    }

    static Color32[] Render(Camera cam)
    {
        var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        var target = cam.targetTexture;
        var active = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        if (!_tex) _tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        cam.targetTexture = target;
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(rt);
        return _tex.GetPixels32();
    }

    /// <summary>대상 상자가 화면에서 차지하는 사각형(화면 안으로 자름).</summary>
    static RectInt Area(Camera cam)
    {
        Vector2 lo = Vector2.one * float.MaxValue, hi = Vector2.one * float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var c = _box.center + Vector3.Scale(_box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
            var v = cam.WorldToViewportPoint(c);
            if (v.z <= 0f) continue;
            lo = Vector2.Min(lo, v); hi = Vector2.Max(hi, v);
        }
        int x0 = Mathf.Clamp((int)(lo.x * W), 0, W), y0 = Mathf.Clamp((int)(lo.y * H), 0, H);
        return new RectInt(x0, y0, Mathf.Clamp((int)(hi.x * W), 0, W) - x0, Mathf.Clamp((int)(hi.y * H), 0, H) - y0);
    }

    static float Average(Color32[] p, RectInt r)
    {
        double sum = 0; int n = 0;
        for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++) { var c = p[y * W + x]; sum += c.r * 0.3 + c.g * 0.59 + c.b * 0.11; n++; }
        return n > 0 ? (float)(sum / n) : 0f;
    }

    public static string Report(string png)
    {
        var sb = new StringBuilder();
        sb.Append("frames ").Append(Mean.Count);
        Line(sb, " area", Mean); Line(sb, " light part", Part); Line(sb, " light power", Power); Line(sb, " pixels changed", Moved);
        if (png != null && _changes != null)
        {
            var t = new Texture2D(W, H, TextureFormat.RGB24, false);
            var p = new Color32[W * H];
            for (int i = 0; i < p.Length; i++)
            {
                byte v = (byte)Mathf.Min(255, _changes[i] * 255 / Mathf.Max(1, Moved.Count));
                p[i] = _changes[i] == 0 && _before != null ? new Color32((byte)(_before[i].r / 3), (byte)(_before[i].g / 3), (byte)(_before[i].b / 3), 255) : new Color32(255, v, 0, 255);
            }
            t.SetPixels32(p); t.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(png));
            File.WriteAllBytes(png, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }
        return sb.ToString();
    }

    static void Line(StringBuilder sb, string name, List<float> v)
    {
        if (v.Count == 0) return;
        float lo = float.MaxValue, hi = float.MinValue, sum = 0f, jump = 0f;
        for (int i = 0; i < v.Count; i++) { lo = Mathf.Min(lo, v[i]); hi = Mathf.Max(hi, v[i]); sum += v[i]; if (i > 0) jump = Mathf.Max(jump, Mathf.Abs(v[i] - v[i - 1])); }
        sb.Append(" |").Append(name).Append(" min ").Append(lo.ToString("F3")).Append(" max ").Append(hi.ToString("F3")).Append(" avg ").Append((sum / v.Count).ToString("F3")).Append(" jump ").Append(jump.ToString("F3"));
    }
}
