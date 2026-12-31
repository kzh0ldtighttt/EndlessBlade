using UnityEngine;
using UnityEngine.UI;

/// <summary>작업 상태: 왼쪽 위의 진행률(성형·담금질 준비 타격·기름 냉각, %)과 재료의 도안 아이콘에 채운 남은 작업 가능 온도, 화면 가운데 옆의 성형 보너스 콤보(xN). 작업이 끝나거나 멈추면 비운다.</summary>
public class ForgeStatusHud : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [Tooltip("지금 재료의 도안 그림")]
    [SerializeField] DesignLectern lectern;
    [SerializeField] DesignIcon design;
    [SerializeField] Text percent, combo;

    int _shown = -1, _combo;

    void Awake() => percent.text = combo.text = "";

    void LateUpdate()
    {
        bool paused = GamePause.IsPaused;
        float progress = paused ? -1f : forging.WorkProgress;
        design.ShowWorking(progress >= 0f || (!paused && forging.HotWork) ? lectern.ShownIcon : null, paused ? 0f : forging.WorkHeat);
        int value = progress < 0f ? -1 : GrindMap.Percent(progress), n = paused ? 0 : forging.Combo;
        if (value != _shown) percent.text = value < 0 ? "" : value + "%";
        if (n != _combo) combo.text = n > 0 ? "x" + n : "";
        _shown = value;
        _combo = n;
    }
}
