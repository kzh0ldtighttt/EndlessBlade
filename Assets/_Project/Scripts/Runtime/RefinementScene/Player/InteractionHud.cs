using UnityEngine;
using UnityEngine.UI;

/// <summary>조준점과 상호작용 안내. 배치는 프리팹이, 문구는 번역 표(Loc)가 정하고, 바뀐 때만 글자를 갱신한다. 언어가 바뀌면 떠 있는 안내를 바로 다시 쓴다.
/// 글자는 누를 수 있는 키와 동작만이고, 상태(진행 수치·비용·도안)는 아이콘으로 표시한다. 합의된 문구(작업대 사용, 도안 바꾸기, 광석·칼날·도구 집기, 진열대·보관대에 놓기, 조수 상호 작용, 장작 넣기, 작업 마치기, 감상 종료, 숫돌 폭 편집, 배치)만 띄우고 나머지 상황은 비워 둔다.</summary>
public class InteractionHud : MonoBehaviour
{
    [SerializeField] GameObject crosshair;
    [SerializeField] Text prompt;
    [Tooltip("보관대(작업 중인 칼날을 놓는 곳이라 안내가 다름)")]
    [SerializeField] WorkStation storage;
    [Tooltip("도안서(지금 광석의 도안 넘기기, 첫 타격 전에만)")]
    [SerializeField] WorkStation lectern;
    [Tooltip("우측 하단 종료 안내(작업 모드·감상)")]
    [SerializeField] Text cornerPrompt;
    [Tooltip("감상 중 좌측 상단 진행 수치(담금질 횟수/최대, 연마율 %)")]
    [SerializeField] IconLabel quenchStat, grindStat;
    [Tooltip("숫돌 폭 편집 중 넓힐 때 편집 안내 위(확장 비용)")]
    [SerializeField] IconLabel widthCost;
    [Tooltip("양피지 조준 중 왼쪽 위 도안 아이콘")]
    [SerializeField] RawImage design;
    [Tooltip("도안 아이콘에서 칼날 그림의 길이(기준 해상도 단위). 여백이 다른 그림도 이 길이로 맞추고 높이는 비율대로")]
    [SerializeField, Min(1f)] float designLength = 180f;

    AimAction _action;
    WorkStation _station;
    bool _widthAim, _placeAim;
    string _promptKey, _promptArg;   // 조준 안내 대신 띄운 문구(번역 표 key). null = 조준 안내
    string _cornerKey = "";
    GameObject _state;   // 조준 안내와 함께 켜 둔 상태 칸(창구 확인표)

    void Awake()
    {
        quenchStat.Hide();
        grindStat.Hide();
        widthCost.Hide();
        design.gameObject.SetActive(false);
    }

    void OnEnable() => GameSettings.LanguageChanged += Rewrite;
    void OnDisable() => GameSettings.LanguageChanged -= Rewrite;

    void Rewrite()
    {
        prompt.text = PromptText();
        cornerPrompt.text = CornerText();
    }

    /// <summary>자유 이동: 조준점과 E가 할 일 하나. widthEdit = 숫돌을 조준해 R로 폭 편집에 들어갈 수 있음, place = 조준한 설비를 Q로 옮길 수 있음(아래 줄).</summary>
    public void ShowAim(AimAction action, WorkStation station, bool widthEdit = false, bool place = false)
    {
        crosshair.SetActive(true);
        Corner("");
        ShowState(null);
        if (_promptKey == null && action == _action && station == _station && widthEdit == _widthAim && place == _placeAim) return;
        _action = action;
        _station = station;
        _widthAim = widthEdit;
        _placeAim = place;
        _promptKey = _promptArg = null;
        prompt.text = PromptText();
    }

    string PromptText()
    {
        if (_promptKey != null) return Loc.Get(_promptKey, PlayKeys.Use, Loc.Get(_promptArg));
        string text = _action == AimAction.None || _action == AimAction.ReturnLog ? "" : Loc.Get(AimKey(), PlayKeys.Use, _station ? Loc.Get(_station.NameKey) : "");
        if (_widthAim) text = Below(text, Loc.Get("prompt.widthEdit", PlayKeys.WidthEdit));
        return _placeAim ? Below(text, Loc.Get("prompt.place", PlayKeys.Place)) : text;
    }

    string AimKey()
    {
        switch (_action)
        {
            case AimAction.Use: return lectern && _station == lectern ? "prompt.design" : "prompt.use";
            case AimAction.PickTongs: return "prompt.pickTongs";
            case AimAction.PutDown: return storage && _station == storage ? "prompt.store" : "prompt.display";
            case AimAction.Interact: return "prompt.interact";
            case AimAction.AddFuel: return "prompt.fuel";
            default: return "prompt.pick";
        }
    }

    static string Below(string text, string line) => text.Length == 0 ? line : text + "\n" + line;

    /// <summary>설비 배치 중: 조준점은 켜 두고 회전·확정·취소 안내만.</summary>
    public void ShowPlacing()
    {
        ClearAim(true);
        Corner("corner.placing");
    }

