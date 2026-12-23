using System;

/// <summary>칼날 연마 지도(순수 로직): 두 면 × 길이 칸마다 연마량(0~1)과 면적을 둔다.
/// 숫돌 폭 띠가 닿은 칸 중 아직 덜 갈린 칸에만 쌓고, 다 갈린 칸에 계속 대도 다른 칸은 오르지 않는다.
/// 전체 연마율 = 면적 가중 평균. 한 번에 쌓는 양(amount)은 전체 연마율 증가분이라 띠 폭·칸 수와 무관하다.</summary>
public sealed class GrindMap
{
    readonly float[] _area;
    readonly float _total;
    float _done;

    /// <summary>칸별 연마량(0~1). 인덱스 = 면 × Bins + 칸.</summary>
    public float[] Level { get; }
    public int Bins { get; }
    /// <summary>전체 연마율(0~1).</summary>
    public float Progress => IsComplete ? 1f : _total > 0f ? _done / _total : 0f;
    /// <summary>다 갈림. 칸마다 더한 값의 오차로 1에 조금 못 미쳐도 완료로 본다(더 갈 곳이 없어 끝나지 않는 일이 없게).</summary>
    public bool IsComplete => _total > 0f && _done >= _total * 0.9995f;
    /// <summary>화면·납품 판정에 쓰는 정수 %. 완료 전에는 99를 넘지 않는다.</summary>
    public static int Percent(float progress) => progress >= 1f ? 100 : Math.Min(99, (int)(progress * 100f + 0.001f));

    /// <param name="area">면 0 칸들, 면 1 칸들 순서의 면적(길이 2 × bins)</param>
    public GrindMap(float[] area)
    {
        if (area == null || area.Length < 2 || area.Length % 2 != 0) throw new ArgumentException("면적은 두 면 × 칸 수", nameof(area));
        _area = (float[])area.Clone();
        Bins = area.Length / 2;
        Level = new float[area.Length];
        foreach (var a in _area) _total += Math.Max(0f, a);
    }

    public int Index(int face, int bin) => face * Bins + bin;

    /// <summary>모든 칸(앞·뒷면)을 같은 연마량(0~1)으로 둔다(테스트 단축키).</summary>
    public void Fill(float level)
    {
        level = Math.Max(0f, Math.Min(1f, level));
        for (int i = 0; i < Level.Length; i++) Level[i] = level;
        _done = level * _total;
    }

    /// <summary>face 면의 [from, to](칼날 길이 비율 0~1) 띠에 닿아 전체 연마율을 amount만큼 올린다(덜 갈린 칸에만, 겹친 비율만큼 고르게).
    /// 닿은 칸이 다 갈렸으면 남는 양은 버린다. 실제로 오른 전체 연마율을 돌려준다.</summary>
    public float Apply(int face, float from, float to, float amount)
    {
        if (amount <= 0f || to <= from || _total <= 0f) return 0f;
        int b0 = Math.Max(0, (int)Math.Floor(from * Bins)), b1 = Math.Min(Bins - 1, (int)Math.Floor(to * Bins));
        float budget = amount * _total, added = 0f;
        for (int pass = 0; pass < 4 && budget > 1e-9f; pass++)   // 넘친 칸의 몫을 남은 칸에 다시 나눔
        {
            float open = 0f;
            for (int b = b0; b <= b1; b++) if (Level[Index(face, b)] < 1f) open += _area[Index(face, b)] * Overlap(b, from, to);
            if (open <= 0f) break;
            float k = budget / open, used = 0f;
            for (int b = b0; b <= b1; b++)
            {
                int i = Index(face, b);
                if (Level[i] >= 1f) continue;
                float rise = Math.Min(1f - Level[i], k * Overlap(b, from, to));
                Level[i] += rise;
                used += rise * _area[i];
            }
            budget -= used;
            added += used;
        }
        _done += added;
        return added / _total;
    }

    float Overlap(int bin, float from, float to)
    {
        float lo = (float)bin / Bins, hi = (float)(bin + 1) / Bins;
        return Math.Max(0f, Math.Min(hi, to) - Math.Max(lo, from)) * Bins;
    }
}
