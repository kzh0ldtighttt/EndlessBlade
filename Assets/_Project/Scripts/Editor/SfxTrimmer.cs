using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 효과음 정리: 맨 앞 무음을 자르고, 첫 소리(타격) 하나만 남긴다. 길이는 0.3~1초.
/// 첫 소리가 끝나기 전이라도 다음 소리(두 번째 타격)가 시작되면 그 직전에서 자르고, 짧으면 무음으로 0.3초까지 채운다.
/// 원본은 프로젝트 루트 SourceArt/Audio에 보관하고 항상 원본에서 다시 만든다.
/// </summary>
public static class SfxTrimmer
{
    const string Folder = "Assets/_Project/Audio/Sfx";
    const string Backup = "SourceArt/Audio";
    const float MinLen = 0.3f, MaxLen = 1.0f, FadeOut = 0.04f, Win = 0.005f;

    [MenuItem("EndlessBlade/Trim Sfx")]
    public static void Run()
    {
        Directory.CreateDirectory(Backup);
        var log = new StringBuilder();
        foreach (var path in Directory.GetFiles(Folder, "*.wav"))
        {
            var name = Path.GetFileName(path);
            var raw = Path.Combine(Backup, name);
            if (!File.Exists(raw)) File.Copy(path, raw);
            if (!Read(raw, out var s, out int rate)) { log.AppendLine(name + ": 지원하지 않는 형식"); continue; }
            float[] o; string why;
            try { o = Trim(s, rate, out why); }
            catch (System.Exception e) { log.AppendLine(name + ": 실패, 건너뜀 (" + e.Message + ")"); continue; }
            if (o == null) { log.AppendLine(name + ": 무음, 건너뜀"); continue; }
            Write(path, o, rate);
            log.AppendLine(name + ": " + (s.Length / (float)rate).ToString("0.00") + "s -> " + (o.Length / (float)rate).ToString("0.00") + "s (" + why + ")");
        }
        AssetDatabase.Refresh();
        Debug.Log("SFX TRIM\n" + log);
    }

    static float[] Trim(float[] s, int rate, out string why)
    {
        int w = Mathf.Max(1, (int)(Win * rate)), n = s.Length / w;
        var env = new float[n]; float peak = 1e-6f;
        for (int i = 0; i < n; i++) { double a = 0; for (int j = 0; j < w; j++) { float v = s[i * w + j]; a += v * v; } env[i] = Mathf.Sqrt((float)(a / w)); peak = Mathf.Max(peak, env[i]); }
        float thr = 0.08f * peak;
        int on = 0; while (on < n && env[on] < thr) on++;
        why = "무음";
        if (on >= n) return null;   // 소리가 없으면 자를 기준이 없다
        int start = Mathf.Max(0, on - 1);
        // 첫 타격의 정점(시작 후 120ms 안)
        int pk = on, lim = Mathf.Min(n, on + (int)(0.12f / Win));
        for (int i = on; i < lim; i++) if (env[i] > env[pk]) pk = i;
        float pkv = env[pk];
        int end = n; why = "끝까지";
        float runMin = pkv;
        for (int i = pk + 1; i < n; i++)
        {
            runMin = Mathf.Min(runMin, env[i]);
            if (env[i] > 0.35f * pkv && env[i] > 3f * runMin + 1e-6f) { end = i - 3; why = "두 번째 소리 직전에서 자름"; break; }   // 다음 파형
            if (env[i] < 0.02f * peak && i > pk + (int)(0.04f / Win)) { end = i; why = "잔향이 끝나 자연 종료"; break; }
        }
        int maxEnd = start + (int)(MaxLen / Win);
        if (end > maxEnd) { end = maxEnd; why = "1초 제한"; }
        int a0 = start * w, a1 = Mathf.Min(s.Length, Mathf.Max(a0 + w, end * w));
        int len = a1 - a0, outLen = Mathf.Clamp(len, (int)(MinLen * rate), (int)(MaxLen * rate));
        var o = new float[outLen];
        int copy = Mathf.Min(len, outLen);
        System.Array.Copy(s, a0, o, 0, copy);
        int fade = Mathf.Min(copy, (int)(FadeOut * rate));
        for (int i = 0; i < fade; i++) o[copy - 1 - i] *= (float)i / fade;     // 끝을 부드럽게
        if (len < outLen) why += " + 무음으로 0.3초까지 채움";
        return o;
    }

    static bool Read(string path, out float[] s, out int rate)
    {
        s = null; rate = 0;
        var b = File.ReadAllBytes(path);
        int p = 12, ch = 1, bits = 16, dataAt = -1, dataLen = 0;
        while (p + 8 <= b.Length)
        {
            string id = Encoding.ASCII.GetString(b, p, 4); int size = System.BitConverter.ToInt32(b, p + 4);
            if (id == "fmt ") { ch = System.BitConverter.ToInt16(b, p + 10); rate = System.BitConverter.ToInt32(b, p + 12); bits = System.BitConverter.ToInt16(b, p + 22); }
            else if (id == "data") { dataAt = p + 8; dataLen = Mathf.Min(size, b.Length - dataAt); break; }
            p += 8 + size + (size & 1);
        }
        if (dataAt < 0 || bits != 16 || ch != 1) return false;
        s = new float[dataLen / 2];
        for (int i = 0; i < s.Length; i++) s[i] = System.BitConverter.ToInt16(b, dataAt + i * 2) / 32768f;
        return true;
    }

    static void Write(string path, float[] s, int rate)
    {
        using var f = new FileStream(path, FileMode.Create); using var w = new BinaryWriter(f);
        int bytes = s.Length * 2;
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
        foreach (var v in s) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
    }
}
