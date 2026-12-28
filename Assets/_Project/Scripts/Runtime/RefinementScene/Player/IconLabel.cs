using UnityEngine;
using UnityEngine.UI;

/// <summary>HUD 상태 한 칸: 아이콘 옆에 글자·숫자, 또는 맞음/아님 표식. 그림·배치는 프리팹이 정한다. 숫자(Count)는 보이는 동안 바뀌면 짧게 굴러가고, 숨겼다 켜면 바로 새 값이다.</summary>
public class IconLabel : MonoBehaviour
{
    [SerializeField] Text label;
    [Tooltip("맞음/아님 표식(숫자만 쓰는 칸은 비움)")]
    [SerializeField] Image mark;
    [SerializeField] Sprite yes, no;
    [Tooltip("숫자가 새 값까지 굴러가는 시간(초)")]
    [SerializeField, Min(0f)] float countSeconds = 0.4f;

    CountUp _count;
    string _format;
    bool _counting;
    int _drawn;

    public void Show(string text)
    {
        _counting = false;
        ShowLabel();
        label.text = text;
    }

    /// <summary>숫자를 format({0})으로 보인다. 이미 숫자가 보이는 중이면 지금 표시값에서 이어서, 아니면 from에서(없으면 바로 value).</summary>
    public void Count(int value, string format = "{0}", int? from = null)
    {
        if (_counting && value == _count.Target && format == _format && (!from.HasValue || (_count.Done && from == value))) return;   // 매 프레임 같은 값
        bool restart = from.HasValue || !_counting;
        ShowLabel();   // 켜질 때 OnDisable이 지운 상태에서 시작
        if (restart) _count.Snap(from ?? value);
        _count.To(value);
        _counting = true;
        _format = format;
        Draw();
    }

    public void Show(bool ok)
    {
        _counting = false;
        gameObject.SetActive(true);
        if (label) label.gameObject.SetActive(false);
        mark.gameObject.SetActive(true);
        mark.sprite = ok ? yes : no;
    }

    public void Hide() => gameObject.SetActive(false);

    void OnDisable() => _counting = false;   // 숨은 동안의 옛 값에서 이어지지 않게

    void Update()
    {
        if (!_counting || _count.Done) return;
        _count.Tick(Time.deltaTime, countSeconds);
        if (_count.Shown != _drawn) Draw();
    }

    void ShowLabel()
    {
        gameObject.SetActive(true);
        if (mark) mark.gameObject.SetActive(false);
        label.gameObject.SetActive(true);
    }

    void Draw()
    {
        _drawn = _count.Shown;
        label.text = string.Format(_format, _drawn);
    }
}