    /// <summary>자유 이동: 조준점과 안내 한 줄(수주·납품 창구). key = 번역 표 key(빈 문자열이면 안내 없음), argKey = 문구에 넣을 이름의 key, state = 함께 켜 둘 상태 칸.</summary>
    public void ShowPrompt(string key, string argKey = null, GameObject state = null)
    {
        crosshair.SetActive(true);
        Corner("");
        ShowState(state);
        if (key == _promptKey && argKey == _promptArg) return;
        _promptKey = key;
        _promptArg = argKey;
        prompt.text = PromptText();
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
        Corner("corner.widthEdit");
        if (cost == _widthCost) return;
        _widthCost = cost;
        if (cost > 0) widthCost.Show(cost.ToString()); else widthCost.Hide();
    }

    int _widthCost;

    Texture2D _fitted;   // 크기를 맞춰 둔 아이콘(다시 조준할 때 픽셀을 또 읽지 않게)

    /// <summary>양피지 조준 중 도안 아이콘(null = 숨김).</summary>
    public void ShowDesign(Texture icon)
    {
        if (design.texture == icon) return;
        design.texture = icon;
        design.gameObject.SetActive(icon);
        if (icon is Texture2D t && t != _fitted) FitDesign(t);
    }

    /// <summary>여백을 뺀 칼날 그림만 designLength 길이로 보인다(왼쪽 위 고정, 원본 비율).</summary>
    void FitDesign(Texture2D icon)
    {
        _fitted = icon;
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
        Corner(canLeave ? "corner.leave" : "");
    }

    /// <summary>감상: 조명 조절·종료 안내(끝내는 중이면 숨김).</summary>
    public void ShowInspect(bool canEnd)
    {
        ClearAim();
        Corner(canEnd ? "corner.inspect" : "");
    }

    OreView _statsOre;   // 마지막으로 수치를 보인 광석과 그 값(다시 볼 때 여기서 이어 오름)
    int _statsQuench, _statsGrind;
    bool _statsShown;

    /// <summary>감상 중 진행 수치. 같은 광석을 다시 볼 때 올라간 값은 지난번 값에서 이어지고, 다른 광석이거나 값이 줄었으면(새 원석) 바로 보인다.</summary>
    public void ShowStats(OreView ore, int quenches, int maxQuenches, int grindPercent)
    {
        bool same = _statsOre == ore && quenches >= _statsQuench && grindPercent >= _statsGrind;
        if (_statsShown && same && quenches == _statsQuench && grindPercent == _statsGrind) return;
        string of = "{0}/" + maxQuenches;
        if (_statsShown && same) { quenchStat.Count(quenches, of); grindStat.Count(grindPercent, "{0}%"); }
        else { quenchStat.Count(quenches, of, same ? _statsQuench : quenches); grindStat.Count(grindPercent, "{0}%", same ? _statsGrind : grindPercent); }
        (_statsOre, _statsQuench, _statsGrind, _statsShown) = (ore, quenches, grindPercent, true);
    }

    void HideStats()
    {
        if (!_statsShown) return;
        _statsShown = false;
        quenchStat.Hide();
        grindStat.Hide();
    }

    /// <summary>화면이 입력을 받는 동안(게시판·보조 화면·정산 결과·염색): 조준점을 끄고 우측 하단 안내만.</summary>
    public void ShowScreen(string cornerKey = "corner.close")
    {
        ClearAim();
        Corner(cornerKey);
    }

    public void Clear()
    {
        ClearAim();
        Corner("");
    }

    void Corner(string key)
    {
        if (key == _cornerKey) return;
        _cornerKey = key;
        cornerPrompt.text = CornerText();
        if (key != "corner.widthEdit") { _widthCost = 0; widthCost.Hide(); }
        if (key != "corner.inspect") HideStats();   // 감상 안내가 아니면 수치도 숨김
    }

    string CornerText()
    {
        switch (_cornerKey)
        {
            case "corner.close":
            case "corner.confirm":
            case "corner.leave": return Loc.Get(_cornerKey, PlayKeys.Use);
            case "corner.inspect": return Loc.Get(_cornerKey, PlayKeys.LampUp + "/" + PlayKeys.LampDown, Loc.Get("key.wheelClick"));
            case "corner.dye": return Loc.Get(_cornerKey, PlayKeys.Use, PlayKeys.Place);
            case "corner.placing": return Loc.Get(_cornerKey, Loc.Get("key.wheel"), PlayKeys.Use, PlayKeys.Place);
            case "corner.widthEdit": return Loc.Get(_cornerKey, Loc.Get("key.wheelUp"), Loc.Get("key.wheelDown"), PlayKeys.Use);
            default: return "";
        }
    }

    void ClearAim(bool aiming = false)
    {
        crosshair.SetActive(aiming);
        _action = AimAction.None;
        _station = null;
        _widthAim = _placeAim = false;
        _promptKey = _promptArg = null;
        prompt.text = "";
        ShowState(null);
        ShowDesign(null);
    }
}
