using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>일시 정지 화면의 메뉴(계속하기·환경설정·타이틀로)와 환경설정 창 전환, 버튼 클릭음. 재개는 GamePause가 맡고, 버튼 활성 여부는 프리팹이 정한다.
/// 클릭음은 일시 정지 중에도 들리고, 화면을 숨겨도 이 오브젝트는 켜져 있어 끝까지 난다.</summary>
public class PauseMenu : MonoBehaviour
{
    [SerializeField] GameObject menu;
    [SerializeField] GameObject settings;
    [SerializeField] Button settingsButton;
    [Tooltip("환경설정 창의 뒤로 가기(메뉴로 돌아감)")]
    [SerializeField] Button backButton;
    [SerializeField] AudioSource source;
    [SerializeField] AudioClip click;
    [SerializeField, Range(0f, 1f)] float clickVolume = 0.8f;

    void Awake()
    {
        source.ignoreListenerPause = true;
        settingsButton.onClick.AddListener(() => Show(true));
        backButton.onClick.AddListener(() => Show(false));
        foreach (var b in GetComponentsInChildren<Button>(true)) b.onClick.AddListener(Click);
        foreach (var t in GetComponentsInChildren<Toggle>(true)) t.onValueChanged.AddListener(on => { if (on) Click(); });   // 꺼지는 쪽은 소리 없음
    }

    /// <summary>일시 정지할 때마다 메뉴부터. UI를 누를 수 없는 씬(EventSystem 없음, 지금 타이틀)에는 띄우지 않는다.</summary>
    public void Open()
    {
        Show(false);
        if (!EventSystem.current) menu.SetActive(false);
    }

    void Show(bool inSettings)
    {
        menu.SetActive(!inSettings);
        settings.SetActive(inSettings);
    }

    void Click() => source.PlayOneShot(click, clickVolume * GameSettings.Sfx);
}
