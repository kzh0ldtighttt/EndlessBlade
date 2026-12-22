using UnityEngine;
using UnityEngine.UI;

/// <summary>HUD 상태 한 칸: 아이콘 옆에 숫자, 또는 맞음/아님 표식. 그림·배치는 프리팹이 정한다.</summary>
public class IconLabel : MonoBehaviour
{
    [SerializeField] Text label;
    [Tooltip("맞음/아님 표식(숫자만 쓰는 칸은 비움)")]
    [SerializeField] Image mark;
    [SerializeField] Sprite yes, no;

    public void Show(string text)
    {
        gameObject.SetActive(true);
        if (mark) mark.gameObject.SetActive(false);
        label.gameObject.SetActive(true);
        label.text = text;
    }

    public void Show(bool ok)
    {
        gameObject.SetActive(true);
        if (label) label.gameObject.SetActive(false);
        mark.gameObject.SetActive(true);
        mark.sprite = ok ? yes : no;
    }

    public void Hide() => gameObject.SetActive(false);
}
