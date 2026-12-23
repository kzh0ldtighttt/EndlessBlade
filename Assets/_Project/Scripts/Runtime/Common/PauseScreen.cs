using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>일시 정지 화면. 반투명 검정 오버레이(Dim Image의 색·알파로 조절)로 화면을 살짝 어둡게 하고 그 위에 메뉴(PauseMenu)를 띄운다.
/// 재개 직후에는 보이지 않은 채로 UI 클릭만 막다가, GamePause가 누름이 끝났다고 알리면 완전히 꺼진다.</summary>
[RequireComponent(typeof(CanvasGroup))]
public class PauseScreen : MonoBehaviour
{
    [SerializeField] PauseMenu menu;

    CanvasGroup _group;

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        Hide();
    }

    public void Show()
    {
        menu.Open();
        Set(true, true);
    }

    /// <summary>재개: 화면은 감추고 클릭 차단만 남긴다.</summary>
    public void Clear() => Set(false, true);

    public void Hide() => Set(false, false);

    void Set(bool visible, bool blockClicks)
    {
        _group.alpha = visible ? 1f : 0f;
        _group.blocksRaycasts = blockClicks;
        _group.interactable = visible;   // 재개한 뒤 키 입력이 고른 슬라이더를 움직이지 않게
        if (!visible && EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }
}
