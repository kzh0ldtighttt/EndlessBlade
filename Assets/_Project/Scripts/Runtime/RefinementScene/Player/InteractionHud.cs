using UnityEngine;
using UnityEngine.UI;

/// <summary>조준점과 상호작용 안내. 배치·글꼴은 프리팹이 정하고, 바뀐 때만 글자를 갱신한다.
/// 글자는 누를 수 있는 키와 동작만이고, 상태(진행 수치·비용·도안)는 아이콘으로 표시한다. 합의된 문구(작업대 사용, 도안 바꾸기, 광석·칼날·도구 집기, 진열대·보관대에 놓기, 조수 상호 작용, 작업 마치기, 감상 종료, 숫돌 폭 편집, 배치)만 띄우고 나머지 상황은 비워 둔다.</summary>
public class InteractionHud : MonoBehaviour
{
    [SerializeField] GameObject crosshair;
    [SerializeField] Text prompt;
    [SerializeField] string useFormat = "[E] {0} 사용";
    [SerializeField] string pickText = "[E] 집기";
    [SerializeField] string pickToolsText = "[E] 집게 집기";
    [SerializeField] string putDownText = "[E] 진열대에 놓기";
    [Tooltip("보관대에 작업 중인 칼날을 놓을 때")]
    [SerializeField] string storeText = "[E] 보관대에 놓기";
    [Tooltip("보관대(여기에 놓을 땐 storeText)")]
    [SerializeField] WorkStation storage;
    [Tooltip("도안서(지금 광석의 도안 넘기기, 첫 타격 전에만)")]
    [SerializeField] WorkStation lectern;
    [SerializeField] string designText = "[E] 도안 바꾸기";
    [Tooltip("2D 조수에게(볼 꼬집기)")]
    [SerializeField] string interactText = "[E] 상호 작용";
    [Tooltip("우측 하단 종료 안내(작업 모드·감상)")]
    [SerializeField] Text cornerPrompt;
    [SerializeField] string leaveText = "[E] 작업 마치기";
    [SerializeField] string endInspectText = "[휠 클릭] 감상 종료";
    [Tooltip("감상 중 좌측 상단 진행 수치(담금질 횟수/최대, 연마율 %)")]
    [SerializeField] IconLabel quenchStat, grindStat;
    [Tooltip("감상 중 종료 안내 위 줄")]
    [SerializeField] string lampText = "[W/S] 조명 조절";
    [Tooltip("자유 이동 중 숫돌을 조준해 폭 편집에 들어갈 수 있을 때 조준 안내 아래 줄")]
    [SerializeField] string widthAimText = "[R] 숫돌 폭 편집";
    [Tooltip("자유 이동 중 옮길 수 있는 설비를 조준했을 때 조준 안내 아래 줄")]
    [SerializeField] string placeAimText = "[Q] 배치";
    [Tooltip("배치 중(우측 하단)")]
    [SerializeField] string placingText = "[휠] 회전 / [E] 확정 / [Q] 취소";
    [Tooltip("숫돌 폭 편집 중(진입이 끝난 뒤, 우측 하단)")]
    [SerializeField] string widthEditText = "[휠 위] 폭 늘리기 / [휠 아래] 폭 줄이기\n[E] 확정";
    [Tooltip("숫돌 폭 편집 중 넓힐 때 편집 안내 위(확장 비용)")]
    [SerializeField] IconLabel widthCost;
    [Tooltip("양피지 조준 중 왼쪽 위 도안 아이콘")]
    [SerializeField] RawImage design;
    [Tooltip("도안 아이콘에서 칼날 그림의 길이(기준 해상도 단위). 여백이 다른 그림도 이 길이로 맞추고 높이는 비율대로")]
    [SerializeField, Min(1f)] float designLength = 180f;

    AimAction _action;
    WorkStation _station;
    bool _widthAim, _placeAim;
    GameObject _state;   // 조준 안내와 함께 켜 둔 상태 칸(창구 확인표·가격)

    void Awake()
    {
        quenchStat.Hide();
        grindStat.Hide();
        widthCost.Hide();
        design.gameObject.SetActive(false);
    }

    /// <summary>자유 이동: 조준점과 E가 할 일 하나. widthEdit = 숫돌을 조준해 R로 폭 편집에 들어갈 수 있음, place = 조준한 설비를 Q로 옮길 수 있음(아래 줄).</summary>
    public void ShowAim(AimAction action, WorkStation station, bool widthEdit = false, bool place = false)
    {
        crosshair.SetActive(true);
        Corner("");
        ShowState(null);
        if (action == _action && station == _station && widthEdit == _widthAim && place == _placeAim) return;
        _action = action;
        _station = station;
        _widthAim = widthEdit;
        _placeAim = place;
        string text = action == AimAction.Use ? (lectern && station == lectern ? designText : string.Format(useFormat, station.DisplayName))
                    : action == AimAction.PickTongs ? pickToolsText
                    : action == AimAction.PutDown ? (storage && station == storage ? storeText : putDownText)
                    : action == AimAction.Interact ? interactText
                    : action == AimAction.None ? "" : pickText;
        if (widthEdit) text = Below(text, widthAimText);
        prompt.text = place ? Below(text, placeAimText) : text;
    }

