using UnityEngine;

/// <summary>바닥을 칸으로 나눠, 막힌 자리를 피해 한 점에서 걸어서 닿는 곳을 구한다. 배치 미리보기 때 NavMesh를 다시 굽지 않고 작업 자리에 갈 수 있는지 본다.
/// 배열은 처음 한 번만 만들고 다시 쓴다.</summary>
public sealed class WalkGrid
{
    const byte Free = 0, Wall = 1, Reach = 2;
    readonly Rect _area;
    readonly float _cell;
    readonly int _w, _h;
    readonly byte[] _fixed, _cells;
    readonly int[] _queue;

    public WalkGrid(Rect area, float cell)
    {
        _area = area;
        _cell = cell;
        _w = Mathf.CeilToInt(area.width / cell);
        _h = Mathf.CeilToInt(area.height / cell);
        _fixed = new byte[_w * _h];
        _cells = new byte[_w * _h];
        _queue = new int[_w * _h];
    }

    /// <summary>움직이지 않는 장애물(벽·기둥·창구)을 새겨 둔다.</summary>
    public void BlockFixed(in Footprint f, float radius) => Block(_fixed, f, radius);

    /// <summary>움직이지 않는 장애물만 남긴 상태에서 다시 시작한다.</summary>
    public void Begin() => System.Array.Copy(_fixed, _cells, _cells.Length);

    public void Block(in Footprint f, float radius) => Block(_cells, f, radius);

    /// <summary>from에서 상하좌우로 이어진 빈칸을 모두 닿는 곳으로 표시한다. from이 막혔으면 slack 안의 가장 가까운 빈칸에서 시작.</summary>
    public void Flood(Vector2 from, float slack)
    {
        int start = Nearest(from, slack, Free);
        if (start < 0) return;
        int head = 0, tail = 0;
        _cells[start] = Reach;
        _queue[tail++] = start;
        while (head < tail)
        {
            int i = _queue[head++], x = i % _w;
            if (x > 0) Visit(i - 1, ref tail);
            if (x < _w - 1) Visit(i + 1, ref tail);
            if (i >= _w) Visit(i - _w, ref tail);
            if (i < _w * (_h - 1)) Visit(i + _w, ref tail);
        }
    }

    /// <summary>p에서 slack 안에 닿는 칸이 있음.</summary>
    public bool Reached(Vector2 p, float slack) => Nearest(p, slack, Reach) >= 0;

    void Visit(int i, ref int tail)
    {
        if (_cells[i] != Free) return;
        _cells[i] = Reach;
        _queue[tail++] = i;
    }

    void Block(byte[] cells, in Footprint f, float radius)
    {
        float r = f.Half.magnitude + radius;
        Range(f.Center, r, out int x0, out int x1, out int y0, out int y1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (f.Near(Middle(x, y), radius)) cells[y * _w + x] = Wall;
    }

    int Nearest(Vector2 p, float slack, byte state)
    {
        Range(p, slack, out int x0, out int x1, out int y0, out int y1);
        int best = -1;
        float distance = slack * slack;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = (Middle(x, y) - p).sqrMagnitude;
                if (_cells[y * _w + x] == state && d <= distance) { distance = d; best = y * _w + x; }
            }
        return best;
    }

    Vector2 Middle(int x, int y) => _area.min + new Vector2((x + 0.5f) * _cell, (y + 0.5f) * _cell);

    void Range(Vector2 c, float r, out int x0, out int x1, out int y0, out int y1)
    {
        var p = c - _area.min;
        x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - r) / _cell)); x1 = Mathf.Min(_w - 1, Mathf.FloorToInt((p.x + r) / _cell));
        y0 = Mathf.Max(0, Mathf.FloorToInt((p.y - r) / _cell)); y1 = Mathf.Min(_h - 1, Mathf.FloorToInt((p.y + r) / _cell));
    }
}
