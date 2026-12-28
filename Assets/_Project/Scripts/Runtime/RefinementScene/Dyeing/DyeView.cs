using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>염색 화면: 줄(가드·손잡이)마다 색 칩을 보이고, 누르면 고른 칩을 표시하며 Picked(줄, 칸)를 부른다. 첫 칸은 원래 색. 배치·그림은 프리팹이 정한다.</summary>
public class DyeView : MonoBehaviour
{
    [Serializable]
    public class Chip
    {
        public Button button;
        public Image fill;
        [Tooltip("고른 칩 표시")]
        public GameObject frame;
    }

    [Serializable]
    public class Row { public GameObject root; public Chip[] chips; }

    [SerializeField] GameObject root;
    [SerializeField] Row[] rows;

    public event Action<int, int> Picked;

    void Awake()
    {
        root.SetActive(false);
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].chips.Length; c++)
            {
                int row = r, chip = c;
                rows[r].chips[c].button.onClick.AddListener(() => { Mark(row, chip); Picked?.Invoke(row, chip); });
            }
    }

    public void Open() => root.SetActive(true);
    public void Close() => root.SetActive(false);
    public void HideRow(int row) => rows[row].root.SetActive(false);

    public void ShowRow(int row, Color original, Color[] presets, int picked)
    {
        rows[row].root.SetActive(true);
        var chips = rows[row].chips;
        for (int i = 0; i < chips.Length; i++)
        {
            bool used = i <= presets.Length;
            chips[i].button.gameObject.SetActive(used);
            if (used) chips[i].fill.color = i == 0 ? original : presets[i - 1];
        }
        Mark(row, picked);
    }

    void Mark(int row, int picked)
    {
        var chips = rows[row].chips;
        for (int i = 0; i < chips.Length; i++) chips[i].frame.SetActive(i == picked);
    }
}
