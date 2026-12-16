using UnityEngine;

/// <summary>작업 지점 하나(이 오브젝트 = 설 자리). 안내에 쓸 이름과 조준·터치 판정 콜라이더를 묶는다.</summary>
public class WorkStation : MonoBehaviour
{
    [Tooltip("안내에 표시할 이름: [E] <이름> 사용")]
    [SerializeField] string displayName;
    [Tooltip("상판·본체 판정 콜라이더")]
    [SerializeField] Collider touch;

    public string DisplayName => displayName;
    public Collider Touch => touch;
    public Transform Stand => transform;
}
