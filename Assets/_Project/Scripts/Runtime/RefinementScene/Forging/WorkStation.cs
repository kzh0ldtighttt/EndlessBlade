using UnityEngine;

/// <summary>작업 지점 하나(이 오브젝트 = 설 자리). 안내에 쓸 이름과 조준·터치 판정 콜라이더를 묶는다.</summary>
public class WorkStation : MonoBehaviour
{
    [Tooltip("안내에 표시할 이름의 번역 표 key: [E] <이름> 사용. 이름을 보이지 않는 곳은 비움")]
    [SerializeField] string displayName;
    [Tooltip("상판·본체 판정 콜라이더")]
    [SerializeField] Collider touch;

    [Tooltip("작업 모드 화각(도). 자유 이동 화각보다 좁으면 그만큼 확대")]
    [SerializeField, Range(20f, 90f)] float workFov = 60f;

    [Tooltip("넓은 옆면 쪽에서만 쓰는 작업대의 본체(로컬 x = 긴 방향). 비우면 어느 쪽에서든 씀")]
    [SerializeField] Transform body;
    [Tooltip("옆면으로 치는 긴 방향 범위(m, 본체 기준 최소·최대). 이 밖은 뿔·좁은 끝 쪽")]
    [SerializeField] Vector2 sideRange = new Vector2(-0.5f, 0.5f);
    [Tooltip("쓸 수 있는 넓은 면: 0 = 양쪽, -1 = 본체 로컬 -z 쪽, +1 = +z 쪽")]
    [SerializeField, Range(-1, 1)] int side;
    [Tooltip("넓은 면 상판의 가운데(앞에 설 자리의 긴 축 위치). 비우면 본체 위치")]
    [SerializeField] Transform top;

    public string NameKey => displayName;
    public float WorkFov => workFov;
    public Collider Touch => touch;
    public Transform Stand => transform;
    /// <summary>조수가 쓰는 중이라 플레이어는 쓸 수 없음.</summary>
    public bool Occupied { get; set; }

    /// <summary>feet 쪽 넓은 면의 상판 가운데 앞에 설 자리(좌우축 = 본체 긴 축, 면 거리 = 이 설 자리). 본체가 없으면 false.</summary>
    public bool TryFacing(Vector3 feet, out Pose pose)
    {
        pose = default;
        if (!body) return false;
        pose = WorkSpot.Facing(top ? top.position : body.position, body.right, transform.position, feet);
        return true;
    }

    /// <summary>direction이 본체의 뿔(로컬 +x 끝) 쪽을 향함.</summary>
    public bool TowardHorn(Vector3 direction) => body && Vector3.Dot(direction, body.right) > 0f;

    /// <summary>viewer가 본체의 (쓸 수 있는) 넓은 옆면 쪽에 서 있는지. 좁은 끝·반대 면이면 false.</summary>
    public bool Beside(Vector3 viewer)
    {
        if (!body) return true;
        var offset = viewer - body.position;
        float along = Vector3.Dot(offset, body.right);
        return along >= sideRange.x && along <= sideRange.y && (side == 0 || Vector3.Dot(offset, body.forward) * side > 0f);
    }
}
