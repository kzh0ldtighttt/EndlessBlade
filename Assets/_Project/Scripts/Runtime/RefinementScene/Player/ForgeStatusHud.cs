using UnityEngine;
using UnityEngine.UI;

/// <summary>왼쪽 위 작업 상태: 성형·담금질 준비 타격·기름 냉각의 진행률(%)과, 재료의 도안 아이콘에 채운 달궈진 정도. 작업이 끝나거나 멈추면 비운다.</summary>
public class ForgeStatusHud : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [Tooltip("지금 재료의 도안 그림")]
    [SerializeField] DesignLectern lectern;
    [SerializeField] DesignIcon design;
    [SerializeField] Text percent;

    int _shown = -1;

    void Awake() => percent.text = "";

    void LateUpdate()
    {
        float progress = GamePause.IsPaused ? -1f : forging.WorkProgress, heat = GamePause.IsPaused ? 0f : forging.WorkHeat;
        design.ShowWorking(progress >= 0f || heat > 0f ? lectern.ShownIcon : null, heat);
        int value = progress < 0f ? -1 : GrindMap.Percent(progress);
        if (value == _shown) return;
        _shown = value;
        percent.text = value < 0 ? "" : value + "%";
    }
}
