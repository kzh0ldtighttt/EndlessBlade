using UnityEngine;
using UnityEngine.UI;

/// <summary>보조에게 일을 시키는 화면(보조를 조준하고 E). 지금 시킬 수 없는 일은 버튼이 꺼진다. 시키면 화면을 닫는다. 배치·그림은 프리팹이 정한다.</summary>
public class AssistantMenu : MonoBehaviour
{
    [SerializeField] GameObject root;
    [SerializeField] AssistantRestock restock;
    [SerializeField] Button restockButton;

    public bool IsOpen => root.activeSelf;

    void Awake()
    {
        root.SetActive(false);
        restockButton.onClick.AddListener(() => { restock.Order(); Close(); });
    }

    void Update() { if (IsOpen) restockButton.interactable = restock.CanOrder; }

    public void Open()
    {
        restockButton.interactable = restock.CanOrder;
        root.SetActive(true);
    }

    public void Close() => root.SetActive(false);
}
