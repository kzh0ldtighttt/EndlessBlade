using UnityEngine;
using UnityEngine.UI;

/// <summary>조준점과 상호작용 안내. 배치·글꼴은 프리팹이 정하고, 바뀐 때만 글자를 갱신한다.
/// 합의된 문구(작업대 사용, 광석·칼날·도구 집기, 진열대·보관대에 놓기, 조수 상호 작용, 작업 마치기, 감상 종료)만 띄우고 나머지 상황은 비워 둔다.</summary>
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
    [Tooltip("2D 조수에게(볼 꼬집기)")]
    [SerializeField] string interactText = "[E] 상호 작용";
    [Tooltip("우측 하단 종료 안내(작업 모드·감상)")]
    [SerializeField] Text cornerPrompt;
    [SerializeField] string leaveText = "[E] 작업 마치기";
    [SerializeField] string endInspectText = "[휠 클릭] 감상 종료";

    AimAction _action;
    WorkStation _station;

    /// <summary>자유 이동: 조준점과 E가 할 일 하나.</summary>
    public void ShowAim(AimAction action, WorkStation station)
    {
        crosshair.SetActive(true);
        Corner("");
        if (action == _action && station == _station) return;
        _action = action;
        _station = station;
        prompt.text = action == AimAction.Use ? string.Format(useFormat, station.DisplayName)
                    : action == AimAction.PickTongs ? pickToolsText
                    : action == AimAction.PutDown ? (storage && station == storage ? storeText : putDownText)
                    : action == AimAction.Interact ? interactText
                    : action == AimAction.None ? "" : pickText;
    }

    /// <summary>작업 모드: 조준 안내를 끄고 종료 안내만.</summary>
    public void ShowWork(bool canLeave)
    {
        ClearAim();
        Corner(canLeave ? leaveText : "");
    }

    /// <summary>감상: 종료 안내만(끝내는 중이면 숨김).</summary>
    public void ShowInspect(bool canEnd)
    {
        ClearAim();
        Corner(canEnd ? endInspectText : "");
    }

    public void Clear()
    {
        ClearAim();
        Corner("");
    }

    void Corner(string text) => cornerPrompt.text = text;   // 같은 글자면 Text가 다시 그리지 않음

    void ClearAim()
    {
        crosshair.SetActive(false);
        _action = AimAction.None;
        _station = null;
        prompt.text = "";
    }
}