    static string Below(string text, string line) => text.Length == 0 ? line : text + "\n" + line;

    /// <summary>설비 배치 중: 조준점은 켜 두고 회전·확정·취소 안내만.</summary>
    public void ShowPlacing()
    {
        ClearAim(true);
        Corner(placingText);
    }

    /// <summary>자유 이동: 조준점과 이미 만든 안내 한 줄(수주·납품 창구). 빈 문자열이면 안내 없음. state = 함께 켜 둘 상태 칸.</summary>
    public void ShowPrompt(string text, GameObject state = null)
    {
        crosshair.SetActive(true);
        Corner("");
        ShowState(state);
        _action = (AimAction)(-1);   // 다음 ShowAim이 안내를 다시 쓰게
        _station = null;
        _widthAim = _placeAim = false;
        prompt.text = text;
    }

    void ShowState(GameObject state)
    {
        if (_state && _state != state) _state.SetActive(false);
        _state = state;
        if (state) state.SetActive(true);
    }

    /// <summary>숫돌 폭 편집 중: 조준 안내를 끄고 휠·E 안내와 확장 비용(0이면 숨김)만.</summary>
    public void ShowWidthEdit(int cost = 0)
    {
        ClearAim();
        Corner(widthEditText);
        if (cost == _widthCost) return;
        _widthCost = cost;
        if (cost > 0) widthCost.Show(cost.ToString()); else widthCost.Hide();
    }

    int _widthCost;

    /// <summary>양피지 조준 중 도안 아이콘(null = 숨김).</summary>
    public void ShowDesign(Texture icon)
    {
        if (design.texture == icon) return;
        design.texture = icon;
        design.gameObject.SetActive(icon);
        if (icon is Texture2D t) FitDesign(t);
    }

    /// <summary>여백을 뺀 칼날 그림만 designLength 길이로 보인다(왼쪽 위 고정, 원본 비율).</summary>
    void FitDesign(Texture2D icon)
    {
        var area = SilhouetteRect.Of(icon.GetPixels32(), icon.width, icon.height);
        design.uvRect = area;
        design.rectTransform.sizeDelta = new Vector2(designLength, designLength * (area.height * icon.height) / (area.width * icon.width));
    }

    /// <summary>조준점을 화면 점(픽셀, 화면 안으로 자름)에 둔다. null = 화면 중앙.</summary>
    public void MoveCrosshair(Vector2? screen)
    {
        var at = screen ?? new Vector2(Screen.width, Screen.height) * 0.5f;
        crosshair.transform.position = new Vector3(Mathf.Clamp(at.x, 0f, Screen.width), Mathf.Clamp(at.y, 0f, Screen.height), 0f);   // Overlay 캔버스라 월드 좌표 = 화면 픽셀(CanvasScaler 무관)
    }

    /// <summary>작업 모드: 조준 안내를 끄고 종료 안내만. aiming = 조준점은 켜 둠(연마대만 끔).</summary>
    public void ShowWork(bool canLeave, bool aiming = false)
    {
        ClearAim(aiming);
        Corner(canLeave ? leaveText : "");
    }

    /// <summary>감상: 조명 조절·종료 안내(끝내는 중이면 숨김).</summary>
    public void ShowInspect(bool canEnd)
    {
        ClearAim();
        Corner(canEnd ? _inspectText ??= lampText + "\n" + endInspectText : "");
    }

    string _inspectText;
    int _statsKey = -1;

    /// <summary>감상 중 진행 수치(바뀐 때만 글자 갱신).</summary>
    public void ShowStats(int quenches, int maxQuenches, int grindPercent)
    {
        int key = (quenches * 16 + maxQuenches) * 1000 + grindPercent;
        if (key == _statsKey) return;
        _statsKey = key;
        quenchStat.Show(quenches + "/" + maxQuenches);
        grindStat.Show(grindPercent + "%");
    }

    void HideStats()
    {
        if (_statsKey < 0) return;
        _statsKey = -1;
        quenchStat.Hide();
        grindStat.Hide();
    }

    public void Clear()
    {
        ClearAim();
        Corner("");
    }

    void Corner(string text)
    {
        cornerPrompt.text = text;
        if (_widthCost > 0 && text != widthEditText) { _widthCost = 0; widthCost.Hide(); }
        if (text.Length == 0 || text != _inspectText) HideStats();   // 감상 안내가 아니면 수치도 숨김
    }   // 같은 글자면 Text가 다시 그리지 않음

    void ClearAim(bool aiming = false)
    {
        crosshair.SetActive(aiming);
        _action = AimAction.None;
        _station = null;
        _widthAim = _placeAim = false;
        prompt.text = "";
        ShowState(null);
        ShowDesign(null);
    }
}
