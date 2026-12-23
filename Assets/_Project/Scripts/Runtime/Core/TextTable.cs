using System;
using System.Collections.Generic;

/// <summary>번역 표(씬과 무관한 순수 로직). 탭으로 나눈 글: 첫 줄 = key와 언어 코드, 다음 줄부터 문구 하나씩. 줄바꿈은 \n으로 적는다.</summary>
public sealed class TextTable
{
    readonly Dictionary<string, string[]> _rows = new Dictionary<string, string[]>();

    public string[] Codes { get; }
    public IEnumerable<string> Keys => _rows.Keys;

    public TextTable(string tsv)
    {
        var lines = tsv.Replace("\r", "").Split('\n');
        Codes = lines[0].Split('\t')[1..];
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var cells = lines[i].Split('\t');
            if (cells.Length != Codes.Length + 1) throw new FormatException($"번역 표 {i + 1}번째 줄: 칸 {cells.Length}개({Codes.Length + 1}개여야 함)");
            for (int c = 1; c < cells.Length; c++) cells[c] = cells[c].Replace("\\n", "\n");
            _rows.Add(cells[0], cells[1..]);
        }
    }

    /// <summary>language = Codes 순서. 없는 key면 false.</summary>
    public bool TryGet(string key, int language, out string text)
    {
        bool found = _rows.TryGetValue(key, out var row);
        text = found ? row[language] : key;
        return found;
    }
}
