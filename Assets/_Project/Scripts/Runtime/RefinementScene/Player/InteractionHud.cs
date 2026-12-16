using UnityEngine;
using UnityEngine.UI;

/// <summary>조준점과 상호작용 안내. 배치·글꼴은 프리팹이 정하고, 바뀐 때만 글자를 갱신한다.
/// 합의된 문구(작업대 사용, 광석·칼날·도구 집기, 작업 마치기)만 띄우고 나머지 상황은 비워 둔다.</summary>
public class InteractionHud : MonoBehaviour
{
    [SerializeField] GameObject crosshair;
    [SerializeField] Text prompt;
    [SerializeField] string useFormat = "[E] {0} 사용";
    [SerializeField] string pickText = "[E] 집기";
    [SerializeField] string pickToolsText = "[E] 집게 집기";
    [Tooltip("작업 모드에서 동작 중이 아닐 때만 켜는 우측 하단 종료 안내")]
    [SerializeField] GameObject leavePrompt;

    AimAction _action;
    WorkStation _station;

    /// <summary>자유 이동: 조준점과 E가 할 일 하나.</summary>
    public void ShowAim(AimAction action, WorkStation station)
    {
        crosshair.SetActive(true);
        leavePrompt.SetActive(false);
        if (action == _action && station == _station) return;
        _action = action;
        _station = station;
        prompt.text = action == AimAction.Use ? string.Format(useFormat, station.DisplayName)
                    : action == AimAction.PickTools ? pickToolsText
                    : action == AimAction.None ? "" : pickText;
    }

    /// <summary>작업 모드: 조준 안내를 끄고 종료 안내만.</summary>
    public void ShowWork(bool canLeave)
    {
        ClearAim();
        leavePrompt.SetActive(canLeave);
    }

    public void Clear()
    {
        ClearAim();
        leavePrompt.SetActive(false);
    }

    void ClearAim()
    {
        crosshair.SetActive(false);
        _action = AimAction.None;
        _station = null;
        prompt.text = "";
    }
}
