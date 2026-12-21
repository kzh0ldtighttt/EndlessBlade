using UnityEngine;
using UnityEngine.UI;

/// <summary>조준점과 상호작용 안내. 배치·글꼴은 프리팹이 정하고, 바뀐 때만 글자를 갱신한다.
/// 합의된 문구(작업대 사용, 도안 바꾸기, 광석·칼날·도구 집기, 진열대·보관대에 놓기, 조수 상호 작용, 작업 마치기, 감상 종료, 숫돌 폭 편집)만 띄우고 나머지 상황은 비워 둔다.</summary>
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
    [SerializeField] Text statsPrompt;
    [SerializeField] string statsFormat = "담금질 {0}/{1}\n연마 {2}%";
    [Tooltip("감상 중 종료 안내 위 줄")]
    [SerializeField] string lampText = "[W/S] 조명 조절";
    [Tooltip("자유 이동 중 숫돌을 조준해 폭 편집에 들어갈 수 있을 때 조준 안내 아래 줄")]
    [SerializeField] string widthAimText = "[Q] 숫돌 폭 편집";
    [Tooltip("숫돌 폭 편집 중(진입이 끝난 뒤, 우측 하단)")]
    [SerializeField] string widthEditText = "[휠 위] 폭 늘리기 / [휠 아래] 폭 줄이기\n[E] 확정";
    [Tooltip("숫돌 폭 편집 중 넓힐 때 편집 안내 위 줄(확장 비용)")]
    [SerializeField] string widthCostFormat = "확장 비용 {0}G";
    [Tooltip("양피지 조준 중 왼쪽 위 도안 이름")]
    [SerializeField] Text designName;

    AimAction _action;
    WorkStation _station;
    bool _widthAim;

    /// <summary>자유 이동: 조준점과 E가 할 일 하나. widthEdit = 숫돌을 조준해 Q로 폭 편집에 들어갈 수 있음(아래 줄).</summary>
    public void ShowAim(AimAction action, WorkStation station, bool widthEdit = false)
    {
        crosshair.SetActive(true);
        Corner("");
        if (action == _action && station == _station && widthEdit == _widthAim) return;
        _action = action;
        _station = station;
        _widthAim = widthEdit;
        string text = action == AimAction.Use ? (lectern && station == lectern ? designText : string.Format(useFormat, station.DisplayName))
                    : action == AimAction.PickTongs ? pickToolsText
                    : action == AimAction.PutDown ? (storage && station == storage ? storeText : putDownText)
                    : action == AimAction.Interact ? interactText
                    : action == AimAction.None ? "" : pickText;
        prompt.text = !widthEdit ? text : text.Length == 0 ? widthAimText : text + "\n" + widthAimText;
    }

    /// <summary>자유 이동: 조준점과 이미 만든 안내 한 줄(수주·납품 창구). 빈 문자열이면 안내 없음.</summary>
    public void ShowPrompt(string text)
    {
        crosshair.SetActive(true);
        Corner("");
        _action = (AimAction)(-1);   // 다음 ShowAim이 안내를 다시 쓰게
        _station = null;
        _widthAim = false;
        prompt.text = text;
    }

    /// <summary>숫돌 폭 편집 중: 조준 안내를 끄고 휠·E 안내만.</summary>
    public void ShowWidthEdit(int cost = 0)
    {
        ClearAim();
        if (cost != _widthCost) { _widthCost = cost; _widthText = cost > 0 ? string.Format(widthCostFormat, cost) + "\n" + widthEditText : widthEditText; }
        Corner(_widthText ?? widthEditText);
    }

    int _widthCost = -1;
    string _widthText;

    /// <summary>양피지 조준 중 도안 이름(빈 문자열 = 숨김).</summary>
    public void ShowDesignName(string text)
    {
        if (designName && designName.text != text) designName.text = text;
    }

    /// <summary>작업 모드: 조준 안내를 끄고 종료 안내만.</summary>
    public void ShowWork(bool canLeave)
    {
        ClearAim();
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
        if (!statsPrompt) return;
        int key = (quenches * 16 + maxQuenches) * 1000 + grindPercent;
        if (key == _statsKey) return;
        _statsKey = key;
        statsPrompt.text = string.Format(statsFormat, quenches, maxQuenches, grindPercent);
    }

    void HideStats()
    {
        if (!statsPrompt || _statsKey < 0) return;
        _statsKey = -1;
        statsPrompt.text = "";
    }

    public void Clear()
    {
        ClearAim();
        Corner("");
    }

    void Corner(string text)
    {
        cornerPrompt.text = text;
        if (text.Length == 0 || text != _inspectText) HideStats();   // 감상 안내가 아니면 수치도 숨김
    }   // 같은 글자면 Text가 다시 그리지 않음

    void ClearAim()
    {
        crosshair.SetActive(false);
        _action = AimAction.None;
        _station = null;
        _widthAim = false;
        prompt.text = "";
        ShowDesignName("");
    }
}
