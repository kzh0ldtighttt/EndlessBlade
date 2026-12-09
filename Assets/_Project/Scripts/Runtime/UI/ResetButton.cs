using UnityEngine;
using UnityEngine.UI;

/// <summary>임시 리셋 버튼: 누르면 조립 상태를 처음으로 되돌린다.</summary>
[RequireComponent(typeof(Button))]
public class ResetButton : MonoBehaviour
{
    [SerializeField] PartPlacementController placement;
    void OnEnable() { GetComponent<Button>().onClick.AddListener(placement.ResetAll); }
    void OnDisable() { GetComponent<Button>().onClick.RemoveListener(placement.ResetAll); }
}
