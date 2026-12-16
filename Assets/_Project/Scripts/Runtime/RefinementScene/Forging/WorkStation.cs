using UnityEngine;

/// <summary>작업 지점 하나(이 오브젝트 = 설 자리). 안내에 쓸 이름과 조준·터치 판정 콜라이더를 묶는다.</summary>
public class WorkStation : MonoBehaviour
{
    [Tooltip("안내에 표시할 이름: [E] <이름> 사용")]
    [SerializeField] string displayName;
    [Tooltip("상판·본체 판정 콜라이더")]
    [SerializeField] Collider touch;

    [Tooltip("작업 모드 화각(도). 자유 이동 화각보다 좁으면 그만큼 확대")]
    [SerializeField, Range(20f, 90f)] float workFov = 60f;

    [Tooltip("작업 지점까지 수평 거리(m)가 이보다 가까워야 작업 모드로 들어감. 손이 닿지 않는 곳에서 팔이 늘어나 보이지 않게")]
    [SerializeField, Min(0.1f)] float useDistance = 1.05f;

    public string DisplayName => displayName;
    public float UseDistance => useDistance;
    public float WorkFov => workFov;
    public Collider Touch => touch;
    public Transform Stand => transform;
}
