using UnityEngine;
using UnityEngine.UI;

/// <summary>보조에게 일을 시키는 화면(보조를 조준하고 E). 열려 있는 동안 보조는 선 자리에서 플레이어를 보고 기다린다. 지금 시킬 수 없는 일은 버튼이 꺼진다. 보조는 평소 자유롭게 지내므로 '자유롭게'는 시킨 일이 남았을 때만 켜진다. 시키면 화면을 닫는다. 배치·그림은 프리팹이 정한다.</summary>
public class AssistantMenu : MonoBehaviour
{
    [SerializeField] GameObject root;
    [SerializeField] AssistantRestock restock;
    [SerializeField] Button restockButton;
    [SerializeField] AssistantTidy tidy;
    [SerializeField] Button tidyButton;
    [SerializeField] AssistantFuel fuel;
    [SerializeField] Button fuelButton;
    [SerializeField] AssistantRepair repair;
    [SerializeField] Button repairButton;
    [SerializeField] Button freeButton;
    [Tooltip("지시가 받아들여질 때 클릭음")]
    [SerializeField] UiSound sound;

    public bool IsOpen => root.activeSelf;

    void Awake()
    {
        root.SetActive(false);
        restockButton.onClick.AddListener(() => Give(restock));
        tidyButton.onClick.AddListener(() => Give(tidy));
        fuelButton.onClick.AddListener(() => Give(fuel));
        repairButton.onClick.AddListener(() => Give(repair));
        freeButton.onClick.AddListener(() =>
        {
            if (restock.AnyOrder) { restock.FreeAll(); sound.Click(); }
            Close();
        });
    }

    void Give(AssistantJob job)
    {
        if (job.Order()) sound.Click();
        Close();
    }

    void Update() { if (IsOpen) Refresh(); }

    void Refresh()
    {
        restockButton.interactable = restock.Orderable;
        tidyButton.interactable = tidy.Orderable;
        fuelButton.interactable = fuel.Orderable;
        repairButton.interactable = repair.Orderable;
        freeButton.interactable = restock.AnyOrder;
    }

    public void Open()
    {
        restock.Walker.Attend(true);
        Refresh();
        root.SetActive(true);
    }

    public void Close()
    {
        restock.Walker.Attend(false);
        root.SetActive(false);
    }
}
